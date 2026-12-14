using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public enum RiflemanMotion { Idle, Walk, Jog }

    public sealed class NraRifleman : MonoBehaviour
    {
        public const float WalkingSpeed = 1.5f;
        public const float JoggingSpeed = 3.15f;
        public const float AimTransitionDuration = 0.4f;
        public const string LocomotionPhaseParameter = "LocomotionPhase";
        private const float ClosingStepDuration = 0.32f;
        private const float TurningFootLift = 0.065f;
        private readonly List<(Transform bone, Quaternion rotation)> fingers = new List<(Transform, Quaternion)>();
        private Animator animator;
        private Transform rightUpper, rightLower, leftUpper, leftLower, leftFoot, rightFoot;
        private Transform leftToes, rightToes;
        private Transform spine, chest, neck, headBone, rightShoulder, leftShoulder;
        private Transform rightEye, leftEye;
        private Quaternion spinePose, chestPose, neckPose, headPose, shoulderPose, leftShoulderPose;
        private Vector3 rightShoulderPosition, leftShoulderPosition;
        private Quaternion rightEyePose, leftEyePose;
        private Vector3 rightEyeForward, leftEyeForward;
        private Vector3? rightEyeSkinCenter;
        private readonly Transform[] triggerFinger = new Transform[3];
        private readonly Transform[] operatingThumb = new Transform[3];
        private readonly Transform[] rightFingerRoots = new Transform[5];
        private readonly (Transform bone, Quaternion rotation)[] openRightFingers = new (Transform, Quaternion)[15];
        private readonly (Transform bone, Quaternion rotation)[] clipFingers = new (Transform, Quaternion)[12];
        private readonly (Transform bone, Quaternion rotation)[] pressFingers = new (Transform, Quaternion)[6];
        private List<(Transform joint, Vector3 bindPoint)>[] loadingDigitSkin;
        private readonly List<Vector3> digitOffsets = new List<Vector3>();
        private Vector3 rightPalmAnchor;
        private Quaternion rightGripFrame, leftGripFrame;
        private Vector3 rightElbowHint, leftElbowHint;
        private Vector3 rifleCarryPosition;
        private Quaternion rifleCarryRotation;
        private Quaternion turnHeading;
        private string turnState;
        private readonly Vector3[] footAnchors = new Vector3[2];
        private readonly Quaternion[] footHeadings = new Quaternion[2];
        private Quaternion turnStartHeading, movingFootHeading, movingFootTargetHeading;
        private Vector3 movingFootStart, movingFootTarget;
        private float turnAngle, closingClipLength, closingStartPhase;
        private float firstPersonAfterCycle = float.PositiveInfinity;
        private int turnFootStep = -1, movingFoot;
        private bool closingTurn;
        private Transform combatWeapon;
        private string combatState;
        private Stance combatStance;
        private Transform hips, leftThigh, rightThigh, leftKnee, rightKnee;
        private Vector3 combatHipsPosition;
        private Quaternion combatHipsRotation;
        private float hipsLateralCenter;
        private Quaternion headFacingFrame;
        private Vector3 chestForward;
        private float combatMoveSpeed;
        private float movingCarryBlend;
        private float walkWeightBlend;
        private Vector3[][] leftSole, rightSole;
        private float walkSupportSide;
        private float sprintCarryBlend;
        private Vector3 sprintTravelDirection;
        private float sprintHipGroundOffset;
        private float sprintSupportDrop;
        private SprintPlant leftSprintPlant, rightSprintPlant;
        private (Quaternion thigh, Quaternion knee, Quaternion foot) leftSprintPose, rightSprintPose;
        private bool hasControlledAimHeading;
        private float combatRecoilAt = float.NegativeInfinity;
        private int directionalTorsoLayer;
        private bool firstPerson;
#if UNITY_EDITOR
        private bool proceduralHandPoseEnabled = true;
#endif
        private ServiceRifleAction rifleAction;
        private WeaponState combatWeaponState;
        private Quaternion combatAimHeading;
        private struct SprintPlant
        {
            public Vector3? PreviousTarget, Ankle;
            public Matrix4x4 PreviousFootPose;
            public float PreviousSupport, Elapsed;
        }

        public bool IsTurning { get; private set; }
        public bool IsAiming { get; private set; }
        public float AimBlend { get; private set; }
        public Animator Animator => animator;
        public Transform RightHand { get; private set; }
        public Transform LeftHand { get; private set; }
        public Transform Rifle { get; private set; }
        public Vector3 RightGrip { get; private set; }
        public Vector3 LeftGrip { get; private set; }
        public RiflemanMotion Motion { get; private set; }
        public bool IsReady { get; private set; }
#if UNITY_EDITOR
        public void SetProceduralHandPoseEnabledForReview(bool enabled)
        {
            if (proceduralHandPoseEnabled == enabled) return;
            proceduralHandPoseEnabled = enabled;
            if (enabled && IsReady) PoseHands();
        }
#endif

        public float TravelSpeed
        {
            get
            {
                float speed = IsAiming || AimBlend > 0 ? animator.GetFloat("Speed") : (float)Motion;
                return speed <= 1 ? WalkingSpeed * speed : Mathf.Lerp(WalkingSpeed, JoggingSpeed, speed - 1);
            }
        }

        public void Initialize(PrototypeArt art, float locomotionPhase = 0)
        {
            if (float.IsNaN(locomotionPhase) || float.IsInfinity(locomotionPhase) ||
                locomotionPhase < 0 || locomotionPhase >= 1)
                throw new ArgumentOutOfRangeException(nameof(locomotionPhase));
            animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman || animator.runtimeAnimatorController == null)
                throw new InvalidOperationException("The dressed rifleman requires a configured humanoid animator.");
            if (!Array.Exists(animator.parameters, parameter => parameter.name == LocomotionPhaseParameter &&
                parameter.type == AnimatorControllerParameterType.Float))
                throw new InvalidOperationException("Prepare the rifle locomotion controller before assigning its phase.");
            foreach (string parameterName in new[] { "LocomotionX", "LocomotionY" })
                if (!Array.Exists(animator.parameters, parameter => parameter.name == parameterName &&
                    parameter.type == AnimatorControllerParameterType.Float))
                    throw new InvalidOperationException("Prepare the directional rifle locomotion controller before assigning " +
                        parameterName + ".");
            directionalTorsoLayer = animator.GetLayerIndex("Free soldier torso");
            if (directionalTorsoLayer < 0)
                throw new InvalidOperationException("Prepare the directional torso locomotion layer before posing the rifleman.");
            animator.SetFloat(LocomotionPhaseParameter, locomotionPhase);
            animator.applyRootMotion = true;
            rightUpper = RequiredBone(HumanBodyBones.RightUpperArm);
            rightLower = RequiredBone(HumanBodyBones.RightLowerArm);
            RightHand = RequiredBone(HumanBodyBones.RightHand);
            leftUpper = RequiredBone(HumanBodyBones.LeftUpperArm);
            leftLower = RequiredBone(HumanBodyBones.LeftLowerArm);
            LeftHand = RequiredBone(HumanBodyBones.LeftHand);
            leftFoot = RequiredBone(HumanBodyBones.LeftFoot);
            rightFoot = RequiredBone(HumanBodyBones.RightFoot);
            leftToes = RequiredBone(HumanBodyBones.LeftToes);
            rightToes = RequiredBone(HumanBodyBones.RightToes);
            spine = RequiredBone(HumanBodyBones.Spine);
            chest = RequiredBone(HumanBodyBones.Chest);
            neck = RequiredBone(HumanBodyBones.Neck);
            headBone = RequiredBone(HumanBodyBones.Head);
            hips = RequiredBone(HumanBodyBones.Hips);
            leftThigh = RequiredBone(HumanBodyBones.LeftUpperLeg);
            rightThigh = RequiredBone(HumanBodyBones.RightUpperLeg);
            leftKnee = RequiredBone(HumanBodyBones.LeftLowerLeg);
            rightKnee = RequiredBone(HumanBodyBones.RightLowerLeg);
            hipsLateralCenter = Vector3.Dot(hips.position - transform.position, transform.right);
            headFacingFrame = Quaternion.Inverse(transform.rotation) * headBone.rotation;
            chestForward = chest.InverseTransformDirection(transform.forward);
            rightShoulder = RequiredBone(HumanBodyBones.RightShoulder);
            leftShoulder = RequiredBone(HumanBodyBones.LeftShoulder);
            foreach (Transform joint in headBone.GetComponentsInChildren<Transform>())
            {
                if (joint.name.EndsWith(" REye")) rightEye = joint;
                if (joint.name.EndsWith(" LEye")) leftEye = joint;
            }
            if (rightEye == null || leftEye == null)
                throw new InvalidOperationException("The licensed facial rig requires both eye joints for shouldering.");
            rightEyePose = rightEye.localRotation;
            leftEyePose = leftEye.localRotation;
            rightEyeForward = rightEye.InverseTransformDirection(transform.forward);
            leftEyeForward = leftEye.InverseTransformDirection(transform.forward);
            rightEyeSkinCenter = CacheEyeSkinCenter(transform, rightEye);
            CacheUpperBodyPose();
            rightGripFrame = GripFrame(RightHand, "R", false);
            leftGripFrame = GripFrame(LeftHand, "L", true);
            FitFingers(RightHand, "R", rightGripFrame);
            FitFingers(LeftHand, "L", leftGripFrame);
            Rifle = art.CreateServiceRifle(transform);
            Rifle.localScale = Vector3.one * PrototypeArt.WorldServiceRifleScale;
            rifleAction = Rifle.GetComponent<ServiceRifleAction>();
            Rifle.localPosition = new Vector3(-0.015f, 1.185f, 0.285f);
            Rifle.localRotation = Quaternion.Euler(10, -70, 0);
            Rifle.SetParent(chest, true);
            rifleCarryPosition = Rifle.localPosition;
            rifleCarryRotation = Rifle.localRotation;
            rightElbowHint = Rifle.InverseTransformPoint(transform.TransformPoint(new Vector3(0.4435f, 1.303f, 0.0535f)));
            leftElbowHint = Rifle.InverseTransformPoint(transform.TransformPoint(new Vector3(-0.4f, 1.02f, 0.12f)));
            IsReady = true;
            SetMotion(RiflemanMotion.Idle);
            PoseHands();
        }

        public void SetMotion(RiflemanMotion motion)
        {
            if (!Enum.IsDefined(typeof(RiflemanMotion), motion)) throw new ArgumentOutOfRangeException(nameof(motion));
            Motion = motion;
            if (motion != RiflemanMotion.Idle) IsAiming = false;
            if (animator != null)
            {
                if (IsTurning)
                {
                    IsTurning = false;
                    animator.Play("Locomotion", 0, 0);
                }
                if (!IsAiming && AimBlend == 0) animator.SetFloat("Speed", (float)motion);
                animator.SetFloat("LocomotionX", 0);
                animator.SetFloat("LocomotionY", motion == RiflemanMotion.Jog ?
                    JoggingSpeed / WalkingSpeed : (float)motion);
                UpdateDirectionalTorso(0);
            }
        }

        public void SetLocomotionDirection(Vector3 worldVelocity, float seconds = 0)
        {
            if (!IsReady) throw new InvalidOperationException("The rifleman must initialize before setting its travel direction.");
            if (float.IsNaN(worldVelocity.x) || float.IsInfinity(worldVelocity.x) ||
                float.IsNaN(worldVelocity.y) || float.IsInfinity(worldVelocity.y) ||
                float.IsNaN(worldVelocity.z) || float.IsInfinity(worldVelocity.z))
                throw new ArgumentOutOfRangeException(nameof(worldVelocity));
            if (seconds < 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            Vector3 localVelocity = transform.InverseTransformDirection(worldVelocity);
            Vector2 directionalSpeed = new Vector2(localVelocity.x, localVelocity.z) / WalkingSpeed;
            directionalSpeed = Vector2.ClampMagnitude(directionalSpeed, JoggingSpeed / WalkingSpeed);
            if (seconds > 0)
            {
                animator.SetFloat("LocomotionX", directionalSpeed.x, 0.08f, seconds);
                animator.SetFloat("LocomotionY", directionalSpeed.y, 0.08f, seconds);
            }
            else
            {
                animator.SetFloat("LocomotionX", directionalSpeed.x);
                animator.SetFloat("LocomotionY", directionalSpeed.y);
            }
            UpdateDirectionalTorso(seconds);
        }

        private void UpdateDirectionalTorso(float seconds)
        {
            Vector2 direction = new Vector2(animator.GetFloat("LocomotionX"), animator.GetFloat("LocomotionY"));
            float alignment = direction.magnitude > 0.01f ? direction.y / direction.magnitude : 0;
            float target = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.7f, 0.93f, alignment));
            float weight = seconds > 0 ?
                Mathf.MoveTowards(animator.GetLayerWeight(directionalTorsoLayer), target, seconds / 0.12f) : target;
            animator.SetLayerWeight(directionalTorsoLayer, weight);
        }

        public void SetAiming(bool aiming)
        {
            if (!IsReady) throw new InvalidOperationException("The rifleman must initialize before shouldering the rifle.");
            IsAiming = aiming;
            if (aiming) SetMotion(RiflemanMotion.Idle);
        }

        public void AdvancePose(float seconds)
        {
            if (!IsReady) throw new InvalidOperationException("The rifleman must initialize before posing.");
            if (seconds < 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            float previous = AimBlend;
            AimBlend = Mathf.MoveTowards(AimBlend, IsAiming ? 1 : 0, seconds / AimTransitionDuration);
            if (!IsTurning && (AimBlend > 0 || previous > 0))
            {
                if (AimBlend == 0) animator.SetFloat("Speed", (float)Motion);
                else animator.SetFloat("Speed", (float)Motion * (1 - AimBlend), 0.08f, seconds);
            }
            PoseHands(seconds);
        }

        public void DriveCombat(float seconds, float speed, bool aiming, Transform weapon,
            Stance stance = Stance.Standing, WeaponState weaponState = null)
        {
            DriveCombat(seconds, transform.forward * speed, aiming, weapon, stance, weaponState);
        }

        public void DriveCombat(float seconds, Vector3 worldVelocity, bool aiming, Transform weapon,
            Stance stance = Stance.Standing, WeaponState weaponState = null, Quaternion? aimHeading = null,
            bool sprinting = false, bool controlledWalking = false)
        {
            if (!IsReady || weapon == null) throw new InvalidOperationException("Combat posing requires a ready rifleman and weapon.");
            if (seconds < 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (float.IsNaN(worldVelocity.x) || float.IsInfinity(worldVelocity.x) ||
                float.IsNaN(worldVelocity.y) || float.IsInfinity(worldVelocity.y) ||
                float.IsNaN(worldVelocity.z) || float.IsInfinity(worldVelocity.z))
                throw new ArgumentOutOfRangeException(nameof(worldVelocity));
            worldVelocity = Vector3.ProjectOnPlane(worldVelocity, Vector3.up);
            float speed = worldVelocity.magnitude;
            combatWeapon = weapon;
            combatWeaponState = weaponState;
            combatStance = stance;
            combatMoveSpeed = speed;
            float carryTarget = stance == Stance.Standing ? Mathf.SmoothStep(0, 1, speed / WalkingSpeed) : 0;
            movingCarryBlend = Mathf.MoveTowards(movingCarryBlend, carryTarget, seconds / 0.18f);
            float sprintTarget = sprinting && stance == Stance.Standing
                ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(WalkingSpeed, JoggingSpeed, speed)) : 0;
            float sprintBlendDuration = !sprinting && !aiming && stance == Stance.Standing ? 0.36f : 0.18f;
            sprintCarryBlend = Mathf.MoveTowards(sprintCarryBlend, sprintTarget, seconds / sprintBlendDuration);
            hasControlledAimHeading = aimHeading.HasValue;
            float walkTarget = controlledWalking && !sprinting && sprintCarryBlend == 0 && !aiming && stance == Stance.Standing
                ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 1.2f, speed)) *
                    (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.75f, 2.4f, speed))) : 0;
            walkWeightBlend = Mathf.MoveTowards(walkWeightBlend, walkTarget, seconds / 0.2f);
            combatAimHeading = stance == Stance.Prone && !aiming ?
                Quaternion.LookRotation(Vector3.ProjectOnPlane(weapon.forward, Vector3.up).normalized, Vector3.up) :
                aimHeading ?? weapon.rotation;
            animator.applyRootMotion = false;
            string requestedState = stance == Stance.Crouching ? "CombatCrouch" :
                stance == Stance.Prone ? speed < 0.1f ? "CombatProneIdle" : "CombatProne" : "Locomotion";
            if (combatState != requestedState)
            {
                if (!animator.HasState(0, Animator.StringToHash(requestedState)))
                    throw new InvalidOperationException("Prepare the reused combat stance: " + requestedState);
                animator.CrossFadeInFixedTime(requestedState, 0.18f);
                combatState = requestedState;
            }
            Motion = speed < 0.1f ? RiflemanMotion.Idle :
                speed <= WalkingSpeed ? RiflemanMotion.Walk : RiflemanMotion.Jog;
            IsAiming = aiming || stance == Stance.Prone;
            float forwardWalk = stance == Stance.Standing && !sprinting && sprintCarryBlend == 0
                ? walkWeightBlend * Mathf.InverseLerp(0.85f, 0.98f, Vector3.Dot(worldVelocity.normalized, transform.forward))
                : 0;
            float gaitSpeed = Mathf.Lerp(speed, Mathf.Min(speed, WalkingSpeed), forwardWalk);
            float blend = gaitSpeed <= WalkingSpeed ? gaitSpeed / WalkingSpeed :
                1 + (gaitSpeed - WalkingSpeed) / (JoggingSpeed - WalkingSpeed);
            float animationSpeed = stance == Stance.Crouching ? speed : Mathf.Clamp(blend, 0, 2);
            float gaitRatio = speed > 0.1f ? gaitSpeed / speed : 1;
            SetLocomotionDirection(worldVelocity * gaitRatio, seconds);
            // Smooth an abrupt stop without changing the speed matched to a moving gait.
            if (stance == Stance.Standing && speed < 0.1f)
                animator.SetFloat("Speed", animationSpeed, 0.08f, seconds);
            else
                animator.SetFloat("Speed", animationSpeed);
            // Match clip cadence to travel, including when a brisk walk still uses the pure walk clip.
            float blendCorrection = stance == Stance.Standing ?
                Mathf.Min(Mathf.InverseLerp(WalkingSpeed, 2.1f, gaitSpeed),
                    1 - Mathf.InverseLerp(2.1f, JoggingSpeed, gaitSpeed)) : 0;
            float strideRate = stance == Stance.Standing && (sprinting || sprintCarryBlend > 0)
                ? Mathf.Max(1, speed / JoggingSpeed) : 1 / gaitRatio;
            animator.speed = 1;
            animator.Update(seconds * (1 + 0.08f * blendCorrection) * strideRate);
            animator.speed = 0;
            combatHipsPosition = hips.localPosition;
            combatHipsRotation = hips.localRotation;
            if (sprintCarryBlend > 0)
            {
                Vector3 travel = worldVelocity.normalized;
                if (speed < 0.1f || Vector3.Dot(sprintTravelDirection, travel) < 0.5f)
                    leftSprintPlant = rightSprintPlant = default;
                sprintTravelDirection = travel;
                leftSprintPose = (leftThigh.localRotation, leftKnee.localRotation, leftFoot.localRotation);
                rightSprintPose = (rightThigh.localRotation, rightKnee.localRotation, rightFoot.localRotation);
            }
            else
            {
                sprintHipGroundOffset = sprintSupportDrop = 0;
                leftSprintPlant = rightSprintPlant = default;
            }
            if (stance == Stance.Prone)
            {
                float support = Mathf.Min(leftKnee.position.y, rightKnee.position.y);
                float floor = transform.position.y;
                if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down,
                    out RaycastHit ground, 1, 1, QueryTriggerInteraction.Ignore)) floor = ground.point.y;
                Vector3 correction = Vector3.up * (floor + 0.09f - support);
                combatHipsPosition += hips.parent.InverseTransformVector(correction);
            }
            AdvancePose(seconds);
        }

