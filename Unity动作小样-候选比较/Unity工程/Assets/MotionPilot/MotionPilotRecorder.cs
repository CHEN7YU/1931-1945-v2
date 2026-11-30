using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using KevinIglesias;
using UnityEngine;

[DefaultExecutionOrder(10000)]
public sealed class MotionPilotRecorder : MonoBehaviour
{
    public MotionPilotPlayback playback;
    public HumanSoldierController authorDemo;
    public Animator animator;
    public Transform rifle;
    public Camera frontCamera;
    public Camera sideCamera;

#if UNITY_EDITOR
    private const int FrameRate = 30;
    private const int Width = 840;
    private const int Height = 720;
    private const int CaptureFrameCount = 1950;
    private string output;
    private RenderTexture target;
    private Texture2D pixels;
    private StringBuilder evidence;
    private int movementLayer;
    private int holdLayer;
    private int combatLayer;
    private int warmup;
    private int frame;
    private bool sawFixedForwardWalk;
    private bool sawFixedForwardRun;
    private bool sawFixedBackwardWalk;
    private bool sawFixedBackwardRun;
    private bool sawHybridForwardWalk;
    private bool sawHybridForwardRun;
    private bool sawHybridBackwardWalk;
    private bool sawHybridBackwardRun;
    private bool sawStop;
    private bool sawFixedLeft;
    private bool sawFixedRight;
    private bool sawHybridLeft;
    private bool sawHybridRight;
    private bool sawFixedMovingTurn;
    private bool sawHybridMovingTurn;
    private bool sawFixedTurnToWalk;
    private bool sawHybridTurnToWalk;
    private bool sawFixedLeftTurnToWalk;
    private bool sawHybridLeftTurnToWalk;
    private bool sawFixedAim;
    private bool sawFixedShoot;
    private bool sawFixedReload;
    private bool sawFixedAimedWalk;
    private bool sawFixedLowered;
    private bool sawHybridAim;
    private bool sawHybridShoot;
    private bool sawHybridReload;
    private bool sawHybridAimedWalk;
    private bool sawHybridLowered;
    private bool sawGrenade;
    private bool sawGrenadeReturn;
    private bool sawSprintClip;
    private bool sawSprintSecondLoop;
    private bool sawBlendWalk;
    private bool sawBlendRun;
    private bool sawBlendAcceleration;
    private bool sawBlendDeceleration;
    private bool sawAlignedWalk;
    private bool sawAlignedRun;
    private bool sawAlignedAcceleration;
    private bool sawAlignedDeceleration;
    private bool hasSprintFootSample;
    private Vector3 previousSprintLeftFoot;
    private Vector3 previousSprintRightFoot;
    private int frozenSprintFrames;
    private float minimumX;
    private float maximumX;
    private float previousYaw;
    private Vector3 previousPosition;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private Vector3 finalStopPosition;
    private bool recordedFinalStopPosition;
    private float finalStopDrift;
    private int inputForward;
    private int inputTurn;
    private bool inputRun;
    private bool inputSprint;
    private Transform[] visibleBones;
    private Renderer[] rifleRenderers;
    private Transform leftFoot;
    private Transform rightFoot;

