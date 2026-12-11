using System;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    [DefaultExecutionOrder(10000)]
    public sealed class KevinSkirmishStudy : MonoBehaviour
    {
        private Behaviour demo;
        private Animator animator;
        private int movementLayer;
        private int proneLayer;
        private string currentMovement;
        private string currentProne;
        private HumanPoseHandler sourcePose;
        private HumanPoseHandler targetPose;
        private bool copyProne;
        private NraRifleman sourceRifleman;
        private Transform replacement;
        private ServiceRifleAction replacementAction;
        private AoaiRigTransfer transfer;
        private WeaponState currentWeapon;
        private Stance currentStance;
        private Transform rightUpper, rightLower, rightHand, leftUpper, leftLower, leftHand;
        private Transform leftThigh, leftKnee, leftFoot, rightThigh, rightKnee, rightFoot;
        private float sourceWeight;
        private float proneSupportWeight;
        private HumanPose sourceHumanPose, targetHumanPose;
        private HumanPose postureStartPose;
        private float postureTransitionElapsed;
        private bool postureTransitioning;
        private Animator sourceAnimator;
        private Renderer[] allRenderers;
        private bool usingNativeRig;
        private int nativeAimLayer;
        private Quaternion nativeRightFrame, nativeLeftFrame;
        private Vector3 nativeRightPalm, nativeLeftPalm, nativeEye;
        private Transform nativeHead, nativeSpine, nativeNeck;
        private float nativeCrouchWeight;
        private float nativeProneWeight, nativeGroundOffset;
        private Quaternion nativeHeadFacingFrame;
        private int[] nativeFingerMuscles;
        private (Transform bone, Vector3 position)[] nativeSoleContacts;
        public Renderer[] Renderers { get; private set; }
        public Animator Animator => animator;
        public Transform Rifle => replacement;
        public bool WeaponAligned => usingNativeRig ? sourceWeight >= 0.99f &&
            Quaternion.Angle(replacement.rotation, sourceRifleman.Rifle.rotation) <= 2 &&
            Vector3.Distance(rightHand.position, nativeRightTarget) <= 0.035f &&
            Vector3.Distance(leftHand.position, nativeLeftTarget) <= 0.035f :
            !postureTransitioning && sourceWeight >= 0.99f &&
                Vector3.Distance(replacement.position, sourceRifleman.Rifle.position) <= 0.02f &&
                Quaternion.Angle(replacement.rotation, sourceRifleman.Rifle.rotation) <= 2;
        private Vector3 nativeRightTarget, nativeLeftTarget;
#if UNITY_EDITOR
        public Vector3 UnadjustedRightHand { get; private set; }
        public Vector3 CarryLeftTarget { get; private set; }
        public float SourceWeight => sourceWeight;
#endif

        public void Initialize(PrototypeArt art, NraRifleman sourceRifleman, int uniformSlot,
            GameObject nativeAppearancePrefab = null)
        {
            foreach (MonoBehaviour component in GetComponentsInChildren<MonoBehaviour>(true))
                if (component != null && component.GetType().FullName == "KevinIglesias.HumanSoldierController")
                    demo = component;
            animator = GetComponentInChildren<Animator>();
            transfer = GetComponent<AoaiRigTransfer>();
            Animator source = sourceRifleman != null ? sourceRifleman.GetComponent<Animator>() : null;
            if (demo == null || animator == null || transfer == null || !animator.isHuman ||
                art == null || source == null || !source.isHuman)
                throw new InvalidOperationException("The Kevin study prefab is incomplete.");
            this.sourceRifleman = sourceRifleman;
            sourceAnimator = source;
            movementLayer = animator.GetLayerIndex("Movement");
            proneLayer = animator.GetLayerIndex("Prone");
            int weaponLayer = animator.GetLayerIndex("Weapon Hold Arms");
            if (movementLayer < 0 || proneLayer < 0 || weaponLayer < 0 ||
                !animator.HasState(weaponLayer, Animator.StringToHash("Weapon Hold Arms.Rifle")))
                throw new InvalidOperationException("The approved animator is missing a required animation layer.");
            foreach (string state in new[] { "None", "Walk", "Run", "WalkBackward", "RunBackward", "StrafeL", "StrafeR", "Crouch", "Crouch Walk" })
                if (!animator.HasState(movementLayer, Animator.StringToHash("Movement." + state)))
                    throw new InvalidOperationException("The pilot animator is missing Movement." + state);
            foreach (string state in new[] { "None", "Prone Rifle Idle", "Rifle Crawling" })
                if (!animator.HasState(proneLayer, Animator.StringToHash("Prone." + state)))
                    throw new InvalidOperationException("The pilot animator is missing Prone." + state);
            GameObject defaultAppearance = transfer.sourcePrefab;
            transfer.sourcePrefab = nativeAppearancePrefab != null ? nativeAppearancePrefab :
                Human1SkirmishAppearance.ResolveSourcePrefab(defaultAppearance);
            bool usingHuman1 = nativeAppearancePrefab == null && transfer.sourcePrefab != defaultAppearance;
            usingNativeRig = usingHuman1 || nativeAppearancePrefab != null;
            transfer.Initialize(useSourceRig: usingNativeRig);
            animator = transfer.targetAnimator;
            sourcePose = new HumanPoseHandler(source.avatar, source.transform);
            targetPose = new HumanPoseHandler(animator.avatar, animator.transform);
            rightUpper = RequiredBone(HumanBodyBones.RightUpperArm);
            rightLower = RequiredBone(HumanBodyBones.RightLowerArm);
            rightHand = RequiredBone(HumanBodyBones.RightHand);
            leftUpper = RequiredBone(HumanBodyBones.LeftUpperArm);
            leftLower = RequiredBone(HumanBodyBones.LeftLowerArm);
            leftHand = RequiredBone(HumanBodyBones.LeftHand);
            leftThigh = RequiredBone(HumanBodyBones.LeftUpperLeg);
            leftKnee = RequiredBone(HumanBodyBones.LeftLowerLeg);
            leftFoot = RequiredBone(HumanBodyBones.LeftFoot);
            rightThigh = RequiredBone(HumanBodyBones.RightUpperLeg);
            rightKnee = RequiredBone(HumanBodyBones.RightLowerLeg);
            rightFoot = RequiredBone(HumanBodyBones.RightFoot);
            foreach (Renderer renderer in transfer.rifle.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            replacement = art.CreateServiceRifle(usingNativeRig ? animator.transform : transfer.rifle);
            replacement.localScale = Vector3.one * PrototypeArt.WorldServiceRifleScale;
            replacement.localPosition = new Vector3(0, 0, 0.08f);
            replacementAction = replacement.GetComponent<ServiceRifleAction>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            demo.enabled = false;
            animator.Play("Weapon Hold Arms.Rifle", weaponLayer, 0);
            var rendererList = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled && renderer.gameObject.activeInHierarchy) rendererList.Add(renderer);
            Renderers = rendererList.ToArray();
            if (usingHuman1)
                Human1SkirmishAppearance.ApplyUniform(Renderers, uniformSlot);
            if (usingNativeRig)
            {
                InitializeNativeGrip();
                if (!usingHuman1) InitializeNativeSoles();
            }
            allRenderers = GetComponentsInChildren<Renderer>(true);
            currentMovement = "None";
            currentProne = "None";
        }

        public void SetVisible(bool visible)
        {
            foreach (Renderer renderer in allRenderers)
                if (renderer != null) renderer.forceRenderingOff = !visible;
        }

        public void Step(Vector3 velocity, Stance stance, WeaponState weapon)
        {
            if (demo == null || weapon == null) throw new InvalidOperationException("The study visual is not initialized.");
            if (!usingNativeRig && currentWeapon != null && stance != currentStance)
            {
                targetPose.GetHumanPose(ref postureStartPose);
                postureTransitionElapsed = 0;
                postureTransitioning = true;
            }
            currentWeapon = weapon;
            currentStance = stance;
            if (usingNativeRig)
            {
                animator.SetLayerWeight(nativeAimLayer, sourceRifleman.AimBlend);
                animator.Play("Reload.Rifle Aim 01", nativeAimLayer, 0.5f);
            }
            Vector3 local = transform.InverseTransformDirection(velocity);
            copyProne = stance == Stance.Prone;
            float speed = new Vector2(local.x, local.z).magnitude;
            string requested = "None";
            if (speed >= 0.1f)
            {
                if (Mathf.Abs(local.x) > Mathf.Abs(local.z))
                    requested = local.x < 0 ? "StrafeL" : "StrafeR";
                else if (local.z < 0)
                    requested = speed > 1.8f ? "RunBackward" : "WalkBackward";
                else
                    requested = speed > 1.8f ? "Run" : "Walk";
            }
            if (stance == Stance.Crouching)
                requested = speed >= 0.1f ? "Crouch Walk" : "Crouch";
            else if (stance == Stance.Prone)
                requested = "None";
            if (requested != currentMovement)
            {
                animator.CrossFadeInFixedTime("Movement." + requested, usingNativeRig ? 0.2f : 0.1f, movementLayer);
                currentMovement = requested;
            }
            string prone = stance == Stance.Prone ?
                (speed >= 0.1f ? "Rifle Crawling" : "Prone Rifle Idle") : "None";
            if (prone != currentProne)
            {
                animator.CrossFadeInFixedTime("Prone." + prone, usingNativeRig ? 0.3f : 0.1f, proneLayer);
                currentProne = prone;
            }
        }

        private void LateUpdate()
        {
            if (currentWeapon == null) return;
            if (usingNativeRig)
            {
                PoseNativeRifle();
                return;
            }
            if (sourcePose == null || targetPose == null) return;
            float requestedWeight = copyProne || currentWeapon.IsCycling || currentWeapon.IsReloading ?
                1 : sourceRifleman.AimBlend;
            float blendTime = requestedWeight < sourceWeight && !copyProne ? 0.3f : 0.12f;
            sourceWeight = Mathf.MoveTowards(sourceWeight, requestedWeight, Time.deltaTime / blendTime);
            if (sourceWeight > 0 || postureTransitioning)
            {
                targetPose.GetHumanPose(ref targetHumanPose);
                if (sourceWeight > 0)
                {
                    sourcePose.GetHumanPose(ref sourceHumanPose);
                    targetHumanPose.bodyPosition = Vector3.Lerp(targetHumanPose.bodyPosition, sourceHumanPose.bodyPosition, sourceWeight);
                    targetHumanPose.bodyRotation = Quaternion.Slerp(targetHumanPose.bodyRotation, sourceHumanPose.bodyRotation, sourceWeight);
                    for (int i = 0; i < targetHumanPose.muscles.Length; i++)
                        targetHumanPose.muscles[i] = Mathf.Lerp(targetHumanPose.muscles[i], sourceHumanPose.muscles[i], sourceWeight);
                }
                if (postureTransitioning)
                {
                    postureTransitionElapsed += Time.deltaTime;
                    float blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01(postureTransitionElapsed / 0.4f));
                    targetHumanPose.bodyPosition = Vector3.Lerp(postureStartPose.bodyPosition, targetHumanPose.bodyPosition, blend);
                    targetHumanPose.bodyRotation = Quaternion.Slerp(postureStartPose.bodyRotation, targetHumanPose.bodyRotation, blend);
                    for (int i = 0; i < targetHumanPose.muscles.Length; i++)
                        targetHumanPose.muscles[i] = Mathf.Lerp(postureStartPose.muscles[i], targetHumanPose.muscles[i], blend);
                    if (blend >= 1) postureTransitioning = false;
                }
                targetPose.SetHumanPose(ref targetHumanPose);
            }
            proneSupportWeight = Mathf.MoveTowards(proneSupportWeight, copyProne ? 1 : 0, Time.deltaTime / 0.3f);
            if (proneSupportWeight > 0)
            {
                float floor = transform.position.y;
                if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down,
                    out RaycastHit ground, 1, 1, QueryTriggerInteraction.Ignore))
                    floor = ground.point.y;
                LiftProneKnee(leftThigh, leftKnee, leftFoot, floor, proneSupportWeight);
                LiftProneKnee(rightThigh, rightKnee, rightFoot, floor, proneSupportWeight);
            }
            Vector3 leftCarry = transfer.rifle.InverseTransformPoint(leftHand.position);
            Quaternion rightRotation = rightHand.rotation;
            Quaternion leftRotation = leftHand.rotation;