#if UNITY_EDITOR
        public event Action<float, Vector3, Vector3, Vector3, Vector3> SprintStanceSampled;
        public struct SprintPlantDiagnostic
        {
            public bool IsLeft, HasAnchor;
            public float Support, PreviousSupport, Reach, Elapsed, Blend;
            public Vector3 Input, Output, Anchor, Pivot, RotationCompensation;
            public int PivotSection, PivotIndex;
            public string Transition;
        }
        public event Action<SprintPlantDiagnostic> SprintPlantSampled;
#endif

        private void FitSprintStance(float seconds)
        {
            float weight = sprintCarryBlend * Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(0.45f, JoggingSpeed, combatMoveSpeed));
            if (weight == 0) return;
            // The combat pose is applied again in LateUpdate; always start from the sampled clip.
            (leftThigh.localRotation, leftKnee.localRotation, leftFoot.localRotation) = leftSprintPose;
            (rightThigh.localRotation, rightKnee.localRotation, rightFoot.localRotation) = rightSprintPose;
            Vector3 back = -transform.forward * (0.045f * weight);
            Vector3 footSpan = rightFoot.position - leftFoot.position;
            float laneWidth = Vector3.Dot(footSpan, transform.right);
            Vector3 outwards = transform.right * (Mathf.Clamp((0.20f - laneWidth) * 0.5f, 0, 0.02f) * weight);
            Vector3 leftTarget = leftFoot.position + back - outwards;
            Vector3 rightTarget = rightFoot.position + back + outwards;