    private void Start()
    {
        output = Environment.GetEnvironmentVariable("MOTION_PILOT_OUTPUT");
        if (string.IsNullOrEmpty(output))
        {
            enabled = false;
            return;
        }

        try
        {
            if (playback == null || authorDemo == null || animator == null || rifle == null ||
                frontCamera == null || sideCamera == null)
                throw new InvalidOperationException("Motion pilot recorder references are missing.");
            movementLayer = animator.GetLayerIndex("Movement");
            holdLayer = animator.GetLayerIndex("Weapon Hold Arms");
            combatLayer = animator.GetLayerIndex("Motion Pilot Combat");
            if (movementLayer < 0 || holdLayer < 0 || combatLayer < 0)
                throw new InvalidOperationException("The pilot controller is missing its movement, rifle-hold or combat layer.");
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            visibleBones = new[]
            {
                animator.GetBoneTransform(HumanBodyBones.Head),
                animator.GetBoneTransform(HumanBodyBones.LeftHand),
                animator.GetBoneTransform(HumanBodyBones.RightHand),
                leftFoot,
                rightFoot
            };
            if (visibleBones.Any(bone => bone == null))
                throw new InvalidOperationException("The humanoid avatar is missing a required head, hand or foot.");
            foreach (MotionPilotMovement movement in Enum.GetValues(typeof(MotionPilotMovement)))
                if (string.IsNullOrEmpty(MotionPilotHud.MovementLabel(movement)))
                    throw new InvalidOperationException("A movement HUD label is missing: " + movement);
            if (MotionPilotInput.Axis(true, true) != 0 || MotionPilotInput.Axis(false, false) != 0)
                throw new InvalidOperationException("Opposite or released inputs did not cancel.");
            rifleRenderers = rifle.GetComponentsInChildren<Renderer>(true)
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).ToArray();
            if (rifleRenderers.Length == 0)
                throw new InvalidOperationException("The rifle has no enabled renderer.");

            playback.enabled = false;
            Time.captureFramerate = FrameRate;
            frontCamera.enabled = false;
            sideCamera.enabled = false;
            frontCamera.rect = new Rect(0f, 0f, 1f, 1f);
            sideCamera.rect = new Rect(0f, 0f, 1f, 1f);
            frontCamera.aspect = (float)Width / Height;
            sideCamera.aspect = (float)Width / Height;
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            if (!target.Create())
                throw new InvalidOperationException("Could not create the capture render texture.");
            pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            evidence = new StringBuilder(
                "frame,time,candidate,forward,turn,run,requested,movement_state,hold_state,clips,position_x,position_z,yaw,rifle_active," +
                "left_foot_x,left_foot_y,left_foot_z,right_foot_x,right_foot_y,right_foot_z," +
                "in_transition,state_normalized_time,combat_state,combat_clips,combat_in_transition,sprint," +
                "locomotion_profile,current_speed,target_speed\n");
            minimumX = playback.subject.position.x;
            maximumX = minimumX;
            previousYaw = playback.subject.eulerAngles.y;
            previousPosition = playback.subject.position;
            startPosition = playback.subject.position;
            startRotation = playback.subject.rotation;
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void SetInputForFrame(int inputFrame)
    {
        float time = inputFrame / (float)FrameRate;
        if (inputFrame == 50 * FrameRate)
        {
            playback.SetReviewLocomotionProfile(false, false);
            previousPosition = playback.subject.position;
            previousYaw = playback.subject.eulerAngles.y;
        }
        else if (inputFrame == 55 * FrameRate)
        {
            playback.SetReviewLocomotionProfile(true, false);
            previousPosition = playback.subject.position;
            previousYaw = playback.subject.eulerAngles.y;
        }
        else if (inputFrame == 60 * FrameRate)
        {
            playback.SetReviewLocomotionProfile(true, true);
            previousPosition = playback.subject.position;
            previousYaw = playback.subject.eulerAngles.y;
        }
        if (inputFrame == 12 * FrameRate || inputFrame == 24 * FrameRate ||
            inputFrame == 32 * FrameRate || inputFrame == 45 * FrameRate)
        {
            MotionPilotTurnCandidate candidate = inputFrame == 24 * FrameRate || inputFrame == 45 * FrameRate ?
                MotionPilotTurnCandidate.FixedRate : MotionPilotTurnCandidate.Hybrid;
            if (playback.TurnCandidate != candidate)
            {
                playback.SetTurnCandidate(candidate);
                if (Vector3.Distance(playback.subject.position, startPosition) > 0.001f ||
                    Quaternion.Angle(playback.subject.rotation, startRotation) > 0.01f ||
                    playback.CurrentMovement != MotionPilotMovement.Idle)
                    throw new InvalidOperationException("Candidate switch did not reset the review pose.");
                previousPosition = playback.subject.position;
                previousYaw = playback.subject.eulerAngles.y;
            }
        }
        bool aim = false;
        bool fire = false;
        bool reload = false;
        bool grenade = false;
        inputSprint = false;
        if (time < 24f)
        {
            float candidateTime = time % 12f;
            inputForward = candidateTime >= 1.5f && candidateTime < 3.5f ? 1 :
                candidateTime >= 3.5f && candidateTime < 5.5f ? -1 :
                candidateTime >= 6.5f && candidateTime < 7.5f ? 1 :
                candidateTime >= 8.5f && candidateTime < 9.5f ? 1 :
                candidateTime >= 9.5f && candidateTime < 10.5f ? -1 : 0;
            inputTurn = candidateTime >= 0.5f && candidateTime < 1.5f ? 1 :
                candidateTime >= 5.5f && candidateTime < 6.5f ? -1 :
                candidateTime >= 8.5f && candidateTime < 10.5f ? 1 : 0;
            inputRun = candidateTime >= 2.5f && candidateTime < 3.5f ||
                candidateTime >= 4.5f && candidateTime < 5.5f;
            fire = inputFrame == 0;
        }
        else if (time < 40f)
        {
            int actionFrame = inputFrame < 32 * FrameRate ?
                inputFrame - 24 * FrameRate : inputFrame - 32 * FrameRate;
            int cycleFrame = actionFrame % (8 * FrameRate);
            aim = cycleFrame >= 21 && cycleFrame < 222;
            fire = cycleFrame == 51;
            reload = cycleFrame == 114;
            inputForward = cycleFrame >= 201 && cycleFrame < 219 ? 1 : 0;
            inputTurn = 0;
            inputRun = false;
        }
        else if (time < 45f)
        {
            int grenadeFrame = inputFrame - 40 * FrameRate;
            inputForward = grenadeFrame == 0 ? 1 : 0;
            inputTurn = 0;
            inputRun = false;
            grenade = grenadeFrame == 0 || grenadeFrame == 15;
        }
        else if (time < 50f)
        {
            int sprintFrame = inputFrame - 45 * FrameRate;
            inputForward = sprintFrame >= 15 && sprintFrame < 120 ? 1 : 0;
            inputTurn = 0;
            inputRun = sprintFrame >= 15 && sprintFrame < 45;
            inputSprint = sprintFrame >= 45 && sprintFrame < 90;
        }
        else
        {
            int segmentStart = time < 55f ? 50 : time < 60f ? 55 : 60;
            int transitionFrame = inputFrame - segmentStart * FrameRate;
            inputForward = transitionFrame >= 15 && transitionFrame < 120 ? 1 : 0;
            inputTurn = 0;
            inputRun = transitionFrame >= 45 && transitionFrame < 90;
        }
        playback.SetReviewInput(inputForward, inputTurn, inputRun, aim, fire, reload, grenade, inputSprint);
    }

    private static string CombatStateName(AnimatorStateInfo state)
    {
        if (state.shortNameHash == Animator.StringToHash("Aiming")) return "Aiming";
        if (state.shortNameHash == Animator.StringToHash("Shooting")) return "Shooting";
        if (state.shortNameHash == Animator.StringToHash("Reloading")) return "Reloading";
        if (state.shortNameHash == Animator.StringToHash("ThrowGrenade")) return "ThrowGrenade";
        if (state.shortNameHash == Animator.StringToHash("Lowered")) return "Lowered";
        return "Unknown";
    }

    private void LateUpdate()
    {
        try
        {
            if (warmup < FrameRate)
            {
                warmup++;
                if (warmup == FrameRate)
                {
                    SetInputForFrame(0);
                    playback.enabled = true;
                }
                return;
            }

            AnimatorStateInfo movement = animator.GetCurrentAnimatorStateInfo(movementLayer);
            AnimatorStateInfo hold = animator.GetCurrentAnimatorStateInfo(holdLayer);
            AnimatorStateInfo combat = animator.GetCurrentAnimatorStateInfo(combatLayer);
            string clips = string.Join("+", animator.GetCurrentAnimatorClipInfo(movementLayer)
                .Select(info => info.clip.name.Replace(',', '_')).ToArray());
            string combatClips = string.Join("+", animator.GetCurrentAnimatorClipInfo(combatLayer)
                .Select(info => info.clip.name.Replace(',', '_')).ToArray());
            bool combatTransition = animator.IsInTransition(combatLayer);
            bool fixedCombat = playback.TurnCandidate == MotionPilotTurnCandidate.FixedRate;
            if (frame == 40 * FrameRate &&
                playback.CombatFeedback != "停步并放下步枪后再投掷")
                throw new InvalidOperationException("Grenade input while moving was not rejected.");
            if (frame > 40 * FrameRate && frame < 40 * FrameRate + 15 &&
                combat.shortNameHash == Animator.StringToHash("ThrowGrenade"))
                throw new InvalidOperationException("Rejected grenade input was queued.");
            sawGrenade |= frame >= 40 * FrameRate + 15 &&
                combat.shortNameHash == Animator.StringToHash("ThrowGrenade") &&
                combatClips.Contains("HumanM@ThrowGrenade01_L");
            sawGrenadeReturn |= sawGrenade && combat.shortNameHash == Animator.StringToHash("Lowered") &&
                !combatTransition;
            int actionFrame = frame < 32 * FrameRate ? frame - 24 * FrameRate : frame - 32 * FrameRate;
            int cycleFrame = actionFrame < 0 ? -1 : actionFrame % (8 * FrameRate);
            sawFixedAim |= fixedCombat && combat.shortNameHash == Animator.StringToHash("Aiming") &&
                combatClips.Contains("HumanM@Rifle_Aim01");
            sawFixedShoot |= fixedCombat && combat.shortNameHash == Animator.StringToHash("Shooting") &&
                combatClips.Contains("HumanM@Rifle_Aim01_Shoot01");
            sawFixedReload |= fixedCombat && combat.shortNameHash == Animator.StringToHash("Reloading") &&
                combatClips.Contains("HumanM@Rifle_Reload01");
            sawFixedAimedWalk |= fixedCombat && inputForward == 1 &&
                combat.shortNameHash == Animator.StringToHash("Aiming") &&
                combatClips.Contains("HumanM@Rifle_Aim01") &&
                movement.shortNameHash == Animator.StringToHash("Walk");
            sawFixedLowered |= fixedCombat && cycleFrame >= 234 &&
                cycleFrame < 8 * FrameRate && combat.shortNameHash == Animator.StringToHash("Lowered") &&
                !combatTransition;
            sawHybridAim |= !fixedCombat && combat.shortNameHash == Animator.StringToHash("Aiming") &&
                combatClips.Contains("HumanM@Rifle_Aim01");
            sawHybridShoot |= !fixedCombat && combat.shortNameHash == Animator.StringToHash("Shooting") &&
                combatClips.Contains("HumanM@Rifle_Aim01_Shoot01");
            sawHybridReload |= !fixedCombat && combat.shortNameHash == Animator.StringToHash("Reloading") &&
                combatClips.Contains("HumanM@Rifle_Reload01");
            sawHybridAimedWalk |= !fixedCombat && inputForward == 1 &&
                combat.shortNameHash == Animator.StringToHash("Aiming") &&
                combatClips.Contains("HumanM@Rifle_Aim01") &&
                movement.shortNameHash == Animator.StringToHash("Walk");
            sawHybridLowered |= !fixedCombat && cycleFrame >= 234 &&
                combat.shortNameHash == Animator.StringToHash("Lowered") && !combatTransition;
            if (frame == 0 && (playback.CombatFeedback != "按住鼠标右键瞄准后再射击" ||
                combat.shortNameHash != Animator.StringToHash("Lowered")))
                throw new InvalidOperationException("A shot without aiming was not rejected.");
            Vector3 position = playback.subject.position;
            float yaw = playback.subject.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(previousYaw, yaw);
            previousYaw = yaw;
            float signedDistance = Vector3.Dot(position - previousPosition, playback.subject.forward);
            previousPosition = position;
            if (Time.deltaTime <= 0f ||
                Mathf.Abs(signedDistance / Time.deltaTime - playback.CurrentSpeed) > 0.02f)
                throw new InvalidOperationException("Unexpected movement speed at frame " + frame + ".");
            bool fixedRate = playback.TurnCandidate == MotionPilotTurnCandidate.FixedRate;
            sawFixedForwardWalk |= fixedRate && playback.CurrentMovement == MotionPilotMovement.ForwardWalk &&
                movement.shortNameHash == Animator.StringToHash("Walk") &&
                clips.Contains("HumanM@Walk01_Forward") && signedDistance > 0f;
            sawFixedForwardRun |= fixedRate && playback.CurrentMovement == MotionPilotMovement.ForwardRun &&
                movement.shortNameHash == Animator.StringToHash("Run") &&
                clips.Contains("HumanM@Run01_Forward") && signedDistance > 0f;
            sawFixedBackwardWalk |= fixedRate && playback.CurrentMovement == MotionPilotMovement.BackwardWalk &&
                movement.shortNameHash == Animator.StringToHash("WalkBackward") &&
                clips.Contains("HumanM@Walk01_Backward") && signedDistance < 0f;
            sawFixedBackwardRun |= fixedRate && playback.CurrentMovement == MotionPilotMovement.BackwardRun &&
                movement.shortNameHash == Animator.StringToHash("RunBackward") &&
                clips.Contains("HumanM@Run01_Backward") && signedDistance < 0f;
            bool hybrid = playback.TurnCandidate == MotionPilotTurnCandidate.Hybrid;
            sawHybridForwardWalk |= hybrid && playback.CurrentMovement == MotionPilotMovement.ForwardWalk &&
                movement.shortNameHash == Animator.StringToHash("Walk") &&
                clips.Contains("HumanM@Walk01_Forward") && signedDistance > 0f;
            sawHybridForwardRun |= hybrid && playback.CurrentMovement == MotionPilotMovement.ForwardRun &&
                movement.shortNameHash == Animator.StringToHash("Run") &&
                clips.Contains("HumanM@Run01_Forward") && signedDistance > 0f;
            sawHybridBackwardWalk |= hybrid && playback.CurrentMovement == MotionPilotMovement.BackwardWalk &&
                movement.shortNameHash == Animator.StringToHash("WalkBackward") &&
                clips.Contains("HumanM@Walk01_Backward") && signedDistance < 0f;
            sawHybridBackwardRun |= hybrid && playback.CurrentMovement == MotionPilotMovement.BackwardRun &&
                movement.shortNameHash == Animator.StringToHash("RunBackward") &&
                clips.Contains("HumanM@Run01_Backward") && signedDistance < 0f;
            sawSprintClip |= playback.CurrentMovement == MotionPilotMovement.ForwardSprint &&
                movement.shortNameHash == Animator.StringToHash("Sprint") && clips.Contains("Run_sprint") &&
                inputSprint && Mathf.Abs(signedDistance / Time.deltaTime - 6f) < 0.02f;
            if (frame >= 55 * FrameRate && frame < 60 * FrameRate)
            {
                bool blendState = movement.shortNameHash == Animator.StringToHash("LocomotionBlend");
                sawBlendWalk |= blendState && playback.CurrentSpeed >= 1.8f &&
                    playback.CurrentSpeed <= 2.05f && clips.Contains("HumanM@Walk01_Forward");
                sawBlendRun |= blendState && playback.CurrentSpeed >= 3.8f &&
                    clips.Contains("HumanM@Run01_Forward");
                sawBlendAcceleration |= blendState && playback.CurrentSpeed > 0.05f &&
                    playback.CurrentSpeed < MotionPilotInput.SignedSpeed(playback.CurrentMovement) - 0.05f;
                sawBlendDeceleration |= blendState && playback.CurrentMovement == MotionPilotMovement.Idle &&
                    playback.CurrentSpeed > 0.05f;
            }
            else if (frame >= 60 * FrameRate)
            {
                bool alignedState = movement.shortNameHash == Animator.StringToHash("LocomotionBlendAligned");
                sawAlignedWalk |= alignedState && playback.CurrentSpeed >= 1.8f &&
                    playback.CurrentSpeed <= 2.05f && clips.Contains("HumanM@Walk01_Forward");
                sawAlignedRun |= alignedState && playback.CurrentSpeed >= 3.8f &&
                    clips.Contains("HumanM@Run01_Forward");
                sawAlignedAcceleration |= alignedState && playback.CurrentSpeed > 0.05f &&
                    playback.CurrentSpeed < MotionPilotInput.SignedSpeed(playback.CurrentMovement) - 0.05f;
                sawAlignedDeceleration |= alignedState && playback.CurrentMovement == MotionPilotMovement.Idle &&
                    playback.CurrentSpeed > 0.05f;
            }
            if (inputSprint && !animator.IsInTransition(movementLayer) &&
                movement.shortNameHash == Animator.StringToHash("Sprint") && movement.normalizedTime > 1.05f)
            {
                if (!movement.loop)
                    throw new InvalidOperationException("The sprint animation is not looping.");
                Vector3 localLeftFoot = playback.subject.InverseTransformPoint(leftFoot.position);
                Vector3 localRightFoot = playback.subject.InverseTransformPoint(rightFoot.position);
                if (hasSprintFootSample &&
                    (localLeftFoot - previousSprintLeftFoot).sqrMagnitude < 0.00000001f &&
                    (localRightFoot - previousSprintRightFoot).sqrMagnitude < 0.00000001f)
                    frozenSprintFrames++;
                else
                    frozenSprintFrames = 0;
                if (frozenSprintFrames >= 3)
                    throw new InvalidOperationException("Sprint feet froze after the first animation cycle.");
                previousSprintLeftFoot = localLeftFoot;
                previousSprintRightFoot = localRightFoot;
                hasSprintFootSample = true;
                sawSprintSecondLoop |= movement.normalizedTime > 2f;
            }
            sawStop |= frame > 22.5f * FrameRate && playback.CurrentMovement == MotionPilotMovement.Idle &&
                movement.shortNameHash == Animator.StringToHash("None");
            sawFixedRight |= fixedRate && playback.CurrentMovement == MotionPilotMovement.TurnRight &&
                movement.shortNameHash == Animator.StringToHash("FixedTurnRight") &&
                clips.Contains("HumanM@Turn01_Right") && Mathf.Abs(yawDelta - 3f) < 0.05f;
            sawFixedLeft |= fixedRate && playback.CurrentMovement == MotionPilotMovement.TurnLeft &&
                movement.shortNameHash == Animator.StringToHash("FixedTurnLeft") &&
                clips.Contains("HumanM@Turn01_Left") && Mathf.Abs(yawDelta + 3f) < 0.05f;
            sawHybridRight |= hybrid && playback.CurrentMovement == MotionPilotMovement.TurnRight &&
                movement.shortNameHash == Animator.StringToHash("TurnRight") &&
                clips.Contains("ProxyCorrectedTurnRight") && yawDelta > 0.1f;
            sawHybridLeft |= hybrid && playback.CurrentMovement == MotionPilotMovement.TurnLeft &&
                movement.shortNameHash == Animator.StringToHash("TurnLeft") &&
                clips.Contains("ProxyCorrectedTurnLeft") && yawDelta < -0.1f;
            bool movingTurn = inputForward == 1 && inputTurn == 1 && Mathf.Abs(yawDelta - 4f) < 0.05f;
            sawFixedMovingTurn |= fixedRate && movingTurn;
            sawHybridMovingTurn |= hybrid && movingTurn;
            bool turnToWalk = animator.IsInTransition(movementLayer) && inputForward == 1 &&
                animator.GetNextAnimatorStateInfo(movementLayer).shortNameHash == Animator.StringToHash("Walk");
            sawFixedTurnToWalk |= fixedRate && frame >= 42 && frame < 60 && turnToWalk &&
                movement.shortNameHash == Animator.StringToHash("FixedTurnRight");
            sawFixedLeftTurnToWalk |= fixedRate && frame >= 192 && frame < 210 && turnToWalk &&
                movement.shortNameHash == Animator.StringToHash("FixedTurnLeft");
            sawHybridTurnToWalk |= hybrid && frame >= 402 && frame < 420 && turnToWalk &&
                movement.shortNameHash == Animator.StringToHash("TurnRight");
            sawHybridLeftTurnToWalk |= hybrid && frame >= 552 && frame < 570 && turnToWalk &&
                movement.shortNameHash == Animator.StringToHash("TurnLeft");
            minimumX = Mathf.Min(minimumX, position.x);
            maximumX = Mathf.Max(maximumX, position.x);
            if (frame > 22.6f * FrameRate && frame < 24f * FrameRate)
            {
                if (!recordedFinalStopPosition)
                {
                    finalStopPosition = position;
                    recordedFinalStopPosition = true;
                }
                finalStopDrift = Mathf.Max(finalStopDrift, Vector3.Distance(finalStopPosition, position));
            }
            if (!rifle.gameObject.activeInHierarchy)
                throw new InvalidOperationException("The original rifle became inactive during capture.");
            if (hold.shortNameHash != Animator.StringToHash("Rifle"))
                throw new InvalidOperationException("The rifle-hold state was lost at frame " + frame + ".");
            Capture(frontCamera, Path.Combine(output, "front", frame.ToString("D4") + ".png"));
            Capture(sideCamera, Path.Combine(output, "side", frame.ToString("D4") + ".png"));
            VerifyVisibility(frontCamera);
            VerifyVisibility(sideCamera);

            Vector3 leftFootPosition = leftFoot.position;
            Vector3 rightFootPosition = rightFoot.position;
            evidence.AppendFormat(CultureInfo.InvariantCulture,
                "{0},{1:F3},{2},{3},{4},{5},{6},{7},{8},{9},{10:F3},{11:F3},{12:F3},{13}," +
                "{14:F4},{15:F4},{16:F4},{17:F4},{18:F4},{19:F4},{20},{21:F4},{22},{23},{24},{25},{26},{27:F3},{28:F3}\n",
                frame, frame / (float)FrameRate, playback.TurnCandidate, inputForward, inputTurn, inputRun,
                playback.CurrentMovement, movement.shortNameHash, hold.shortNameHash, clips, position.x, position.z,
                yaw, rifle.gameObject.activeInHierarchy,
                leftFootPosition.x, leftFootPosition.y, leftFootPosition.z,
                rightFootPosition.x, rightFootPosition.y, rightFootPosition.z,
                animator.IsInTransition(movementLayer), movement.normalizedTime,
                CombatStateName(combat), combatClips, combatTransition, inputSprint,
                !playback.ContinuousLocomotion ? "discrete" :
                    playback.PhaseAlignedLocomotion ? "phase_aligned" : "speed_blend",
                playback.CurrentSpeed, MotionPilotInput.SignedSpeed(playback.CurrentMovement));
            frame++;

            if (frame == CaptureFrameCount)
            {
                File.WriteAllText(Path.Combine(output, "state-evidence.csv"), evidence.ToString());
                if (!sawFixedForwardWalk || !sawFixedForwardRun || !sawFixedBackwardWalk ||
                    !sawFixedBackwardRun || !sawHybridForwardWalk || !sawHybridForwardRun ||
                    !sawHybridBackwardWalk || !sawHybridBackwardRun || !sawStop ||
                    !sawFixedLeft || !sawFixedRight || !sawHybridLeft || !sawHybridRight ||
                    !sawFixedMovingTurn || !sawHybridMovingTurn || !sawFixedTurnToWalk ||
                    !sawHybridTurnToWalk || !sawFixedLeftTurnToWalk || !sawHybridLeftTurnToWalk ||
                    !sawFixedAim || !sawFixedShoot || !sawFixedReload || !sawFixedAimedWalk || !sawFixedLowered ||
                    !sawHybridAim || !sawHybridShoot || !sawHybridReload || !sawHybridAimedWalk || !sawHybridLowered ||
                    !sawGrenade || !sawGrenadeReturn || !sawSprintClip || !sawSprintSecondLoop ||
                    !sawBlendWalk || !sawBlendRun || !sawBlendAcceleration || !sawBlendDeceleration ||
                    !sawAlignedWalk || !sawAlignedRun || !sawAlignedAcceleration || !sawAlignedDeceleration ||
                    maximumX - minimumX < 1f ||
                    !recordedFinalStopPosition || finalStopDrift > 0.001f)
                    throw new InvalidOperationException("Expected pilot behavior missing: fixed forward walk=" +
                        sawFixedForwardWalk + ", fixed forward run=" + sawFixedForwardRun +
                        ", fixed backward walk=" + sawFixedBackwardWalk + ", fixed backward run=" +
                        sawFixedBackwardRun + ", hybrid forward walk=" + sawHybridForwardWalk +
                        ", hybrid forward run=" + sawHybridForwardRun + ", hybrid backward walk=" +
                        sawHybridBackwardWalk + ", hybrid backward run=" + sawHybridBackwardRun +
                        ", stop=" + sawStop + ", fixed left/right=" + sawFixedLeft + "/" + sawFixedRight +
                        ", hybrid left/right=" + sawHybridLeft + "/" + sawHybridRight +
                        ", moving turn fixed/hybrid=" + sawFixedMovingTurn + "/" + sawHybridMovingTurn +
                        ", turn-to-walk fixed/hybrid=" + sawFixedTurnToWalk + "/" + sawHybridTurnToWalk +
                        ", left turn-to-walk fixed/hybrid=" + sawFixedLeftTurnToWalk + "/" + sawHybridLeftTurnToWalk +
                        ", combat aim/shoot/reload fixed=" + sawFixedAim + "/" + sawFixedShoot + "/" + sawFixedReload +
                        ", combat aim/shoot/reload/aim-walk/lowered hybrid=" + sawHybridAim + "/" + sawHybridShoot +
                        "/" + sawHybridReload + "/" + sawHybridAimedWalk + "/" + sawHybridLowered +
                        ", combat aim-walk/lowered fixed=" + sawFixedAimedWalk + "/" + sawFixedLowered +
                        ", grenade/return=" + sawGrenade + "/" + sawGrenadeReturn +
                        ", sprint clip/speed=" + sawSprintClip + ", second loop=" + sawSprintSecondLoop +
                        ", blended walk/run/acceleration/deceleration=" + sawBlendWalk + "/" + sawBlendRun +
                        "/" + sawBlendAcceleration + "/" + sawBlendDeceleration +
                        ", phase-aligned walk/run/acceleration/deceleration=" + sawAlignedWalk + "/" +
                        sawAlignedRun + "/" + sawAlignedAcceleration + "/" + sawAlignedDeceleration +
                        ", lateral distance=" +
                        (maximumX - minimumX).ToString("F2", CultureInfo.InvariantCulture) + ", stop drift=" +
                        finalStopDrift.ToString("F4", CultureInfo.InvariantCulture));
                Debug.Log("MOTION PILOT: captured " + frame + " frames per view in Play Mode.");
                UnityEditor.EditorApplication.Exit(0);
            }
            else
            {
                SetInputForFrame(frame);
            }
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void VerifyVisibility(Camera camera)
    {
        foreach (Transform bone in visibleBones)
            VerifyPoint(camera, bone.position, bone.name);
        foreach (Renderer renderer in rifleRenderers)
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                throw new InvalidOperationException("A rifle renderer became inactive at frame " + frame + ".");
            Bounds bounds = renderer.bounds;
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            for (int z = 0; z < 2; z++)
                VerifyPoint(camera, new Vector3(
                    x == 0 ? bounds.min.x : bounds.max.x,
                    y == 0 ? bounds.min.y : bounds.max.y,
                    z == 0 ? bounds.min.z : bounds.max.z), renderer.name);
        }
    }

    private void VerifyPoint(Camera camera, Vector3 position, string subjectName)
    {
        Vector3 viewport = camera.WorldToViewportPoint(position);
        if (!(viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f))
            throw new InvalidOperationException(subjectName + " is outside " + camera.name + " at frame " + frame +
                ": viewport=" + viewport.ToString("F3") + ", world=" + position.ToString("F3") + ".");
    }

    private void Capture(Camera camera, string path)
    {
        RenderTexture previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
            pixels.Apply(false, false);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
        }
    }

    private static void Fail(Exception exception)
    {
        Debug.LogException(exception);
        UnityEditor.EditorApplication.Exit(1);
    }

    private void OnDestroy()
    {
        Time.captureFramerate = 0;
        if (frontCamera != null)
        {
            frontCamera.targetTexture = null;
            frontCamera.ResetAspect();
        }
        if (sideCamera != null)
        {
            sideCamera.targetTexture = null;
            sideCamera.ResetAspect();
        }
        if (RenderTexture.active == target) RenderTexture.active = null;
        if (target != null)
        {
            target.Release();
            Destroy(target);
        }
        if (pixels != null) Destroy(pixels);
    }
#endif
}