#if UNITY_EDITOR
            UnadjustedRightHand = rightHand.position;
#endif
            float carryWeight = 1 - sourceWeight;
            Vector3 lower = -transform.up * ((currentStance == Stance.Standing ? 0.15f : 0.09f) * carryWeight);
            if (currentStance == Stance.Standing) lower += transform.forward * (0.09f * carryWeight);
            Vector3 carryElbow = rightLower.position + lower;
            if (currentStance == Stance.Standing)
                carryElbow -= (transform.right * 0.07f + transform.up * 0.08f) * carryWeight;
            RifleArmIK.Solve(rightUpper, rightLower, rightHand, rightHand.position + lower,
                carryElbow);
            rightHand.rotation = rightRotation;
            Vector3 carryPosition = transfer.rifle.TransformPoint(new Vector3(0, 0, 0.08f));
            Quaternion carryRotation = transfer.rifle.rotation;
            Vector3 carryLeftTarget = transfer.rifle.TransformPoint(leftCarry);
            if (currentStance == Stance.Standing)
            {
                Quaternion yaw = Quaternion.AngleAxis(-25 * carryWeight, transform.up);
                carryPosition = rightHand.position + yaw * (carryPosition - rightHand.position);
                carryLeftTarget = rightHand.position + yaw * (carryLeftTarget - rightHand.position);
                carryRotation = yaw * carryRotation;
                rightRotation = yaw * rightRotation;
                leftRotation = yaw * leftRotation;
            }
            Vector3 rightTarget = Vector3.Lerp(rightHand.position, sourceRifleman.RightHand.position, sourceWeight);
            Vector3 sourceLeftTarget = sourceRifleman.LeftHand.position;
            float leftReach = Vector3.Distance(leftUpper.position, leftLower.position) +
                Vector3.Distance(leftLower.position, leftHand.position) - 0.01f;
            for (float distance = 0; distance < 0.18f && Vector3.Distance(leftUpper.position, sourceLeftTarget) > leftReach;
                distance += 0.01f)
                sourceLeftTarget -= sourceRifleman.Rifle.forward * 0.01f;
            Vector3 leftTarget = Vector3.Lerp(carryLeftTarget, sourceLeftTarget, sourceWeight);