#if UNITY_EDITOR
            Vector3 leftUnplantedTarget = leftTarget, rightUnplantedTarget = rightTarget;
#endif
            Quaternion leftHeading = leftFoot.rotation, rightHeading = rightFoot.rotation;
            float heightDifference = Vector3.Dot(footSpan, transform.up);
            // Stabilize the carrier over the existing foot lanes, not by moving planted boots sideways.
            float lateral = Vector3.Dot(hips.position - transform.position, transform.right);
            hips.position -= transform.right * ((lateral - hipsLateralCenter) * 0.75f * weight);
            Vector3 pelvisAxis = rightThigh.position - leftThigh.position;
            float roll = Mathf.Atan2(Vector3.Dot(pelvisAxis, transform.up),
                Vector3.Dot(pelvisAxis, transform.right)) * Mathf.Rad2Deg;
            float pelvisYaw = Vector3.SignedAngle(transform.right,
                Vector3.ProjectOnPlane(pelvisAxis, transform.up), transform.up);
            hips.rotation = Quaternion.AngleAxis(-0.45f * weight * roll, transform.forward) *
                Quaternion.AngleAxis(-0.3f * weight * pelvisYaw, transform.up) * hips.rotation;
            leftFoot.rotation = leftHeading;
            rightFoot.rotation = rightHeading;
            leftTarget = LimitInwardSprintSwing(leftTarget, leftThigh, -transform.right, -heightDifference, weight);
            rightTarget = LimitInwardSprintSwing(rightTarget, rightThigh, transform.right, heightDifference, weight);
            if (leftSole == null) CacheSoles();
            float leftReach = Vector3.Dot(leftTarget - hips.position, sprintTravelDirection);
            float rightReach = Vector3.Dot(rightTarget - hips.position, sprintTravelDirection);
            float leftSupport = SprintSupport(leftReach, heightDifference);
            float rightSupport = SprintSupport(rightReach, -heightDifference);
            leftTarget = HoldSprintPlant(ref leftSprintPlant, leftFoot, leftSole, leftTarget,
                leftReach, leftSupport, weight, seconds);
            rightTarget = HoldSprintPlant(ref rightSprintPlant, rightFoot, rightSole, rightTarget,
                rightReach, rightSupport, weight, seconds);
            float leftGround = SprintGroundOffset(leftFoot, leftSole, leftTarget, ref leftSupport);
            float rightGround = SprintGroundOffset(rightFoot, rightSole, rightTarget, ref rightSupport);
            leftTarget += Vector3.up * (weight * leftGround);
            rightTarget += Vector3.up * (weight * rightGround);
            if (seconds > 0)
                sprintHipGroundOffset = Mathf.Lerp(sprintHipGroundOffset, 0.52f * (leftGround + rightGround),
                    1 - Mathf.Exp(-seconds / 0.06f));
            hips.position += transform.up * ((sprintHipGroundOffset - 0.034f) * weight);
            // Lower the hip when contact would otherwise ask an extended leg to reach through its limit.
            float supportDrop = Mathf.Max(SprintSupportDrop(leftThigh, leftKnee, leftFoot, leftTarget, leftReach, leftSupport),
                SprintSupportDrop(rightThigh, rightKnee, rightFoot, rightTarget, rightReach, rightSupport));
            if (seconds > 0)
                sprintSupportDrop = Mathf.MoveTowards(sprintSupportDrop, supportDrop,
                    seconds * (supportDrop > sprintSupportDrop ? 1.5f : 0.6f));
            hips.position -= Vector3.up * (weight * sprintSupportDrop);
            FitSprintLeg(leftThigh, leftKnee, leftFoot, leftToes, leftTarget, heightDifference, weight);
            FitSprintLeg(rightThigh, rightKnee, rightFoot, rightToes, rightTarget, -heightDifference, weight);
#if UNITY_EDITOR
            if (seconds > 0)
                SprintStanceSampled?.Invoke(weight, leftUnplantedTarget, rightUnplantedTarget, leftTarget, rightTarget);
#endif

            Vector3 heading = Vector3.ProjectOnPlane(chest.TransformDirection(chestForward), transform.up);
            float yaw = Vector3.SignedAngle(transform.forward, heading, transform.up);
            chest.rotation = Quaternion.AngleAxis(-0.62f * weight * yaw, transform.up) * chest.rotation;
        }

        private static Vector3 LimitInwardSprintSwing(Vector3 target, Transform thigh, Vector3 outward,
            float heightAboveOtherFoot, float weight)
        {
            // Fade out before either boot enters support; preserve the authored fore-aft swing.
            float airborne = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.10f, 0.22f, heightAboveOtherFoot));
            float excess = -Vector3.Dot(target - thigh.position, outward) - 0.04f;
            return target + outward * (Mathf.Clamp(0.5f * excess, 0, 0.02f) * airborne * weight);
        }

        private static float SprintSupport(float reach, float heightBelowOtherFoot) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.055f, 0.22f, heightBelowOtherFoot)) *
            Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.16f, 0.29f, reach)) *
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.43f, -0.22f, reach));

        private Vector3 HoldSprintPlant(ref SprintPlant plant, Transform foot, Vector3[][] sole,
            Vector3 target, float reach, float support, float weight, float seconds)
        {
            const float acquireSupport = 0.2f;
#if UNITY_EDITOR
            SprintPlantDiagnostic diagnostic = default;
            if (SprintPlantSampled != null && seconds > 0)
            {
                diagnostic.IsLeft = foot == leftFoot;
                diagnostic.Support = support;
                diagnostic.PreviousSupport = plant.PreviousSupport;
                diagnostic.Reach = reach;
                diagnostic.Input = target;
                diagnostic.PivotSection = diagnostic.PivotIndex = -1;
                diagnostic.Transition = "none";
            }
#endif
            if (seconds > 0)
            {
                Matrix4x4 pose = foot.localToWorldMatrix;
                if (support < 0.1f || (plant.Ankle.HasValue && (plant.Ankle.Value - target).sqrMagnitude > 0.22f * 0.22f))
                {
#if UNITY_EDITOR
                    if (SprintPlantSampled != null && plant.Ankle.HasValue) diagnostic.Transition = "release";
#endif
                    plant.Ankle = null;
                }
                else if (plant.Ankle.HasValue)
                {
                    // Keep the sole still at its low edge while the ankle moves with the authored boot roll.
                    Vector3 vertical = new Vector3(pose.m10 + plant.PreviousFootPose.m10,
                        pose.m11 + plant.PreviousFootPose.m11, pose.m12 + plant.PreviousFootPose.m12);
                    Vector3 pivot = default;
                    float lowest = float.PositiveInfinity;
                    for (int sectionIndex = 0; sectionIndex < sole.Length; sectionIndex++)
                    {
                        Vector3[] section = sole[sectionIndex];
                        Vector3 edge = LowestSolePoint(section, vertical, out float height);
                        if (height >= lowest) continue;
                        lowest = height;
                        pivot = edge;
#if UNITY_EDITOR
                        if (SprintPlantSampled != null)
                        {
                            diagnostic.PivotSection = sectionIndex;
                            diagnostic.PivotIndex = Array.IndexOf(section, edge);
                            diagnostic.Pivot = edge;
                        }
#endif
                    }
                    Vector3 rotationCompensation = Vector3.ProjectOnPlane(
                        plant.PreviousFootPose.MultiplyVector(pivot) - pose.MultiplyVector(pivot), Vector3.up);
                    plant.Ankle += rotationCompensation;
#if UNITY_EDITOR
                    if (SprintPlantSampled != null) diagnostic.RotationCompensation = rotationCompensation;
#endif
                    plant.Elapsed += seconds;
                }
                else if (support >= acquireSupport && reach > 0.04f && plant.PreviousTarget.HasValue)
                {
                    // Enter support at the threshold crossing, not one whole render step late.
                    Vector3 previous = plant.PreviousTarget.Value;
                    float crossing = Mathf.InverseLerp(plant.PreviousSupport, support, acquireSupport);
                    Vector3 approach = Vector3.ProjectOnPlane(target - previous, Vector3.up);
                    plant.Elapsed = (1 - crossing) * seconds;
                    plant.Ankle = target + Vector3.ClampMagnitude(
                        approach * ((0.021f - plant.Elapsed) / seconds), 0.075f);
#if UNITY_EDITOR
                    if (SprintPlantSampled != null) diagnostic.Transition = "acquire";
#endif
                }
                plant.PreviousTarget = target;
                plant.PreviousSupport = support;
                plant.PreviousFootPose = pose;
            }
            float blend = 0;
            Vector3 output = target;
            if (plant.Ankle.HasValue)
            {
                Vector3 correction = Vector3.ProjectOnPlane(plant.Ankle.Value - target, Vector3.up);
                blend = Mathf.SmoothStep(0, 1, plant.Elapsed / 0.025f) *
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 0.6f, support)) * weight;
                output += Vector3.ClampMagnitude(correction, 0.11f) * blend;
            }
#if UNITY_EDITOR
            if (SprintPlantSampled != null && seconds > 0)
            {
                diagnostic.HasAnchor = plant.Ankle.HasValue;
                diagnostic.Anchor = plant.Ankle.GetValueOrDefault();
                diagnostic.Elapsed = plant.Elapsed;
                diagnostic.Blend = blend;
                diagnostic.Output = output;
                SprintPlantSampled(diagnostic);
            }
#endif
            return output;
        }

        private static float SprintGroundOffset(Transform foot, Vector3[][] sole, Vector3 target, ref float support)
        {
            if (support == 0) return 0;
            float gap = SoleClearance(foot, sole, target - foot.position);
            if (float.IsPositiveInfinity(gap))
            {
                support = 0;
                return 0;
            }
            return Mathf.Clamp(0.005f - gap, -0.15f, 0.10f) * support;
        }

        private static float SprintSupportDrop(Transform thigh, Transform knee, Transform foot, Vector3 target,
            float reach, float support)
        {
            if (support == 0) return 0;
            // Reserve knee bend during loading but give it back as the leg extends behind the hips.
            float loading = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.075f, 0.23f, reach)) *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.24f, 0.035f, reach));
            float flexion = Mathf.Lerp(23, 42, loading) * Mathf.Deg2Rad;
            float thighLength = Vector3.Distance(thigh.position, knee.position);
            float shinLength = Vector3.Distance(knee.position, foot.position);
            float limitSquared = thighLength * thighLength + shinLength * shinLength +
                2 * thighLength * shinLength * Mathf.Cos(flexion);
            Vector3 fromAnkle = thigh.position - target;
            float verticalReach = Mathf.Sqrt(Mathf.Max(0, limitSquared - fromAnkle.x * fromAnkle.x - fromAnkle.z * fromAnkle.z));
            return Mathf.Clamp(fromAnkle.y - verticalReach, 0, 0.085f) * support;
        }

        private void FitSprintLeg(Transform thigh, Transform knee, Transform foot, Transform toes, Vector3 target,
            float heightBelowOtherFoot, float weight)
        {
            Quaternion heading = foot.rotation;
            Vector3 hint = knee.position;
            float support = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.01f, 0.08f, heightBelowOtherFoot));
            if (support > 0)
            {
                Vector3 axis = (target - thigh.position).normalized;
                Vector3 bend = Vector3.ProjectOnPlane(hint - thigh.position, axis);
                Vector3 toeHeading = Vector3.ProjectOnPlane(toes.position - foot.position, transform.up);
                Vector3 toeBend = Vector3.ProjectOnPlane(toeHeading, axis).normalized;
                float toeForward = Mathf.SmoothStep(0, 1,
                    Mathf.InverseLerp(0.035f, 0.075f, Vector3.Dot(toeHeading, transform.forward)));
                if (Vector3.Dot(bend, toeBend) > 0)
                    hint = thigh.position + Vector3.Slerp(bend, toeBend * bend.magnitude,
                        0.78f * weight * support * toeForward);
            }
            RifleArmIK.Solve(thigh, knee, foot, target, hint, extensionMargin: 0.01f);
            foot.rotation = heading;
        }

        private void GroundWalkingPose(float seconds)
        {
            if (leftSole == null) CacheSoles();
            float leftGap = SoleClearance(leftFoot, leftSole);
            float rightGap = SoleClearance(rightFoot, rightSole);
            bool leftGrounded = !float.IsPositiveInfinity(leftGap);
            bool rightGrounded = !float.IsPositiveInfinity(rightGap);
            float support = 0;
            if (leftGrounded || rightGrounded)
            {
                float clearance = Mathf.Min(leftGap, rightGap);
                float height = Mathf.Clamp(0.003f - clearance, -0.075f, 0.04f);
                hips.position += Vector3.up * (height * walkWeightBlend);
                // A lower sole carries more weight; the transfer passes through neutral at double support.
                support = leftGrounded && rightGrounded ? Mathf.Clamp((leftGap - rightGap) / 0.07f, -1, 1) :
                    leftGrounded ? -1 : 1;
            }
            walkSupportSide = Mathf.Lerp(walkSupportSide, support, 1 - Mathf.Exp(-seconds / 0.045f));
        }

        private void CacheSoles()
        {
            var skin = Array.Find(GetComponentsInChildren<SkinnedMeshRenderer>(), part => part.name == "Layered shoe soles");
            if (skin == null)
                throw new InvalidOperationException("Grounded locomotion requires the rifleman's skinned shoe soles.");
            Vector3[] vertices = skin.sharedMesh.vertices;
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            Transform[] bones = skin.bones;
            Matrix4x4[] bindPoses = skin.sharedMesh.bindposes;
            var left = new List<Vector3>();
            var right = new List<Vector3>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int index = weights[i].boneIndex0;
                Transform bone = bones[index];
                if (weights[i].weight0 < 0.999f || (bone != leftFoot && bone != rightFoot))
                    throw new InvalidOperationException("Grounded locomotion requires rigidly skinned soles on both feet.");
                (bone == leftFoot ? left : right).Add(bindPoses[index].MultiplyPoint3x4(vertices[i]));
            }
            if (left.Count == 0 || right.Count == 0)
                throw new InvalidOperationException("Grounded locomotion requires sole geometry on both feet.");
            leftSole = SplitSole(left, leftFoot.InverseTransformPoint(leftToes.position));
            rightSole = SplitSole(right, rightFoot.InverseTransformPoint(rightToes.position));
        }

        private static Vector3[][] SplitSole(List<Vector3> sole, Vector3 toe)
        {
            float back = float.PositiveInfinity, front = float.NegativeInfinity;
            toe.Normalize();
            foreach (Vector3 point in sole)
            {
                float along = Vector3.Dot(point, toe);
                back = Mathf.Min(back, along);
                front = Mathf.Max(front, along);
            }
            var sections = new[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
            foreach (Vector3 point in sole)
            {
                int section = Mathf.Min(2, (int)(3 * Mathf.InverseLerp(back, front, Vector3.Dot(point, toe))));
                sections[section].Add(point);
            }
            return Array.ConvertAll(sections, section => section.ToArray());
        }

        private static float SoleClearance(Transform foot, Vector3[][] sole, Vector3 offset = default)
        {
            Matrix4x4 pose = foot.localToWorldMatrix;
            Vector3 vertical = new Vector3(pose.m10, pose.m11, pose.m12);
            float clearance = float.PositiveInfinity;
            foreach (Vector3[] section in sole)
            {
                if (section.Length == 0) continue;
                Vector3 lowest = LowestSolePoint(section, vertical, out _);
                Vector3 contact = pose.MultiplyPoint3x4(lowest) + offset;
                if (Physics.Raycast(contact + Vector3.up * 0.12f, Vector3.down, out RaycastHit ground,
                    0.42f, 1, QueryTriggerInteraction.Ignore))
                    clearance = Mathf.Min(clearance, contact.y - ground.point.y);
            }
            return clearance;
        }

        private static Vector3 LowestSolePoint(Vector3[] section, Vector3 vertical, out float height)
        {
            Vector3 lowest = default;
            height = float.PositiveInfinity;
            foreach (Vector3 point in section)
            {
                float candidate = Vector3.Dot(point, vertical);
                if (candidate >= height) continue;
                lowest = point;
                height = candidate;
            }
            return lowest;
        }

        public void BindFirstPersonRifle(Transform weapon)
        {
            if (!IsReady || weapon == null || weapon.parent == null)
                throw new InvalidOperationException("First-person posing needs an initialized humanoid and a view-parented rifle.");
            Destroy(Rifle.gameObject);
            Rifle = weapon;
            rifleAction = Rifle.GetComponent<ServiceRifleAction>();
            combatWeapon = weapon;
            firstPerson = true;
            if (rifleAction != null && rifleAction.HasFirstPersonLoadingPose) CacheLoadingDigitSkin();
            animator.applyRootMotion = false;
            animator.speed = 0;
            combatHipsPosition = hips.localPosition;
            combatHipsRotation = hips.localRotation;
            RefreshFirstPersonPose();
        }

        public void RefreshFirstPersonPose(WeaponState weaponState = null, float afterCycle = float.PositiveInfinity)
        {
            if (!firstPerson) throw new InvalidOperationException("Bind the actual first-person rifle before posing its hands.");
            if (weaponState != null) combatWeaponState = weaponState;
            firstPersonAfterCycle = afterCycle;
            AimBlend = 1;
            IsAiming = true;
            PoseHands();
        }

        public void BeginTurn(Quaternion heading, bool preferLeft = false)
        {
            if (!IsReady || IsTurning) throw new InvalidOperationException("A ready, non-turning rifleman is required.");
            float angle = Mathf.DeltaAngle(transform.eulerAngles.y, heading.eulerAngles.y);
            if (Mathf.Abs(angle + 90) < 2) { turnState = "TurnLeft90"; turnAngle = -90; }
            else if (Mathf.Abs(angle - 90) < 2) { turnState = "TurnRight90"; turnAngle = 90; }
            else if (Mathf.Abs(Mathf.Abs(angle) - 180) < 2)
            {
                turnState = preferLeft ? "TurnLeft180" : "TurnRight180";
                turnAngle = preferLeft ? -180 : 180;
            }
            else throw new ArgumentOutOfRangeException(nameof(heading), "The study supports left and right 90 or 180 degree turns.");
            if (!animator.HasState(0, Animator.StringToHash(turnState)))
                throw new InvalidOperationException("Prepare the rifleman's authored turn states before patrolling.");
            IsAiming = false;
            turnHeading = heading;
            turnStartHeading = transform.rotation;
            turnFootStep = -1;
            closingTurn = false;
            closingClipLength = 0;
            SetLocomotionDirection(Vector3.zero);
            footAnchors[0] = leftFoot.position;
            footAnchors[1] = rightFoot.position;
            footHeadings[0] = leftFoot.rotation;
            footHeadings[1] = rightFoot.rotation;
            IsTurning = true;
            animator.SetFloat("Speed", 0);
            animator.CrossFadeInFixedTime(turnState, 0.1f, 0, 0);
        }

        private void OnAnimatorMove()
        {
            if (!IsTurning || animator.speed <= 0) return;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (closingTurn)
            {
                transform.rotation = turnHeading;
                if (state.IsName("Locomotion"))
                {
                    // Unity reports an infinite state length while a review frame is paused.
                    if (closingClipLength == 0)
                    {
                        closingClipLength = state.length * animator.speed;
                        closingStartPhase = state.normalizedTime;
                    }
                    if ((state.normalizedTime - closingStartPhase) * closingClipLength >= ClosingStepDuration * 2)
                        IsTurning = false;
                }
                return;
            }
            transform.rotation *= animator.deltaRotation;
            if (!state.IsName(turnState) || state.normalizedTime < 1) return;
            transform.rotation = turnHeading;
            closingTurn = true;
            animator.CrossFadeInFixedTime("Locomotion", 0.1f, 0, 0);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (!IsReady) return;
            CacheUpperBodyPose();
            if (!IsTurning)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0);
                animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0);
                animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0);
                return;
            }
            if (turnFootStep < 0)
            {
                // Preserve the actual last stride contacts, not the incoming idle pose.
                footHeadings[0] *= Quaternion.Inverse(leftFoot.rotation) * animator.GetIKRotation(AvatarIKGoal.LeftFoot);
                footHeadings[1] *= Quaternion.Inverse(rightFoot.rotation) * animator.GetIKRotation(AvatarIKGoal.RightFoot);
            }
            int steps = Mathf.RoundToInt(Mathf.Abs(turnAngle) / 90) * 2;
            float progress = Mathf.Clamp01(Quaternion.Angle(turnStartHeading, transform.rotation) / Mathf.Abs(turnAngle));
            float stepTime = progress * steps;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            bool settling = closingTurn && state.IsName("Locomotion");
            float settlingTime = (state.normalizedTime - closingStartPhase) * closingClipLength / ClosingStepDuration;
            int settlingStep = Mathf.Min(Mathf.FloorToInt(settlingTime), 1);
            int step = settling ? steps + settlingStep : Mathf.Min(Mathf.FloorToInt(stepTime), steps - 1);
            if (step != turnFootStep)
            {
                turnFootStep = step;
                movingFoot = (turnAngle < 0 ? 0 : 1) ^ (step % 2);
                movingFootStart = footAnchors[movingFoot];
                movingFootHeading = footHeadings[movingFoot];
                Quaternion landingHeading = settling ? turnHeading :
                    turnStartHeading * Quaternion.Euler(0, Mathf.Sign(turnAngle) * 90 * (step / 2 + 1), 0);
                Quaternion remaining = landingHeading * Quaternion.Inverse(transform.rotation);
                AvatarIKGoal movingGoal = movingFoot == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
                movingFootTarget = transform.position + remaining * (animator.GetIKPosition(movingGoal) - transform.position);
                movingFootTargetHeading = remaining * animator.GetIKRotation(movingGoal);
            }
            float phase = settling ? Mathf.Clamp01(settlingTime - settlingStep) :
                Mathf.Clamp01(stepTime - step);
            float blend = Mathf.SmoothStep(0, 1, phase);
            for (int side = 0; side < 2; side++)
            {
                AvatarIKGoal goal = side == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
                Vector3 position = side == movingFoot ? Vector3.Lerp(movingFootStart, movingFootTarget, blend) : footAnchors[side];
                Quaternion rotation = side == movingFoot ? Quaternion.Slerp(movingFootHeading, movingFootTargetHeading, blend) : footHeadings[side];
                footAnchors[side] = position;
                footHeadings[side] = rotation;
                if (side == movingFoot) position.y += Mathf.Sin(phase * Mathf.PI) * TurningFootLift;
                animator.SetIKPositionWeight(goal, 1);
                animator.SetIKRotationWeight(goal, 1);
                animator.SetIKPosition(goal, position);
                animator.SetIKRotation(goal, rotation);
            }
        }

        private Transform RequiredBone(HumanBodyBones bone)
        {
            Transform result = animator.GetBoneTransform(bone);
            if (result == null) throw new InvalidOperationException("The humanoid is missing " + bone);
            return result;
        }

        private static Quaternion GripFrame(Transform hand, string side, bool left)
        {
            Transform middle = null, index = null, little = null;
            foreach (Transform bone in hand.GetComponentsInChildren<Transform>())
            {
                if (bone.name.EndsWith(" " + side + " Finger2")) middle = bone;
                if (bone.name.EndsWith(" " + side + " Finger1")) index = bone;
                if (bone.name.EndsWith(" " + side + " Finger4")) little = bone;
            }
            if (middle == null || index == null || little == null)
                throw new InvalidOperationException("The licensed hand has no articulated finger roots.");
            Vector3 forward = hand.InverseTransformDirection(middle.position - hand.position);
            Vector3 normal = Vector3.Cross(index.position - hand.position, little.position - hand.position);
            if (left) normal = -normal;
            return Quaternion.LookRotation(forward, hand.InverseTransformDirection(normal));
        }

        private void FitFingers(Transform hand, string side, Quaternion frame)
        {
            Vector3 back = hand.TransformDirection(frame * Vector3.up);
            // Authored against posed skin: thumb through little, each with base/middle/distal source joints.
            float[,] flexion = side == "R" ? new float[,] { { 5.5f, 10, -8.5f }, { 2, 5, 4 },
                { 35, 58, 10 }, { 40, 48, 5 }, { 40, 30, 5 } } :
                new float[,] { { 48, -10, -5 }, { 55, 20, 15 }, { 55, 20, 20 }, { 45, 20, 10 }, { 10, 35, 20 } };
            float[,] clipFlexion = { { 14, 64, 55 }, { 18, 67, 49 }, { 21, 65, 36 }, { 21, 59, 31 } };
            float[,] pressFlexion = { { 76, 80, 22 }, { 48, 78, 18 } };
            for (int digit = 0; digit < 5; digit++)
                for (int joint = 0; joint < 3; joint++)
                {
                    string suffix = " " + side + " Finger" + digit + (joint == 0 ? "" : joint.ToString());
                    Transform bone = null;
                    foreach (Transform candidate in hand.GetComponentsInChildren<Transform>())
                        if (candidate.name.EndsWith(suffix)) bone = candidate;
                    if (bone == null) throw new InvalidOperationException("The rifle grip is missing " + suffix);
                    Vector3 axis = Vector3.Cross(bone.TransformDirection(Vector3.left), -back).normalized;
                    Vector3 localAxis = bone.InverseTransformDirection(axis);
                    Quaternion pose = bone.localRotation * Quaternion.AngleAxis(flexion[digit, joint], localAxis);
                    if (digit == 0 && joint == 0)
                        pose = Quaternion.AngleAxis(side == "R" ? 2 : 40, frame * Vector3.forward) * pose;
                    fingers.Add((bone, pose));
                    if (side == "R")
                    {
                        float openFlex = digit == 0 ? 0 : digit < 3 ? 9 : 13 + joint * 4;
                        Quaternion open = bone.localRotation * Quaternion.AngleAxis(openFlex, localAxis);
                        if (digit == 0 && joint == 0)
                            open = Quaternion.AngleAxis(-12, frame * Vector3.forward) * open;
                        openRightFingers[digit * 3 + joint] = (bone, open);
                        if (digit > 0)
                            clipFingers[(digit - 1) * 3 + joint] = (bone,
                                bone.localRotation * Quaternion.AngleAxis(clipFlexion[digit - 1, joint], localAxis));
                        if (digit == 1 || digit == 2)
                            pressFingers[(digit - 1) * 3 + joint] = (bone,
                                bone.localRotation * Quaternion.AngleAxis(pressFlexion[digit - 1, joint], localAxis));
                    }
                    if (side == "R" && joint == 0)
                    {
                        rightFingerRoots[digit] = bone;
                        if (digit == 2) rightPalmAnchor = hand.InverseTransformPoint(bone.position);
                    }
                    if (side == "R" && digit == 1) triggerFinger[joint] = bone;
                    if (side == "R" && digit == 0) operatingThumb[joint] = bone;
                }
        }

        private void LateUpdate()
        {
            if (!IsReady) return;
            if (combatWeapon != null) PoseHands();
            else AdvancePose(animator.speed > 0 ? Time.deltaTime : 0);
        }

        private void CacheUpperBodyPose()
        {
            spinePose = spine.localRotation;
            chestPose = chest.localRotation;
            neckPose = neck.localRotation;
            headPose = headBone.localRotation;
            shoulderPose = rightShoulder.localRotation;
            leftShoulderPose = leftShoulder.localRotation;
            rightShoulderPosition = rightShoulder.localPosition;
            leftShoulderPosition = leftShoulder.localPosition;
        }

        internal void PlayCombatRecoil() => combatRecoilAt = Time.time;

        private void PoseHands(float seconds = 0)
        {
#if UNITY_EDITOR
            if (!proceduralHandPoseEnabled) return;
#endif
            if (combatWeapon != null)
            {
                hips.localPosition = combatHipsPosition;
                hips.localRotation = combatHipsRotation;
            }
            chest.localRotation = chestPose;
            neck.localRotation = neckPose;
            headBone.localRotation = headPose;
            rightShoulder.localRotation = shoulderPose;
            leftShoulder.localRotation = leftShoulderPose;
            rightShoulder.localPosition = rightShoulderPosition;
            leftShoulder.localPosition = leftShoulderPosition;
            rightEye.localRotation = rightEyePose;
            leftEye.localRotation = leftEyePose;
            if (sprintCarryBlend > 0 || walkWeightBlend > 0)
            {
                spine.localRotation = spinePose;
                spine.rotation = Quaternion.AngleAxis(10 * sprintCarryBlend + 3 * walkWeightBlend,
                    transform.right) * spine.rotation;
                spine.rotation = Quaternion.AngleAxis(-3.2f * walkSupportSide * walkWeightBlend, transform.forward) *
                    spine.rotation;
            }
            if (sprintCarryBlend > 0 && combatStance == Stance.Standing) FitSprintStance(seconds);
            // This rig parents its thighs to the spine, so measure soles after the lean.
            if (walkWeightBlend > 0) GroundWalkingPose(seconds);
            else walkSupportSide = 0;
            if (!firstPerson && combatWeapon != null && combatStance == Stance.Standing)
            {
                // The blended torso twists beneath the carrier; keep some gait motion without dragging the gaze with it.
                float moving = Mathf.SmoothStep(0, 1, combatMoveSpeed / WalkingSpeed);
                headBone.rotation = Quaternion.Slerp(headBone.rotation, transform.rotation * headFacingFrame,
                    Mathf.Lerp(0.65f, 0.45f, walkWeightBlend) * moving * (1 - AimBlend));
            }
            Pose carry = hasControlledAimHeading && AimBlend > 0
                ? new Pose(chest.TransformPoint(rifleCarryPosition), chest.rotation * rifleCarryRotation) : default;
            if (AimBlend > 0)
            {
                chest.rotation = Quaternion.AngleAxis(15 * AimBlend, transform.right) *
                    Quaternion.AngleAxis(35 * AimBlend, transform.up) *
                    Quaternion.AngleAxis(-6 * AimBlend, transform.forward) * chest.rotation;
                rightShoulder.rotation = Quaternion.AngleAxis(45 * AimBlend, transform.forward) * rightShoulder.rotation;
                leftShoulder.rotation = Quaternion.AngleAxis(35 * AimBlend, transform.up) * leftShoulder.rotation;
                Vector3 rightAnchor = rightShoulder.position, leftAnchor = leftShoulder.position;
                Quaternion rightHeading = rightShoulder.rotation, leftHeading = leftShoulder.rotation;
                neck.rotation = Quaternion.AngleAxis(5 * AimBlend, transform.forward) * neck.rotation;
                // This Biped rig parents both clavicles to the neck, not the chest.
                rightShoulder.SetPositionAndRotation(rightAnchor, rightHeading);
                leftShoulder.SetPositionAndRotation(leftAnchor, leftHeading);
                Quaternion headAdjustment = transform.rotation * Quaternion.Euler(2.5f * AimBlend, 28 * AimBlend, -40 * AimBlend) *
                    Quaternion.Inverse(transform.rotation);
                headBone.rotation = headAdjustment * Quaternion.AngleAxis(-35 * AimBlend, transform.up) *
                    Quaternion.AngleAxis(-5 * AimBlend, transform.forward) * headBone.rotation;
                if (combatWeapon != null && combatStance != Stance.Standing)
                    headBone.rotation = Quaternion.Slerp(headBone.rotation,
                        combatAimHeading * headFacingFrame, AimBlend);
                rightEye.rotation = Quaternion.Slerp(rightEye.rotation,
                    Quaternion.FromToRotation(rightEye.TransformDirection(rightEyeForward), transform.forward) * rightEye.rotation, AimBlend);
                leftEye.rotation = Quaternion.Slerp(leftEye.rotation,
                    Quaternion.FromToRotation(leftEye.TransformDirection(leftEyeForward), transform.forward) * leftEye.rotation, AimBlend);
            }
            if (firstPerson)
            {
                if (rifleAction != null && combatWeaponState != null)
                    rifleAction.Refresh(combatWeaponState, firstPersonAfterCycle);
                Transform view = Rifle.parent;
                rightShoulder.position += view.TransformPoint(new Vector3(0.2f, -0.28f, 0.05f)) - rightUpper.position;
                leftShoulder.position += view.TransformPoint(new Vector3(-0.2f, -0.26f, 0.17f)) - leftUpper.position;
            }
            else
            {
                if (hasControlledAimHeading && AimBlend > 0)
                    Rifle.SetPositionAndRotation(carry.position, carry.rotation);
                else
                    Rifle.SetLocalPositionAndRotation(rifleCarryPosition, rifleCarryRotation);
                if (combatWeapon != null)
                {
                    float moving = movingCarryBlend * (1 - AimBlend);
                    Vector3 grip = new Vector3(0.046f, 0.025f, -0.27f);
                    Vector3 pivot = Rifle.TransformPoint(grip);
                    Rifle.rotation = Quaternion.AngleAxis(25 * moving, transform.up) * Rifle.rotation;
                    Rifle.position += pivot - Rifle.TransformPoint(grip);
                    Rifle.position += transform.TransformVector(new Vector3(-0.025f, 0.045f, -0.07f)) * moving;
                    if (sprintCarryBlend > 0)
                    {
                        pivot = Rifle.TransformPoint(grip);
                        Rifle.rotation *= Quaternion.Euler(11 * sprintCarryBlend, 0, 0);
                        Rifle.position += pivot - Rifle.TransformPoint(grip) -
                            transform.forward * (0.04f * sprintCarryBlend);
                    }
                }
            }
            if (AimBlend > 0 && !firstPerson)
            {
                Vector3 shoulder = rightUpper.position - transform.right * 0.007f;
                Quaternion heading = combatWeapon != null ? combatAimHeading : transform.rotation;
                Vector3 position = shoulder + transform.forward * 0.556f + transform.up * 0.047f;
                Rifle.SetPositionAndRotation(
                    Vector3.Lerp(Rifle.position, position, AimBlend) +
                        transform.up * (Mathf.Sin(Mathf.PI * AimBlend) * (hasControlledAimHeading ? 0.02f : 0.1f)),
                    Quaternion.Slerp(Rifle.rotation, heading, AimBlend));
            }
            if (AimBlend > 0 && !firstPerson && (combatWeapon == null || combatStance == Stance.Standing))
                FitAimingEye();
            if (!firstPerson && combatWeapon != null)
            {
                float recoil = 1 - Mathf.SmoothStep(0, 1, (Time.time - combatRecoilAt) / 0.17f);
                if (recoil > 0) ApplyCombatRecoil(recoil);
            }
            if (!firstPerson && rifleAction != null && combatWeaponState != null) rifleAction.Refresh(combatWeaponState);
            float operating = rifleAction != null ? rifleAction.HandWeight : 0;
            Quaternion carryHandFrame = Quaternion.LookRotation(new Vector3(0, -0.73f, 0.68f), Vector3.right) *
                Quaternion.Inverse(rightGripFrame);
            Quaternion handFrame = Quaternion.Slerp(carryHandFrame,
                Quaternion.LookRotation(new Vector3(-0.4f, -0.68f, 0.61f), Vector3.right) *
                    Quaternion.Inverse(rightGripFrame), firstPerson ? 0 : AimBlend);
            Vector3 rightGripLocal = new Vector3(0.046f, 0.025f, -0.27f) +
                carryHandFrame * rightPalmAnchor - handFrame * rightPalmAnchor;
            RightGrip = Rifle.TransformPoint(rightGripLocal);
            Quaternion operatingHandFrame = rifleAction != null ? rifleAction.OperatingRotation * carryHandFrame :
                Rifle.rotation * handFrame;
            if (firstPerson && rifleAction != null && rifleAction.ThumbPressWeight > 0)
            {
                float press = rifleAction.ThumbPressWeight;
                operatingHandFrame = Quaternion.AngleAxis(-8 * press, Rifle.right) *
                    Quaternion.AngleAxis(100 * press, operatingHandFrame * rightGripFrame * Vector3.forward) * operatingHandFrame;
            }
            if (operating > 0)
                RightGrip = Vector3.Lerp(RightGrip,
                    rifleAction.OperatingPalm - operatingHandFrame * rightPalmAnchor, operating);
            float elbowLift = firstPerson && rifleAction != null
                ? Mathf.Max(rifleAction.OpenHandWeight, rifleAction.ThumbPressWeight) : 0;
            Vector3 elbow = firstPerson ? Rifle.parent.TransformPoint(
                new Vector3(0.3f, -0.45f, 0.12f) + new Vector3(-0.018f, 0.047f, 0.012f) * elbowLift) :
                rightUpper.position + transform.right * 0.35f +
                    transform.up * (combatWeapon != null && combatStance == Stance.Prone ? -0.18f : 0.07f) -
                    transform.forward * 0.1f;
            float aimingElbowLimit = firstPerson || combatWeapon == null || combatStance != Stance.Standing ? 100 : 76;
            Vector3 elbowHint = Vector3.Lerp(Rifle.TransformPoint(rightElbowHint), elbow, AimBlend);
            float elbowLimit = Mathf.Lerp(64.8f, aimingElbowLimit, AimBlend);
            SolveArm(rightUpper, rightLower, RightHand, RightGrip, elbowHint, -transform.up, elbowLimit);
            Quaternion rightHandHeading = Quaternion.Slerp(Rifle.rotation * handFrame, operatingHandFrame, operating);
            if (firstPerson)
            {
                Vector3 contact = Rifle.TransformPoint(
                    new Vector3(0.046f, 0.025f, -0.27f) + carryHandFrame * rightPalmAnchor);
                if (operating > 0) contact = Vector3.Lerp(contact, rifleAction.OperatingPalm, operating);
                Vector3 handBack = rightHandHeading * rightGripFrame * Vector3.up;
                // Keep the real knuckle contact while resolving wrist flexion and reach together.
                for (int iteration = 0; iteration < 6; iteration++)
                {
                    RightGrip = contact - rightHandHeading * rightPalmAnchor;
                    SolveArm(rightUpper, rightLower, RightHand, RightGrip, elbow, -transform.up, 100);
                    Vector3 axis = (RightHand.position - rightLower.position).normalized;
                    Vector3 fingersForward = rightHandHeading * rightGripFrame * Vector3.forward;
                    Vector3 natural = Vector3.RotateTowards(axis, fingersForward, 52 * Mathf.Deg2Rad, 0);
                    rightHandHeading = Quaternion.LookRotation(natural, handBack) * Quaternion.Inverse(rightGripFrame);
                }
                RightGrip = contact - rightHandHeading * rightPalmAnchor;
                SolveArm(rightUpper, rightLower, RightHand, RightGrip, elbow, -transform.up, 100);
            }
            Vector3 palm = Rifle.rotation * handFrame * rightGripFrame * Vector3.forward;
            Vector3 forearm = (RightHand.position - rightLower.position).normalized;
            float excessBend = Vector3.Angle(forearm, palm) - 54.8f;
            if (!firstPerson && hasControlledAimHeading && AimBlend > 0 && excessBend > 0 && operating == 0)
            {
                Vector3 corrected = Vector3.RotateTowards(palm, forearm, excessBend * Mathf.Deg2Rad, 0);
                Vector3 contact = RightGrip + rightHandHeading * rightPalmAnchor;
                rightHandHeading = Quaternion.FromToRotation(palm, corrected) * rightHandHeading;
                RightGrip = contact - rightHandHeading * rightPalmAnchor;
                SolveArm(rightUpper, rightLower, RightHand, RightGrip, elbowHint, -transform.up, elbowLimit);
            }
            else if (excessBend > 0 && operating == 0 && (combatWeapon == null || AimBlend < 1))
            {
                // Counter-rotate the carry about its fixed grip instead of over-bending the wrist.
                Vector3 corrected = Vector3.RotateTowards(palm, forearm, excessBend * Mathf.Deg2Rad, 0);
                Rifle.rotation = Quaternion.FromToRotation(palm, corrected) * Rifle.rotation;
                Rifle.position += RightGrip - Rifle.TransformPoint(rightGripLocal);
                rifleAction?.RefreshMuzzleTrace();
            }
            float supportGrip = firstPerson ? 0.06f :
                Mathf.Lerp(Mathf.Lerp(0.245f, 0.075f, sprintCarryBlend), 0.19f, AimBlend);
            LeftGrip = Rifle.TransformPoint(new Vector3(-0.064f, -0.069f, supportGrip));
            Vector3 supportElbow = firstPerson ? Rifle.parent.TransformPoint(new Vector3(-0.34f, -0.32f, 0.2f)) :
                leftUpper.position - transform.right * 0.6f -
                    transform.up * 0.1f + transform.forward * 0.15f;
            SolveArm(leftUpper, leftLower, LeftHand, LeftGrip,
                Vector3.Lerp(Rifle.TransformPoint(leftElbowHint), supportElbow, AimBlend));
            RightHand.rotation = firstPerson || (hasControlledAimHeading && AimBlend > 0) ? rightHandHeading :
                Quaternion.Slerp(Rifle.rotation * handFrame, operatingHandFrame, operating);
            LeftHand.rotation = Quaternion.LookRotation(Rifle.right + Rifle.up * 0.2f, -Rifle.up) *
                Quaternion.Inverse(leftGripFrame);
            foreach (var finger in fingers) finger.bone.localRotation = finger.rotation;
            float gripWeight = firstPerson ? 1 - operating : operating < 0.5f ? 1 : 0;
            if (firstPerson && rifleAction != null && combatWeaponState != null && combatWeaponState.IsReloading)
                gripWeight = Mathf.Max(gripWeight,
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.88f, 1, rifleAction.ReloadProgress)));
            if (operating > 0)
            {
                Vector3 back = RightHand.TransformDirection(rightGripFrame * Vector3.up);
                float flexWeight = firstPerson ? 1 - gripWeight : operating;
                for (int i = 0; i < triggerFinger.Length; i++)
                {
                    Transform joint = triggerFinger[i];
                    Vector3 axis = Vector3.Cross(joint.TransformDirection(Vector3.left), -back).normalized;
                    joint.rotation = Quaternion.AngleAxis((i == 0 ? 43 : i == 1 ? 50 : 12) * flexWeight, axis) *
                        joint.rotation;
                }
            }
            if (AimBlend > 0 && gripWeight > 0)
            {
                Quaternion fingerFrame = Quaternion.Slerp(Quaternion.identity,
                    Quaternion.Inverse(handFrame) * carryHandFrame, gripWeight);
                foreach (Transform root in rightFingerRoots) root.localRotation = fingerFrame * root.localRotation;
                Transform thumb = rightFingerRoots[0];
                thumb.rotation = Quaternion.AngleAxis(-6 * AimBlend * gripWeight, Rifle.forward) *
                    Quaternion.AngleAxis((firstPerson ? 0 : -40) * AimBlend * gripWeight, Rifle.up) * thumb.rotation;
            }
            for (int i = 0; i < triggerFinger.Length && gripWeight > 0; i++)
            {
                Transform joint = triggerFinger[i];
                Vector3 direction = Rifle.forward - Rifle.right * (0.16f + 0.008f * AimBlend) -
                    Rifle.up * (0.03f + i * 0.04f);
                Quaternion grippingRotation =
                    Quaternion.FromToRotation(joint.TransformDirection(Vector3.left), direction) * joint.rotation;
                joint.rotation = Quaternion.Slerp(joint.rotation, grippingRotation, gripWeight);
            }
            if (firstPerson && rifleAction != null && rifleAction.OpenHandWeight > 0)
                foreach (var finger in openRightFingers)
                    finger.bone.localRotation = Quaternion.Slerp(finger.bone.localRotation, finger.rotation,
                        rifleAction.OpenHandWeight);
            if (rifleAction != null)
            {
                float press = rifleAction.ThumbPressWeight;
                if (firstPerson && rifleAction.ClipSupportWeight > 0)
                    foreach (var finger in clipFingers)
                        finger.bone.localRotation = Quaternion.Slerp(finger.bone.localRotation, finger.rotation,
                            rifleAction.ClipSupportWeight);
                if (firstPerson && press > 0)
                    foreach (var finger in pressFingers)
                        finger.bone.localRotation = Quaternion.Slerp(finger.bone.localRotation, finger.rotation, press);
                if (firstPerson && rifleAction.VisibleStackEdge is Vector3 side && rifleAction.ClipSideWeight > 0)
                    for (int digit = 1; digit < rightFingerRoots.Length; digit++)
                        KeepLoadingDigitOutside(digit, clipFingers[(digit - 1) * 3 + 2].bone, side,
                            rifleAction.ClipSide, rifleAction.ClipUp, 68 * Mathf.Min(1, rifleAction.ClipSideWeight * 2));
                float thumbWeight = Mathf.Max(press, rifleAction.ClipGripWeight);
                if (thumbWeight > 0)
                {
                    PoseLoadingThumb(rifleAction.LoadingThumbTarget, thumbWeight);
                    if (firstPerson && rifleAction.VisibleStackEdge is Vector3 top)
                        KeepLoadingDigitOutside(0, operatingThumb[2], top, rifleAction.ClipUp, rifleAction.ClipSide, 42);
                }
            }
        }

        private void ApplyCombatRecoil(float recoil)
        {
            Vector3 shoulderKick = (-transform.forward * 0.034f + transform.up * 0.012f) * recoil;
            Quaternion shoulderTilt = Quaternion.AngleAxis(-3 * recoil, transform.right);
            chest.rotation = shoulderTilt * chest.rotation;
            rightShoulder.SetPositionAndRotation(rightShoulder.position + shoulderKick,
                shoulderTilt * rightShoulder.rotation);
            leftShoulder.position += shoulderKick * 0.4f;
            Vector3 pivot = new Vector3(0, 0, -0.27f);
            Vector3 grip = Rifle.TransformPoint(pivot);
            Rifle.rotation = Quaternion.AngleAxis(-5 * recoil, Rifle.right) * Rifle.rotation;
            Rifle.position += grip - Rifle.TransformPoint(pivot) + shoulderKick;
        }

        private void CacheLoadingDigitSkin()
        {
            var skin = Array.Find(GetComponentsInChildren<SkinnedMeshRenderer>(),
                part => part.enabled && part.name == "Articulated hands");
            if (skin == null) throw new InvalidOperationException("The viewmodel is missing its articulated hand mesh.");
            Mesh mesh = skin.sharedMesh;
            Matrix4x4[] toJoint = mesh.bindposes;
            Transform[] bones = skin.bones;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            loadingDigitSkin = new List<(Transform joint, Vector3 bindPoint)>[5];
            for (int digit = 0; digit < loadingDigitSkin.Length; digit++)
            {
                var samples = new List<(Transform, Vector3)>();
                for (int i = 0; i < vertices.Length; i++)
                {
                    int bone = weights[i].boneIndex0;
                    if (digit == 0 ? bones[bone] == operatingThumb[2] : bones[bone].IsChildOf(rightFingerRoots[digit]))
                        samples.Add((bones[bone], toJoint[bone].MultiplyPoint3x4(vertices[i])));
                }
                if (samples.Count == 0) throw new InvalidOperationException($"The loading hand has no skin on digit {digit}.");
                loadingDigitSkin[digit] = samples;
            }
        }

        private void KeepLoadingDigitOutside(int digit, Transform tip, Vector3 edge, Vector3 outside,
            Vector3 fallbackAxis, float limit)
        {
            Transform root = rightFingerRoots[digit];
            Vector3 pivot = root.position;
            Vector3 axis = Vector3.Cross(tip.position - pivot, outside).normalized;
            if (axis == Vector3.zero) axis = fallbackAxis;
            digitOffsets.Clear();
            foreach (var (joint, point) in loadingDigitSkin[digit])
                digitOffsets.Add(joint.TransformPoint(point) - pivot);
            float pivotClearance = Vector3.Dot(pivot - edge, outside);
            float Clearance(float angle)
            {
                Quaternion rotation = Quaternion.AngleAxis(angle, axis);
                float lowest = float.PositiveInfinity;
                foreach (Vector3 offset in digitOffsets)
                    lowest = Mathf.Min(lowest, Vector3.Dot(rotation * offset, outside));
                return pivotClearance + lowest;
            }

            if (Clearance(0) >= 0) return;
            float low = 0, high = limit;
            for (int i = 0; i < 7; i++)
            {
                float mid = (low + high) * 0.5f;
                if (Clearance(mid) < 0) low = mid;
                else high = mid;
            }
            root.rotation = Quaternion.AngleAxis(high, axis) * root.rotation;
        }

        private void PoseLoadingThumb(Vector3 target, float weight)
        {
            Quaternion proximal = operatingThumb[0].localRotation;
            Quaternion middle = operatingThumb[1].localRotation;
            Quaternion distal = operatingThumb[2].localRotation;
            float middleFlex = 0, distalFlex = 0;
            float padLength = firstPerson ? 0.024f : 0.014f;
            for (int iteration = 0; iteration < 5; iteration++)
                for (int index = 2; index >= 0; index--)
                {
                    Transform joint = operatingThumb[index];
                    Vector3 tip = operatingThumb[2].position + operatingThumb[2].TransformDirection(Vector3.left) * padLength;
                    Vector3 from = tip - joint.position, to = target - joint.position;
                    if (index == 0)
                    {
                        Quaternion correction = Quaternion.FromToRotation(from, to);
                        joint.rotation = Quaternion.RotateTowards(Quaternion.identity, correction, 25) * joint.rotation;
                        joint.localRotation = Quaternion.RotateTowards(proximal, joint.localRotation, 85);
                        continue;
                    }
                    Vector3 back = RightHand.TransformDirection(rightGripFrame * Vector3.up);
                    Vector3 hinge = Vector3.Cross(joint.TransformDirection(Vector3.left), -back).normalized;
                    float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(from, hinge),
                        Vector3.ProjectOnPlane(to, hinge), hinge);
                    float previous = index == 1 ? middleFlex : distalFlex;
                    float next = Mathf.Clamp(previous + Mathf.Clamp(angle, -25, 25), -15, 65);
                    joint.rotation = Quaternion.AngleAxis(next - previous, hinge) * joint.rotation;
                    if (index == 1) middleFlex = next;
                    else distalFlex = next;
                }
            operatingThumb[0].localRotation = Quaternion.Slerp(proximal, operatingThumb[0].localRotation, weight);
            operatingThumb[1].localRotation = Quaternion.Slerp(middle, operatingThumb[1].localRotation, weight);
            operatingThumb[2].localRotation = Quaternion.Slerp(distal, operatingThumb[2].localRotation, weight);
        }

        internal static Vector3? CacheEyeSkinCenter(Transform root, Transform rightEye)
        {
            foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.name != "Licensed human skin") continue;
                int eye = Array.IndexOf(skin.bones, rightEye);
                if (eye < 0) throw new InvalidOperationException("The licensed face needs its right-eye joint.");
                var posed = new Mesh();
                try
                {
                    skin.BakeMesh(posed, false);
                    Vector3[] vertices = posed.vertices;
                    BoneWeight[] weights = skin.sharedMesh.boneWeights;
                    Vector3 center = Vector3.zero;
                    int count = 0;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        BoneWeight w = weights[i];
                        float amount = (w.boneIndex0 == eye ? w.weight0 : 0) +
                            (w.boneIndex1 == eye ? w.weight1 : 0) +
                            (w.boneIndex2 == eye ? w.weight2 : 0) +
                            (w.boneIndex3 == eye ? w.weight3 : 0);
                        if (amount < 0.5f) continue;
                        center += rightEye.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]));
                        count++;
                    }
                    if (count > 0) return center / count;
                    throw new InvalidOperationException("The licensed face needs visible right-eye skin.");
                }
                finally { Destroy(posed); }
            }
            // The first-person asset deliberately contains only arms.
            return null;
        }

        private void FitAimingEye()
        {
            if (!rightEyeSkinCenter.HasValue)
                throw new InvalidOperationException("Third-person sight alignment requires the licensed visible face.");
            Vector3 eye = Rifle.InverseTransformPoint(rightEye.TransformPoint(rightEyeSkinCenter.Value));
            Vector3 origin = Rifle.InverseTransformPoint(neck.position);
            Vector3 head = Rifle.InverseTransformPoint(headBone.position);
            // Leave a small skin clearance over the comb rather than bury the cheek to center the eye surface.
            Vector3 target = head + new Vector3(-eye.x, 0.0425f - eye.y, 0) * AimBlend;
            float length = Vector3.Distance(origin, head);
            Vector3 transverse = target - origin;
            float remaining = length * length - transverse.x * transverse.x - transverse.y * transverse.y;
            // Keep the neck-to-head segment at its authored length; depth is free behind the rear sight.
            target.z = origin.z + Mathf.Sign(head.z - origin.z) * Mathf.Sqrt(Mathf.Max(0, remaining));
            Quaternion headHeading = headBone.rotation;
            Vector3 rightAnchor = rightShoulder.position, leftAnchor = leftShoulder.position;
            Quaternion rightHeading = rightShoulder.rotation, leftHeading = leftShoulder.rotation;
            neck.rotation = Quaternion.RotateTowards(neck.rotation,
                Quaternion.FromToRotation(headBone.position - neck.position,
                    Rifle.TransformPoint(target) - neck.position) * neck.rotation, 25 * AimBlend);
            headBone.rotation = headHeading;
            rightShoulder.SetPositionAndRotation(rightAnchor, rightHeading);
            leftShoulder.SetPositionAndRotation(leftAnchor, leftHeading);
        }

        private static void SolveArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint,
            Vector3 down = default, float maximumElbowAngle = 64.8f)
            => RifleArmIK.Solve(upper, lower, hand, target, hint, down, maximumElbowAngle);
    }
}