#if UNITY_EDITOR
            CarryLeftTarget = leftTarget;
#endif
            Vector3 rightHint = Vector3.Lerp(rightLower.position,
                sourceAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm).position, sourceWeight);
            if (currentStance == Stance.Standing)
                rightHint -= (transform.up * 0.12f + transform.right * 0.1f) * carryWeight;
            Vector3 leftHint = Vector3.Lerp(leftLower.position,
                sourceAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position, sourceWeight);
            RifleArmIK.Solve(rightUpper, rightLower, rightHand, rightTarget, rightHint);
            RifleArmIK.Solve(leftUpper, leftLower, leftHand, leftTarget, leftHint);
            rightHand.rotation = Quaternion.Slerp(rightRotation,
                sourceRifleman.RightHand.rotation * transfer.HandFrames[(int)HumanBodyBones.RightHand], sourceWeight);
            leftHand.rotation = Quaternion.Slerp(leftRotation,
                sourceRifleman.LeftHand.rotation * transfer.HandFrames[(int)HumanBodyBones.LeftHand], sourceWeight);
            transfer.UpdateFingers(sourceAnimator, sourceWeight);
            replacement.SetPositionAndRotation(Vector3.Lerp(carryPosition, sourceRifleman.Rifle.position, sourceWeight),
                Quaternion.Slerp(carryRotation, sourceRifleman.Rifle.rotation, sourceWeight));
            replacementAction.Refresh(currentWeapon);
        }

        private void InitializeNativeGrip()
        {
            nativeAimLayer = animator.GetLayerIndex("Reload");
            if (nativeAimLayer < 0 ||
                !animator.HasState(nativeAimLayer, Animator.StringToHash("Reload.Rifle Aim 01")))
                throw new InvalidOperationException("Native rifle animation requires the authored rifle aim pose.");
            nativeRightFrame = HandFrame(animator, false);
            nativeLeftFrame = HandFrame(animator, true);
            nativeRightPalm = rightHand.InverseTransformPoint(RequiredBone(HumanBodyBones.RightMiddleProximal).position);
            nativeLeftPalm = leftHand.InverseTransformPoint(RequiredBone(HumanBodyBones.LeftMiddleProximal).position);
            nativeHead = RequiredBone(HumanBodyBones.Head);
            nativeHeadFacingFrame = Quaternion.Inverse(transform.rotation) * nativeHead.rotation;
            nativeSpine = RequiredBone(HumanBodyBones.Spine);
            nativeNeck = RequiredBone(HumanBodyBones.Neck);
            var fingerMuscles = new System.Collections.Generic.List<int>();
            string[] muscleNames = HumanTrait.MuscleName;
            for (int i = 0; i < muscleNames.Length; i++)
                if (muscleNames[i].Contains("Thumb") || muscleNames[i].Contains("Index") ||
                    muscleNames[i].Contains("Middle") || muscleNames[i].Contains("Ring") ||
                    muscleNames[i].Contains("Little"))
                    fingerMuscles.Add(i);
            nativeFingerMuscles = fingerMuscles.ToArray();
            var eyes = Array.Find(Renderers, part => part.name == "Human1 Eyes") as SkinnedMeshRenderer;
            if (eyes != null)
            {
                var mesh = new Mesh();
                try
                {
                    eyes.BakeMesh(mesh);
                    nativeEye = nativeHead.InverseTransformPoint(eyes.transform.TransformPoint(mesh.bounds.center) +
                        transform.right * 0.032f);
                }
                finally { Destroy(mesh); }
            }
            else
            {
                Transform rightEye = Array.Find(nativeHead.GetComponentsInChildren<Transform>(),
                    joint => joint.name.EndsWith(" REye"));
                if (rightEye == null)
                    throw new InvalidOperationException("Native rifle alignment requires the visible right eye.");
                Vector3? center = NraRifleman.CacheEyeSkinCenter(animator.transform, rightEye);
                if (!center.HasValue)
                    throw new InvalidOperationException("Native rifle alignment requires a skinned face.");
                nativeEye = nativeHead.InverseTransformPoint(rightEye.TransformPoint(center.Value));
            }
            animator.SetLayerWeight(nativeAimLayer, 0);
        }

        private static Quaternion HandFrame(Animator rig, bool left)
        {
            Transform hand = rig.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform middle = rig.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Transform index = rig.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            Transform little = rig.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            if (hand == null || middle == null || index == null || little == null)
                throw new InvalidOperationException("Rifle posing requires both articulated hands.");
            Vector3 normal = Vector3.Cross(index.position - hand.position, little.position - hand.position);
            return Quaternion.LookRotation(hand.InverseTransformDirection(middle.position - hand.position),
                hand.InverseTransformDirection(left ? -normal : normal));
        }

        private void InitializeNativeSoles()
        {
            var soles = Array.Find(Renderers, part => part.name == "Layered shoe soles") as SkinnedMeshRenderer;
            if (soles == null) throw new InvalidOperationException("The opposing native rig requires its shoe soles.");
            var mesh = new Mesh();
            try
            {
                soles.BakeMesh(mesh);
                Vector3[] vertices = mesh.vertices;
                BoneWeight[] weights = soles.sharedMesh.boneWeights;
                Transform[] bones = soles.bones;
                nativeSoleContacts = new (Transform, Vector3)[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (weights[i].weight0 < 0.999f)
                        throw new InvalidOperationException("Opposing sole contacts require the existing rigid-foot skin.");
                    Transform bone = bones[weights[i].boneIndex0];
                    nativeSoleContacts[i] = (bone,
                        bone.InverseTransformPoint(soles.transform.TransformPoint(vertices[i])));
                }
            }
            finally { Destroy(mesh); }
        }

        private void PoseNativeRifle()
        {
            animator.transform.position -= transform.up * nativeGroundOffset;
            targetPose.GetHumanPose(ref targetHumanPose);
            sourcePose.GetHumanPose(ref sourceHumanPose);
            foreach (int i in nativeFingerMuscles) targetHumanPose.muscles[i] = sourceHumanPose.muscles[i];
            targetPose.SetHumanPose(ref targetHumanPose);
            nativeCrouchWeight = Mathf.MoveTowards(nativeCrouchWeight,
                currentStance == Stance.Crouching ? 1 : 0, Time.deltaTime / 0.2f);
            nativeProneWeight = Mathf.MoveTowards(nativeProneWeight,
                currentStance == Stance.Prone ? 1 : 0, Time.deltaTime / 0.3f);
            if (nativeCrouchWeight > 0)
            {
                // The Biped crouch's pelvis tilt must not tip the separate upper-body aim pose backwards.
                Vector3 upright = transform.up + transform.forward * 0.12f;
                Quaternion correction = Quaternion.FromToRotation(nativeNeck.position - nativeSpine.position, upright);
                nativeSpine.rotation = Quaternion.Slerp(Quaternion.identity, correction, nativeCrouchWeight) *
                    nativeSpine.rotation;
            }
            if (nativeProneWeight > 0)
            {
                Quaternion correction = Quaternion.FromToRotation(nativeNeck.position - nativeSpine.position,
                    transform.forward + transform.up * 0.25f);
                nativeSpine.rotation = Quaternion.Slerp(Quaternion.identity, correction, nativeProneWeight) *
                    nativeSpine.rotation;
                nativeHead.rotation = Quaternion.Slerp(nativeHead.rotation,
                    sourceRifleman.Rifle.rotation * nativeHeadFacingFrame, nativeProneWeight);
            }
            nativeGroundOffset = 0;
            if ((nativeProneWeight > 0 || nativeSoleContacts != null) &&
                Physics.Raycast(transform.position + transform.up * 0.3f,
                -transform.up, out RaycastHit ground, 1, 1, QueryTriggerInteraction.Ignore))
            {
                float soleOffset = 0;
                if (nativeSoleContacts != null)
                {
                    float lowest = float.PositiveInfinity;
                    foreach (var contact in nativeSoleContacts)
                        lowest = Mathf.Min(lowest, contact.bone.TransformPoint(contact.position).y);
                    soleOffset = ground.point.y + 0.002f - lowest;
                }
                float proneOffset = ground.point.y + 0.055f - Mathf.Min(leftKnee.position.y, rightKnee.position.y);
                nativeGroundOffset = Mathf.Lerp(soleOffset, proneOffset, nativeProneWeight);
            }
            animator.transform.position += transform.up * nativeGroundOffset;
            sourceWeight = Mathf.MoveTowards(sourceWeight, sourceRifleman.AimBlend, Time.deltaTime / 0.18f);
            Quaternion aimRotation = sourceRifleman.Rifle.rotation;
            Quaternion carryRotation = transform.rotation * Quaternion.Euler(12, -55, 0);
            Quaternion rotation = Quaternion.Slerp(carryRotation, aimRotation, sourceWeight);
            Quaternion gripFrame = Quaternion.Slerp(
                Quaternion.LookRotation(new Vector3(0, -0.73f, 0.68f), Vector3.right),
                Quaternion.LookRotation(new Vector3(0, -0.3f, 0.95f), Vector3.right), sourceWeight);
            Quaternion rightRotation = rotation * gripFrame * Quaternion.Inverse(nativeRightFrame);
            Quaternion leftRotation = rotation * Quaternion.LookRotation(new Vector3(1, 0.2f, 0), Vector3.down) *
                Quaternion.Inverse(nativeLeftFrame);
            Vector3 rightContact = new Vector3(0.025f, -0.06f, -0.235f);
            Vector3 leftContact = new Vector3(-0.005f, -0.045f, Mathf.Lerp(0.055f, -0.04f, nativeProneWeight));
            Vector3 carry = rightHand.position + rightRotation * nativeRightPalm - carryRotation * rightContact;
            // Fit the sight line to this character, rather than a differently proportioned hidden soldier.
            Vector3 aim = nativeHead.TransformPoint(nativeEye) -
                aimRotation * new Vector3(0, 0.0425f, Mathf.Lerp(-0.32f, -0.24f, nativeProneWeight));
            replacement.SetPositionAndRotation(Vector3.Lerp(carry, aim, sourceWeight), rotation);
            replacementAction.Refresh(currentWeapon);
            rightRotation = Quaternion.Slerp(rightRotation,
                replacementAction.OperatingRotation * gripFrame * Quaternion.Inverse(nativeRightFrame),
                replacementAction.HandWeight);
            nativeRightTarget = replacement.TransformPoint(rightContact) - rightRotation * nativeRightPalm;
            nativeRightTarget = Vector3.Lerp(nativeRightTarget,
                replacementAction.OperatingPalm - rightRotation * nativeRightPalm, replacementAction.HandWeight);
            nativeLeftTarget = replacement.TransformPoint(leftContact) - leftRotation * nativeLeftPalm;
            Vector3 rightHint = rightUpper.position + transform.right * 0.25f - transform.up * 0.3f;
            Vector3 leftHint = leftUpper.position - transform.right * 0.2f - transform.up * 0.3f;
            RifleArmIK.Solve(rightUpper, rightLower, rightHand, nativeRightTarget, rightHint);
            RifleArmIK.Solve(leftUpper, leftLower, leftHand, nativeLeftTarget, leftHint);
            rightHand.rotation = rightRotation;
            leftHand.rotation = leftRotation;
#if UNITY_EDITOR
            CarryLeftTarget = nativeLeftTarget;
#endif
        }

        private static void LiftProneKnee(Transform upper, Transform lower, Transform foot, float floor, float supportWeight)
        {
            float weight = supportWeight *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.12f, 0.07f, lower.position.y - floor));
            if (weight <= 0) return;
            Quaternion footRotation = foot.rotation;
            RifleArmIK.Solve(upper, lower, foot, foot.position, lower.position + Vector3.up * (0.2f * weight));
            foot.rotation = footRotation;
        }

        private Transform RequiredBone(HumanBodyBones bone)
        {
            Transform result = animator.GetBoneTransform(bone);
            if (result == null) throw new InvalidOperationException("The pilot skeleton is missing " + bone + ".");
            return result;
        }

        private void OnDestroy()
        {
            sourcePose?.Dispose();
            targetPose?.Dispose();
        }
    }
}
