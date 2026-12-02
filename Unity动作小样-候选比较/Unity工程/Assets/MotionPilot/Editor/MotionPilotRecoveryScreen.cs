using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public static class MotionPilotRecoveryScreen
{
    private const string ScenePath = "Assets/MotionPilot/MotionPilot.unity";
    private const string ClipPath =
        "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/Move_get_up_from_the_ground.fbx";
    private const string KinemIQCrawlExitPath =
        "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/Crawl_Exit_KinemIQ_Studio_Unity.fbx";
    private const string KinemIQCrawlExitCalibratedPath =
        "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/Crawl_Exit_Calibrated_TMP.fbx";
    private const string KinemIQCrawlExitArmatureOnlyPath =
        "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/Crawl_Exit_ArmatureOnly_TMP.fbx";
    private const string AccadPrefix = "Assets/MotionPilot/ExternalAnimations/ACCAD-CCBY-3/";
    private const string CmuPrefix = "Assets/MotionPilot/ExternalAnimations/CMU-140/";
    private const string CmuKneelPrefix = "Assets/MotionPilot/ExternalAnimations/CMU-023/";
    private const string CmuKneelPath = CmuKneelPrefix + "23_03.fbx";
    private const string CmuAgileLungePath =
        "Assets/MotionPilot/ExternalAnimations/CMU-144/144_11-lunge-excerpt.fbx";
    private const string CmuAlternateLungePath =
        "Assets/MotionPilot/ExternalAnimations/CMU-144/144_17-lunge-excerpt.fbx";
    private const string Mesh2MotionPronePath =
        "Assets/MotionPilot/ExternalAnimations/Mesh2Motion-CC0/pistol-prone.fbx";
    private const string TomazodPrefix = "Assets/MotionPilot/ExternalAnimations/Tomazod-Demo/";
    private const string RocketboxPrefix = "Assets/MotionPilot/ExternalAnimations/Rocketbox-MIT/";
    private const string OriginalSprintPath =
        "Assets/MotionPilot/ExternalAnimations/Quaternius-CC0/UAL1_Standard.fbx";
    private const string QuaterniusKneelClipName = "Armature|Fixing_Kneeling";
    private const string RetargetedSprintPath =
        "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/Run_sprint.fbx";
    private const string StylizedSprintPath =
        "Assets/MotionPilot/ExternalAnimations/Tomazod-Demo/tactical-sprint-inplace.fbx";
    private const string CrouchRisePath =
        "Assets/MotionPilot/ExternalAnimations/Tomazod-Demo/crouch-to-stand-inplace.fbx";
    private const string RocketboxCrouchInBakedPath =
        "Assets/MotionPilot/ExternalAnimations/Rocketbox-MIT/f_crouch_in_baked_y.max.fbx";
    private const string RocketboxCrouchOutBakedPath =
        "Assets/MotionPilot/ExternalAnimations/Rocketbox-MIT/f_crouch_out_baked_y.max.fbx";
    private const string RocketboxCrouchInBakedXzPath =
        "Assets/MotionPilot/ExternalAnimations/Rocketbox-MIT/f_crouch_in_baked_xyz.max.fbx";
    private const string RocketboxCrouchOutBakedXzPath =
        "Assets/MotionPilot/ExternalAnimations/Rocketbox-MIT/f_crouch_out_baked_xyz.max.fbx";
    private const string RocketboxCrouchInBakedAllPath =
        "Assets/MotionPilot/ExternalAnimations/Rocketbox-MIT/f_crouch_in_baked_all.max.fbx";
    private const string RocketboxCrouchOutBakedAllPath =
        "Assets/MotionPilot/ExternalAnimations/Rocketbox-MIT/f_crouch_out_baked_all.max.fbx";
    private const string PilotIdlePath =
        "Assets/Kevin Iglesias/Human Animations/Animations/Male/Idles/HumanM@MilitaryIdle01.fbx";
    private const string PilotReadyTransitionPath =
        "Assets/Kevin Iglesias/Human Animations/Animations/Male/Idles/HumanM@Idle01-MilitaryIdle01.fbx";
    private const string PilotRelaxTransitionPath =
        "Assets/Kevin Iglesias/Human Animations/Animations/Male/Idles/HumanM@MilitaryIdle01-Idle01.fbx";
    private const string PilotControllerPath = "Assets/MotionPilot/PilotLocomotion.controller";
    private const string ClipName = "Move_get_up_from_the_ground";
    private const int FrameRate = 30;
    private const int Width = 840;
    private const int Height = 720;
    private const float ReturnBlendLead = 0.4f;
    private const float ReturnBlendDuration = 0.8f;
    private const float ReturnIdleHold = 0.5f;
    private const float NextBlendLead = 0.4f;
    private const float NextBlendDuration = 0.8f;
    private static readonly System.Random KneelVariantRandom = new System.Random();

    public static void Capture()
    {
        try
        {
            CaptureCandidate();
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void CaptureRuntimeProxy()
    {
        try
        {
            string path = Environment.GetEnvironmentVariable("MOTION_RECOVERY_CLIP_PATH");
            string output = Environment.GetEnvironmentVariable("MOTION_RECOVERY_SCREEN_OUTPUT");
            string proxyMode = Environment.GetEnvironmentVariable("MOTION_RECOVERY_PROXY_MODE");
            string rootMode = Environment.GetEnvironmentVariable("MOTION_RECOVERY_ROOT_MODE");
            string returnMode = Environment.GetEnvironmentVariable("MOTION_RECOVERY_RETURN_IDLE");
            string captureAll = Environment.GetEnvironmentVariable("MOTION_RECOVERY_CAPTURE_ALL");
            string rateValue = Environment.GetEnvironmentVariable("MOTION_RECOVERY_FRAME_RATE");
            string trimFirstFrame = Environment.GetEnvironmentVariable("MOTION_RECOVERY_TRIM_FIRST_FRAME");
            string reverseClip = Environment.GetEnvironmentVariable("MOTION_RECOVERY_REVERSE_CLIP");
            string sourceEndValue = Environment.GetEnvironmentVariable("MOTION_RECOVERY_SOURCE_END");
            string sourceFootIk = Environment.GetEnvironmentVariable("MOTION_RECOVERY_SOURCE_FOOT_IK");
            string leftFootGround = Environment.GetEnvironmentVariable("MOTION_RECOVERY_LEFT_FOOT_GROUND");
            string leftFootAnchor = Environment.GetEnvironmentVariable("MOTION_RECOVERY_LEFT_FOOT_ANCHOR");
            string rightFootAnchor = Environment.GetEnvironmentVariable("MOTION_RECOVERY_RIGHT_FOOT_ANCHOR");
            string footRotationAnchor = Environment.GetEnvironmentVariable("MOTION_RECOVERY_FOOT_ROTATION_ANCHOR");
            string bothFootGround = Environment.GetEnvironmentVariable("MOTION_RECOVERY_BOTH_FOOT_GROUND");
            string legEvidence = Environment.GetEnvironmentVariable("MOTION_RECOVERY_LEG_EVIDENCE");
            string crouchRoundTrip = Environment.GetEnvironmentVariable("MOTION_RECOVERY_CROUCH_ROUND_TRIP");
            string crouchMovingBlend = Environment.GetEnvironmentVariable("MOTION_RECOVERY_CROUCH_MOVING_BLEND");
            string forwardPair = Environment.GetEnvironmentVariable("MOTION_RECOVERY_FORWARD_PAIR");
            bool movingCrouchBlend = crouchMovingBlend == "1" || crouchMovingBlend == "early-return";
            bool heldPairEntry = forwardPair == "shallow-entry-hold";
            bool pairEntry = forwardPair == "shallow-entry" || heldPairEntry;
            bool alignedCrouch = forwardPair == "shallow-aligned" || pairEntry;
            bool bakedRotationCrouch = forwardPair == "shallow-all" || alignedCrouch;
            bool bakedXzCrouch = forwardPair == "shallow-xyz" || bakedRotationCrouch;
            bool pairedCrouch = forwardPair == "1" || forwardPair == "shallow" || bakedXzCrouch;
            bool shallowCrouch = forwardPair == "shallow" || bakedXzCrouch;
            string nextPath = Environment.GetEnvironmentVariable("MOTION_RECOVERY_NEXT_CLIP");
            string nextSkipValue = Environment.GetEnvironmentVariable("MOTION_RECOVERY_NEXT_SKIP");
            string nextRootOffsetValue = Environment.GetEnvironmentVariable("MOTION_RECOVERY_NEXT_ROOT_Y");
            string stableIdle = Environment.GetEnvironmentVariable("MOTION_RECOVERY_STABLE_IDLE");
            string stepHeightValue = Environment.GetEnvironmentVariable("MOTION_RECOVERY_STEP_HEIGHT");
            string stepAnchor = Environment.GetEnvironmentVariable("MOTION_RECOVERY_STEP_ANCHOR");
            string groundMode = Environment.GetEnvironmentVariable("MOTION_RECOVERY_GROUND_MODE");
            string groundPath = Environment.GetEnvironmentVariable("MOTION_RECOVERY_GROUND_OFFSETS");
            string weaponMode = Environment.GetEnvironmentVariable("MOTION_RECOVERY_WEAPON_MODE");
            string holdOverlay = Environment.GetEnvironmentVariable("MOTION_RECOVERY_HOLD_OVERLAY");
            string aimShotScreen = Environment.GetEnvironmentVariable("MOTION_RECOVERY_KNEEL_AIM_SHOT");
            string aimPoseSource = Environment.GetEnvironmentVariable("MOTION_RECOVERY_KNEEL_AIM_POSE");
            string kneelExit = Environment.GetEnvironmentVariable("MOTION_RECOVERY_KNEEL_EXIT");
            string agileFootIk = Environment.GetEnvironmentVariable("MOTION_RECOVERY_AGILE_FOOT_IK");
            string agileKneeSupport = Environment.GetEnvironmentVariable("MOTION_RECOVERY_AGILE_KNEE_SUPPORT");
            string kneelVariant = Environment.GetEnvironmentVariable("MOTION_RECOVERY_KNEEL_VARIANT");
            string kneelSeed = Environment.GetEnvironmentVariable("MOTION_RECOVERY_KNEEL_SEED");
            int selectedKneelVariant = -1;
            if (!string.IsNullOrEmpty(kneelVariant))
            {
                if (kneelVariant != "random" || !string.IsNullOrEmpty(path) ||
                    !string.IsNullOrEmpty(sourceEndValue) || !string.IsNullOrEmpty(agileFootIk) ||
                    !string.IsNullOrEmpty(agileKneeSupport) || aimShotScreen != "hold-rise" ||
                    (kneelExit != "walk" && kneelExit != "run"))
                    throw new InvalidOperationException("Random knee screening requires an unselected clip and a complete walk or run exit.");
                System.Random random = KneelVariantRandom;
                if (!string.IsNullOrEmpty(kneelSeed))
                {
                    if (!int.TryParse(kneelSeed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
                        throw new InvalidOperationException("The knee screening seed must be an integer.");
                    random = new System.Random(seed);
                }
                selectedKneelVariant = random.Next(2);
                path = selectedKneelVariant == 0 ? CmuKneelPath : CmuAgileLungePath;
                if (selectedKneelVariant == 0) sourceEndValue = "5.1";
                else
                {
                    agileFootIk = "1";
                    agileKneeSupport = "1";
                }
                Debug.LogFormat("RECOVERY KNEEL VARIANT: {0}, source {1}.",
                    selectedKneelVariant == 0 ? "original" : "agile-experimental", path);
            }
            else if (!string.IsNullOrEmpty(kneelSeed))
                throw new InvalidOperationException("The knee screening seed requires random variant selection.");
            bool agileKneel = path == CmuAgileLungePath && !string.IsNullOrEmpty(aimShotScreen);
            string collisionMode = Environment.GetEnvironmentVariable("MOTION_RECOVERY_COLLISION_MODE");
            string collisionDraw = Environment.GetEnvironmentVariable("MOTION_RECOVERY_COLLISION_DRAW");
            string sprintClip = Environment.GetEnvironmentVariable("MOTION_SCREEN_SPRINT_CLIP");
            bool sprintScreen = !string.IsNullOrEmpty(sprintClip);
            if (string.IsNullOrEmpty(rootMode)) rootMode = "source";
            int rate = FrameRate;
            if (!string.IsNullOrEmpty(rateValue) &&
                (!int.TryParse(rateValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out rate) ||
                 (rate != 30 && rate != 60 && rate != 120 && rate != 240 && rate != 480)))
                throw new InvalidOperationException("The runtime screening frame rate must be 30, 60, 120, 240 or 480 Hz.");
            bool isPilotIdle = path == PilotIdlePath;
            bool isPilotTransition = path == PilotReadyTransitionPath || path == PilotRelaxTransitionPath;
            bool returnToIdle = returnMode == "1" || returnMode == "controller";
            if ((!IsExternalCandidatePath(path) && !isPilotIdle && !isPilotTransition &&
                 !(sprintScreen && (path == OriginalSprintPath || path == RetargetedSprintPath))) ||
                string.IsNullOrEmpty(output) ||
                (proxyMode != "on" && proxyMode != "off") || (rootMode != "source" && rootMode != "pilot") ||
                (!string.IsNullOrEmpty(returnMode) && !returnToIdle) ||
                (!string.IsNullOrEmpty(captureAll) && captureAll != "1") ||
                (!string.IsNullOrEmpty(trimFirstFrame) && trimFirstFrame != "1") ||
                (!string.IsNullOrEmpty(reverseClip) && reverseClip != "1") ||
                (!string.IsNullOrEmpty(stableIdle) && (stableIdle != "1" || returnMode != "controller")) ||
                (!string.IsNullOrEmpty(stepHeightValue) && stableIdle != "1") ||
                (!string.IsNullOrEmpty(stepAnchor) &&
                 (stepAnchor != "1" || string.IsNullOrEmpty(stepHeightValue))) ||
                (!string.IsNullOrEmpty(groundMode) && groundMode != "causal") ||
                (groundMode == "causal" && !string.IsNullOrEmpty(groundPath)) ||
                (!string.IsNullOrEmpty(weaponMode) && weaponMode != "measure" && weaponMode != "ground") ||
                (weaponMode == "ground" && groundMode != "causal") ||
                (!string.IsNullOrEmpty(holdOverlay) &&
                 (holdOverlay != "1" && holdOverlay != "right" ||
                  (weaponMode != "measure" && weaponMode != "ground") ||
                  groundMode != "causal" || returnMode != "controller")) ||
                (!string.IsNullOrEmpty(aimShotScreen) &&
                 (aimShotScreen != "1" && aimShotScreen != "aim-only" && aimShotScreen != "hold-rise" ||
                  (path != CmuKneelPath && path != CmuAgileLungePath) || proxyMode != "off" ||
                  rootMode != "source" || returnMode != "controller" || groundMode != "causal" ||
                  weaponMode != "measure" ||
                  (path == CmuKneelPath && string.IsNullOrEmpty(sourceEndValue)) ||
                  (path == CmuAgileLungePath && !string.IsNullOrEmpty(sourceEndValue)) ||
                  legEvidence != "1" ||
                  !string.IsNullOrEmpty(nextPath) ||
                  !string.IsNullOrEmpty(trimFirstFrame) || !string.IsNullOrEmpty(collisionMode) ||
                  reverseClip == "1" || sprintScreen)) ||
                (!string.IsNullOrEmpty(aimPoseSource) &&
                 (aimPoseSource != "shoot-ready" ||
                  (aimShotScreen != "hold-rise" && aimShotScreen != "aim-only"))) ||
                (!string.IsNullOrEmpty(kneelExit) &&
                 (kneelExit != "walk" && kneelExit != "run" ||
                  (aimShotScreen != "hold-rise" && aimPoseSource != "shoot-ready") ||
                  stableIdle == "1")) ||
                (!string.IsNullOrEmpty(agileFootIk) &&
                 (agileFootIk != "1" || !agileKneel || groundMode != "causal")) ||
                (!string.IsNullOrEmpty(agileKneeSupport) &&
                 (agileKneeSupport != "1" || agileFootIk != "1")) ||
                (!string.IsNullOrEmpty(collisionMode) &&
                 (collisionMode != "free" && collisionMode != "wall" ||
                  groundMode != "causal" || rootMode != "source" || sprintScreen)) ||
                (!string.IsNullOrEmpty(collisionDraw) &&
                 (collisionDraw != "1" || string.IsNullOrEmpty(collisionMode))) ||
                (!string.IsNullOrEmpty(sourceEndValue) &&
                 (path != CrouchRisePath && path != CmuKneelPath || returnMode != "controller" || sprintScreen ||
                  reverseClip == "1" || !string.IsNullOrEmpty(nextPath))) ||
                (!string.IsNullOrEmpty(sourceFootIk) &&
                 (sourceFootIk != "1" ||
                  (path != CrouchRisePath && path != Mesh2MotionPronePath) || returnMode != "controller" ||
                  sprintScreen || reverseClip == "1" || !string.IsNullOrEmpty(nextPath))) ||
                (!string.IsNullOrEmpty(leftFootGround) &&
                 (leftFootGround != "1" || path != CrouchRisePath || returnMode != "controller" ||
                  (string.IsNullOrEmpty(sourceEndValue) && crouchRoundTrip != "1") || groundMode != "causal" ||
                  sourceFootIk == "1" || !string.IsNullOrEmpty(stepHeightValue) ||
                  !string.IsNullOrEmpty(collisionMode) || sprintScreen ||
                  reverseClip == "1" || !string.IsNullOrEmpty(nextPath))) ||
                (!string.IsNullOrEmpty(leftFootAnchor) &&
                 (leftFootAnchor != "1" || leftFootGround != "1")) ||
                (!string.IsNullOrEmpty(rightFootAnchor) &&
                 (rightFootAnchor != "1" || leftFootAnchor != "1" || crouchRoundTrip != "1")) ||
                (!string.IsNullOrEmpty(footRotationAnchor) &&
                 (footRotationAnchor != "1" || rightFootAnchor != "1")) ||
                (!string.IsNullOrEmpty(bothFootGround) &&
                 (bothFootGround != "1" || footRotationAnchor != "1")) ||
                (!string.IsNullOrEmpty(legEvidence) &&
                 (legEvidence != "1" ||
                  (crouchRoundTrip != "1" && !pairedCrouch && !IsKinemIQCrawlExit(path) &&
                   path != CmuKneelPath && path != CmuAgileLungePath))) ||
                (!string.IsNullOrEmpty(crouchRoundTrip) &&
                 (crouchRoundTrip != "1" || path != CrouchRisePath ||
                  returnMode != "controller" || stableIdle != "1" || rootMode != "source" ||
                  proxyMode != "off" || groundMode != "causal" || weaponMode != "ground" ||
                  !string.IsNullOrEmpty(sourceEndValue) || !string.IsNullOrEmpty(sourceFootIk) ||
                  !string.IsNullOrEmpty(collisionMode) ||
                  !string.IsNullOrEmpty(stepHeightValue) ||
                  !string.IsNullOrEmpty(trimFirstFrame) || !string.IsNullOrEmpty(nextPath) ||
                  reverseClip == "1" || sprintScreen)) ||
                (!string.IsNullOrEmpty(crouchMovingBlend) &&
                 (!movingCrouchBlend || crouchRoundTrip != "1")) ||
                (!string.IsNullOrEmpty(forwardPair) &&
                 (!pairedCrouch || path != (bakedRotationCrouch ? RocketboxCrouchInBakedAllPath :
                      bakedXzCrouch ? RocketboxCrouchInBakedXzPath :
                      RocketboxCrouchInBakedPath) ||
                  nextPath != (bakedRotationCrouch ? RocketboxCrouchOutBakedAllPath :
                      bakedXzCrouch ? RocketboxCrouchOutBakedXzPath :
                      RocketboxCrouchOutBakedPath) || returnMode != "controller" ||
                  stableIdle != "1" || rootMode != "source" || proxyMode != "off" ||
                  groundMode != "causal" || weaponMode != "ground" ||
                  !string.IsNullOrEmpty(nextSkipValue) || !string.IsNullOrEmpty(nextRootOffsetValue) ||
                  !string.IsNullOrEmpty(sourceEndValue) || !string.IsNullOrEmpty(sourceFootIk) ||
                  !string.IsNullOrEmpty(collisionMode) || !string.IsNullOrEmpty(stepHeightValue) ||
                  !string.IsNullOrEmpty(trimFirstFrame) || !string.IsNullOrEmpty(crouchRoundTrip) ||
                  reverseClip == "1" || sprintScreen)) ||
                (sprintScreen &&
                 ((path != OriginalSprintPath || sprintClip != "Armature|Sprint_Loop") &&
                  (path != RetargetedSprintPath || sprintClip != "Run_sprint") &&
                  (path != StylizedSprintPath || sprintClip != "Scene") ||
                  proxyMode != "off" || returnToIdle ||
                  !string.IsNullOrEmpty(nextPath) || !string.IsNullOrEmpty(trimFirstFrame) ||
                  !string.IsNullOrEmpty(reverseClip) || !string.IsNullOrEmpty(groundMode) ||
                  !string.IsNullOrEmpty(groundPath))) ||
                (!string.IsNullOrEmpty(nextPath) &&
                 (!IsExternalCandidatePath(nextPath) || reverseClip == "1" ||
                  proxyMode != "off" || rootMode != "source")) ||
                (string.IsNullOrEmpty(nextPath) &&
                 (!string.IsNullOrEmpty(nextSkipValue) || !string.IsNullOrEmpty(nextRootOffsetValue))) ||
                (returnToIdle && (isPilotIdle || proxyMode != "off" || rootMode != "source")))
                throw new InvalidOperationException("The recovery runtime screen configuration is invalid.");
            output = Path.GetFullPath(output);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("The recovery screen output directory must be empty: " + output);
            if (sprintScreen) ConfigureSprintScreenClip(path, sprintClip);
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .SingleOrDefault(item => sprintScreen ? item.name == sprintClip :
                    !item.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (clip == null || !clip.humanMotion ||
                (sprintScreen ? !clip.isLooping : !isPilotIdle && clip.isLooping) ||
                clip.length <= MotionPilotRecoveryRuntimeProbe.EndMargin)
                throw new InvalidOperationException("The selected clip is not a valid Humanoid recovery or pilot idle.");
            if (trimFirstFrame == "1" && Mathf.Abs(clip.frameRate - 120f) > 0.01f)
                throw new InvalidOperationException("The first-frame trim experiment requires a 120 Hz source clip.");
            float sourceStart = crouchRoundTrip == "1" ?
                MotionPilotRecoveryRuntimeProbe.CrouchStandingTime :
                trimFirstFrame == "1" ? 1f / 120f : 0f;
            float sourceEnd = shallowCrouch ? MotionPilotRecoveryRuntimeProbe.ShallowPairInEnd : clip.length;
            if (!string.IsNullOrEmpty(sourceEndValue) &&
                (!float.TryParse(sourceEndValue, NumberStyles.Float, CultureInfo.InvariantCulture, out sourceEnd) ||
                 float.IsNaN(sourceEnd) || float.IsInfinity(sourceEnd) ||
                 sourceEnd <= sourceStart + MotionPilotRecoveryRuntimeProbe.EndMargin ||
                 sourceEnd > clip.length))
                throw new InvalidOperationException("The recovery source end must be inside the selected clip.");
            AnimationClip returnClip = null;
            AnimationClip nextClip = null;
            RuntimeAnimatorController returnController = null;
            float nextSkip = 0f;
            float nextRootOffset = 0f;
            float stepHeight = 0f;
            if (!string.IsNullOrEmpty(stepHeightValue) &&
                (!float.TryParse(stepHeightValue, NumberStyles.Float, CultureInfo.InvariantCulture, out stepHeight) ||
                 float.IsNaN(stepHeight) || float.IsInfinity(stepHeight) || stepHeight <= 0f || stepHeight > 0.15f))
                throw new InvalidOperationException("The experimental step height must be between zero and 0.15 meters.");
            float duration = sprintScreen ? clip.length * 2f :
                agileKneel ? MotionPilotRecoveryRuntimeProbe.AgileKneelDuration(sourceEnd) :
                sourceEnd - sourceStart;
            string plan = path + (trimFirstFrame == "1" ? "|trim:1-of-120" : "") +
                (!string.IsNullOrEmpty(sourceEndValue) ?
                    "|sourceEnd:" + sourceEnd.ToString("R", CultureInfo.InvariantCulture) : "") +
                (reverseClip == "1" ? "|reverse" : "") +
                (sprintScreen ? "|sprint:" + sprintClip + "|cycles:2" : "");
            if (!string.IsNullOrEmpty(nextPath))
            {
                if (!pairedCrouch &&
                    (!float.TryParse(nextSkipValue, NumberStyles.Float, CultureInfo.InvariantCulture, out nextSkip) ||
                     float.IsNaN(nextSkip) || float.IsInfinity(nextSkip) || nextSkip < 0f))
                    throw new InvalidOperationException("The next clip requires a non-negative reverse-playback skip.");
                if (!string.IsNullOrEmpty(nextRootOffsetValue) &&
                    (!float.TryParse(nextRootOffsetValue, NumberStyles.Float, CultureInfo.InvariantCulture, out nextRootOffset) ||
                     float.IsNaN(nextRootOffset) || float.IsInfinity(nextRootOffset) ||
                     Mathf.Abs(nextRootOffset) > 2f))
                    throw new InvalidOperationException("The next clip root offset must be finite and within two meters.");
                nextClip = AssetDatabase.LoadAllAssetsAtPath(nextPath).OfType<AnimationClip>()
                    .SingleOrDefault(item => !item.name.StartsWith("__preview__", StringComparison.Ordinal));
                if (nextClip == null || !nextClip.humanMotion || nextClip.isLooping ||
                    nextSkip >= nextClip.length || duration <= NextBlendLead ||
                    nextClip.length - nextSkip <= NextBlendDuration)
                    throw new InvalidOperationException("The next clip is not a suitable Humanoid sequence candidate.");
                if (pairedCrouch)
                {
                    foreach (string pairPath in new[] { path, nextPath })
                    {
                        ModelImporter importer = AssetImporter.GetAtPath(pairPath) as ModelImporter;
                        if (importer == null || importer.clipAnimations.Length != 1 ||
                            !importer.clipAnimations[0].lockRootHeightY ||
                            (bakedXzCrouch && !importer.clipAnimations[0].lockRootPositionXZ) ||
                            (bakedRotationCrouch && !importer.clipAnimations[0].lockRootRotation))
                            throw new InvalidOperationException("The forward pair requires its root motion baked into each pose.");
                    }
                    if (shallowCrouch && (sourceEnd >= clip.length ||
                        MotionPilotRecoveryRuntimeProbe.ShallowPairOutStart >= nextClip.length))
                        throw new InvalidOperationException("The shallow crouch cuts lie outside the source clips.");
                    duration = MotionPilotRecoveryRuntimeProbe.ForwardPairSourceDuration(
                        duration, nextClip.length, shallowCrouch);
                    if (pairEntry)
                        duration += MotionPilotRecoveryRuntimeProbe.ForwardPairEntryDelay(heldPairEntry);
                    plan += "|next:" + nextPath + (shallowCrouch ?
                        "|forward-pair-shallow-v1|in:29/30|out:53/60|ease:0.25" :
                        "|forward-pair-v1") + "|hold:0.6|seam:0.3" +
                        (bakedXzCrouch ? "|root-xz-baked" : "") +
                        (bakedRotationCrouch ? "|root-rotation-baked" : "") +
                        (alignedCrouch ? "|pair-foot-centroid-alignment" : "") +
                        (pairEntry ? heldPairEntry ? "|entry:held" : "|entry:moving" : "");
                }
                else
                {
                    duration = duration - NextBlendLead + nextClip.length - nextSkip;
                    plan += "|next:" + nextPath + "|reverse|skip:" +
                        nextSkip.ToString("R", CultureInfo.InvariantCulture) + "|rootY:" +
                        nextRootOffset.ToString("R", CultureInfo.InvariantCulture) + "|lead:0.4|blend:0.8";
                }
            }
            else if (crouchRoundTrip == "1")
            {
                if (clip.length <= MotionPilotRecoveryRuntimeProbe.CrouchStandingTime +
                    MotionPilotRecoveryRuntimeProbe.EndMargin)
                    throw new InvalidOperationException("The crouch round trip requires the complete source clip.");
                nextClip = clip;
                duration = MotionPilotRecoveryRuntimeProbe.CrouchRoundTripSourceDuration(
                    clip.length, movingCrouchBlend);
                plan += movingCrouchBlend ?
                    "|crouch-round-trip-moving-blend-v1" : "|crouch-round-trip-v1";
            }
            float returnBlendLead = crouchMovingBlend == "early-return" ? 1.2f :
                movingCrouchBlend ? 0.7f : ReturnBlendLead;
            if (returnToIdle)
            {
                if (duration <= returnBlendLead)
                    throw new InvalidOperationException("The recovery clip is too short for the return experiment.");
                if (returnMode == "1")
                {
                    returnClip = AssetDatabase.LoadAllAssetsAtPath(PilotIdlePath).OfType<AnimationClip>()
                        .SingleOrDefault(item => item.name == "HumanM@MilitaryIdle01");
                    if (returnClip == null || !returnClip.humanMotion)
                        throw new InvalidOperationException("The pilot's reference idle clip is missing.");
                    plan += "|idle:" + PilotIdlePath;
                }
                else
                {
                    returnController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PilotControllerPath);
                    if (returnController == null)
                        throw new InvalidOperationException("The pilot's layered controller is missing.");
                    plan += "|controller:" + PilotControllerPath;
                }
                float idleHold = !string.IsNullOrEmpty(kneelExit) ? 2.5f :
                    stableIdle == "1" ? 3f : ReturnIdleHold;
                duration = duration - returnBlendLead + ReturnBlendDuration + idleHold;
                plan += "|lead:" + returnBlendLead.ToString("R", CultureInfo.InvariantCulture) + "|blend:0.8|hold:" +
                    idleHold.ToString("R", CultureInfo.InvariantCulture) +
                    (stableIdle == "1" ? "|stable-idle" : "") +
                    (stepHeight > 0f ? "|stepY:" + stepHeight.ToString("R", CultureInfo.InvariantCulture) : "") +
                    (stepAnchor == "1" ? "|anchor:left-v2" : "");
            }
            if (groundMode == "causal") plan += "|ground:causal-v1";
            if (weaponMode == "ground") plan += "|weapon:ground";
            if (sourceFootIk == "1") plan += "|source-foot-ik";
            if (agileFootIk == "1") plan += "|agile-foot-ik:diagnostic-v1";
            if (agileKneeSupport == "1") plan += "|agile-knee-support:diagnostic-v1";
            if (leftFootGround == "1") plan += "|left-foot-ground-v1";
            if (leftFootAnchor == "1") plan += "|left-foot-anchor-v1";
            if (rightFootAnchor == "1") plan += "|right-foot-anchor-v1";
            if (footRotationAnchor == "1") plan += "|foot-rotation-anchor-v1";
            if (bothFootGround == "1")
            {
                plan += "|both-foot-ground-v1";
                Debug.LogWarning("The two-foot ground solve is a rejected diagnostic experiment, not a gameplay motion.");
            }
            AnimationClip holdClip = null;
            AvatarMask holdMask = null;
            AnimationClip aimClip = null;
            AnimationClip shootClip = null;
            AvatarMask aimMask = null;
            if (!string.IsNullOrEmpty(holdOverlay))
            {
                AnimatorController controller = returnController as AnimatorController;
                AnimatorControllerLayer layer = controller == null ? null : controller.layers
                    .SingleOrDefault(item => item.name == "Weapon Hold Arms");
                AnimatorState state = layer == null || layer.stateMachine == null ? null :
                    layer.stateMachine.states.Select(item => item.state)
                        .SingleOrDefault(item => item.name == "Rifle");
                holdClip = state == null ? null : state.motion as AnimationClip;
                holdMask = holdOverlay == "right" ?
                    AssetDatabase.LoadAssetAtPath<AvatarMask>(
                        "Assets/Kevin Iglesias/Human Animations/Models/Avatar Masks/Arms/Human Arm Right Mask.mask") :
                    layer == null ? null : layer.avatarMask;
                if (holdClip == null || !holdClip.humanMotion || holdMask == null)
                    throw new InvalidOperationException("The pilot rifle-hold pose or arms mask is missing.");
                plan += holdOverlay == "right" ? "|hold:pilot-rifle-right-arm" : "|hold:pilot-rifle-arms";
            }
            if (!string.IsNullOrEmpty(aimShotScreen))
            {
                const string riflePath =
                    "Assets/Kevin Iglesias/Human Animations/Animations/Male/Combat/Rifle/";
                aimClip = AssetDatabase.LoadAllAssetsAtPath(riflePath + "HumanM@Rifle_Aim01.fbx")
                    .OfType<AnimationClip>().SingleOrDefault(item => item.name == "HumanM@Rifle_Aim01");
                shootClip = AssetDatabase.LoadAllAssetsAtPath(riflePath + "HumanM@Rifle_Aim01_Shoot01.fbx")
                    .OfType<AnimationClip>().SingleOrDefault(item => item.name == "HumanM@Rifle_Aim01_Shoot01");
                AnimatorController controller = returnController as AnimatorController;
                AnimatorControllerLayer layer = controller == null ? null : controller.layers
                    .SingleOrDefault(item => item.name == "Motion Pilot Combat");
                aimMask = layer == null ? null : layer.avatarMask;
                if (aimClip == null || !aimClip.humanMotion || shootClip == null || !shootClip.humanMotion ||
                    aimMask == null)
                    throw new InvalidOperationException("The pilot rifle aim, shot or combat mask is missing.");
                plan += aimShotScreen == "hold-rise" ? "|kneel-aim-shot:hold-rise-v1" :
                    aimShotScreen == "1" ? "|kneel-aim-shot:diagnostic-v1" :
                    "|kneel-aim-only:diagnostic-v1";
                if (agileKneel) plan += "|kneel-timing:agile-v1";
            }
            if (aimPoseSource == "shoot-ready") plan += "|kneel-aim-pose:shoot-ready-v1";
            if (!string.IsNullOrEmpty(kneelExit)) plan += "|kneel-exit:" + kneelExit;
            if (selectedKneelVariant >= 0)
                plan += "|kneel-variant:random-" + selectedKneelVariant;
            if (!string.IsNullOrEmpty(collisionMode)) plan += "|root-collision:" + collisionMode;
            GroundCalibration calibration = ReadGroundCalibration(
                groundPath, plan, duration);
            int count = MotionPilotRecoveryRuntimeProbe.SampleCount(duration, rate);
            float[] offsets = ResampleGroundOffsets(calibration, duration, rate, count);

            EditorSceneManager.OpenScene(ScenePath);
            MotionPilotPlayback playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
            if (playback == null || playback.authorDemo == null || playback.authorDemo.animator == null ||
                playback.subject == null || playback.frontCamera == null || playback.sideCamera == null)
                throw new InvalidOperationException("The existing isolated pilot scene is incomplete.");
            playback.enabled = false;
            playback.authorDemo.enabled = false;
            MotionPilotRecorder recorder = playback.GetComponent<MotionPilotRecorder>();
            if (recorder != null) recorder.enabled = false;
            MotionPilotTurnRootMotion turn = playback.authorDemo.animator.GetComponent<MotionPilotTurnRootMotion>();
            if (rootMode == "pilot")
            {
                if (turn == null)
                    throw new InvalidOperationException("The pilot turn-motion handler is missing.");
                turn.enabled = true;
            }
            else if (turn != null)
                UnityEngine.Object.DestroyImmediate(turn);
            KevinIglesias.SpineProxy[] proxies =
                playback.subject.GetComponentsInChildren<KevinIglesias.SpineProxy>(true);
            if (proxies.Length != 1)
                throw new InvalidOperationException("The pilot must have exactly one spine proxy for this comparison.");
            proxies[0].enabled = proxyMode == "on";

            var runner = new GameObject("Runtime recovery proxy comparison")
                .AddComponent<MotionPilotRecoveryRuntimeProbe>();
            runner.clip = clip;
            runner.nextClip = nextClip;
            runner.nextSkip = nextSkip;
            runner.nextRootOffset = nextRootOffset;
            runner.nextBlendLead = NextBlendLead;
            runner.nextBlendDuration = NextBlendDuration;
            runner.returnClip = returnClip;
            runner.returnController = returnController;
            runner.stableIdle = stableIdle == "1";
            runner.stepHeight = stepHeight;
            runner.stepAnchor = stepAnchor == "1";
            runner.causalGround = groundMode == "causal";
            runner.measureWeapon = !string.IsNullOrEmpty(weaponMode);
            runner.includeWeaponInGround = weaponMode == "ground";
            runner.holdClip = holdClip;
            runner.holdMask = holdMask;
            runner.aimClip = aimClip;
            runner.shootClip = shootClip;
            runner.aimMask = aimMask;
            runner.aimFromShotPose = aimPoseSource == "shoot-ready";
            runner.fireShot = aimShotScreen == "1" || aimShotScreen == "hold-rise";
            runner.aimDuringRise = aimShotScreen == "hold-rise" ||
                aimPoseSource == "shoot-ready" || agileKneel;
            runner.agileKneel = agileKneel;
            runner.agileFootIk = agileFootIk == "1";
            runner.agileKneeSupport = agileKneeSupport == "1";
            runner.selectedKneelVariant = selectedKneelVariant;
            runner.exitMovement = kneelExit == "walk" ? MotionPilotMovement.ForwardWalk :
                kneelExit == "run" ? MotionPilotMovement.ForwardRun : MotionPilotMovement.Idle;
            runner.rifle = recorder == null ? null : recorder.rifle;
            runner.collisionMode = collisionMode;
            runner.drawCollisionWall = collisionDraw == "1";
            runner.clipPath = path;
            runner.output = output;
            runner.proxyEnabled = proxyMode == "on";
            runner.rootMode = rootMode;
            runner.captureAll = captureAll == "1";
            runner.frameRate = rate;
            runner.sourceStart = sourceStart;
            runner.sourceEnd = sourceEnd;
            runner.applySourceFootIk = sourceFootIk == "1";
            runner.groundLeftFoot = leftFootGround == "1";
            runner.anchorGroundedLeftFoot = leftFootAnchor == "1";
            runner.anchorRightFoot = rightFootAnchor == "1";
            runner.anchorFootRotation = footRotationAnchor == "1";
            runner.groundBothFeet = bothFootGround == "1";
            runner.measureLegs = legEvidence == "1";
            runner.crouchRoundTrip = crouchRoundTrip == "1";
            runner.crouchMovingBlend = movingCrouchBlend;
            runner.forwardPair = pairedCrouch;
            runner.shallowPair = shallowCrouch;
            runner.alignPair = alignedCrouch;
            runner.pairEntry = pairEntry;
            runner.heldPairEntry = heldPairEntry;
            runner.reverseClip = reverseClip == "1";
            runner.duration = duration;
            runner.returnBlendLead = returnBlendLead;
            runner.returnBlendDuration = ReturnBlendDuration;
            runner.groundOffsets = offsets;
            runner.playback = playback;
            runner.proxy = proxies[0];
            Debug.LogFormat("RECOVERY PLAN: {0}", plan);
            Debug.LogFormat("RECOVERY RUNTIME SETUP: {0}, proxy {1}, root {2}, {3} samples at {4} Hz.",
                path, proxyMode, rootMode, count, rate);
            EditorApplication.isPlaying = true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void InspectGenericSource()
    {
        try
        {
            InspectGenericSourceCandidate();
            InspectHumanoidSourceCandidate(ClipPath, "HUMAN");
            InspectCorrectedMappingCandidate();
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void InspectConfiguredSource()
    {
        try
        {
            string path = Environment.GetEnvironmentVariable("MOTION_RECOVERY_CLIP_PATH");
            if (!IsExternalCandidatePath(path))
                throw new InvalidOperationException("Set MOTION_RECOVERY_CLIP_PATH to a supported external candidate.");
            InspectHumanoidSourceCandidate(path, "SOURCE");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void InspectStartupCurves()
    {
        try
        {
            string path = Environment.GetEnvironmentVariable("MOTION_RECOVERY_CLIP_PATH");
            if (!IsExternalCandidatePath(path))
                throw new InvalidOperationException("Set MOTION_RECOVERY_CLIP_PATH to a supported external candidate.");
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .SingleOrDefault(item => !item.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (clip == null || !clip.humanMotion || clip.length <= 1f / 120f)
                throw new InvalidOperationException("The selected Humanoid clip is missing or too short.");
            var curves = AnimationUtility.GetCurveBindings(clip)
                .Select(binding => new { binding, curve = AnimationUtility.GetEditorCurve(clip, binding) })
                .Where(item => item.curve != null && item.curve.length > 0)
                .Select(item => new {
                    item.binding,
                    item.curve,
                    start = item.curve.Evaluate(0f),
                    middle = item.curve.Evaluate(1f / 240f),
                    end = item.curve.Evaluate(1f / 120f)
                })
                .OrderByDescending(item => Mathf.Abs(item.middle - (item.start + item.end) * 0.5f))
                .ToArray();
            if (curves.Length == 0)
                throw new InvalidOperationException("No inspectable curves were found in the selected clip.");
            Debug.LogFormat("RECOVERY START CURVES: {0}, {1} curves, source rate {2:F3} Hz.",
                path, curves.Length, clip.frameRate);
            foreach (var item in curves.Take(20))
            {
                string keys = string.Join("; ", item.curve.keys.Take(4).Select(key =>
                    string.Format(CultureInfo.InvariantCulture, "{0:F6}:{1:F6}", key.time, key.value)).ToArray());
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "RECOVERY START CURVE: {0} {1}, values {2:F6}/{3:F6}/{4:F6}, keys {5}",
                    item.binding.path, item.binding.propertyName, item.start, item.middle, item.end, keys));
            }
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void InspectPilotRig()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath);
            MotionPilotPlayback playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
            if (playback == null || playback.subject == null || playback.authorDemo == null ||
                playback.authorDemo.animator == null)
                throw new InvalidOperationException("The existing isolated pilot scene is incomplete.");
            Animator animator = playback.authorDemo.animator;
            foreach (HumanBodyBones bone in new[] {
                HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck,
                HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot,
                HumanBodyBones.RightFoot })
            {
                Transform value = RequireBone(animator, bone);
                Debug.LogFormat("RECOVERY RIG BONE: {0} {1}", bone, HierarchyPath(value));
            }
            foreach (Renderer renderer in playback.subject.GetComponentsInChildren<Renderer>(true))
                Debug.LogFormat("RECOVERY RIG RENDERER: {0} {1}",
                    renderer.GetType().Name, HierarchyPath(renderer.transform));
            foreach (KevinIglesias.SpineProxy proxy in
                     playback.subject.GetComponentsInChildren<KevinIglesias.SpineProxy>(true))
            {
                SerializedProperty original = new SerializedObject(proxy).FindProperty("originalSpine");
                Transform spine = original == null ? null : original.objectReferenceValue as Transform;
                if (spine == null)
                    throw new InvalidOperationException("A pilot spine proxy has no original spine.");
                Debug.LogFormat("RECOVERY RIG PROXY: {0} -> {1}",
                    HierarchyPath(proxy.transform), HierarchyPath(spine));
            }
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void InspectPilotController()
    {
        try
        {
            const string path = "Assets/MotionPilot/PilotLocomotion.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
                throw new InvalidOperationException("The isolated pilot controller is missing.");
            foreach (AnimatorControllerLayer layer in controller.layers.Where(item =>
                         item.name == "Idles" || item.name == "Movement" ||
                         item.name.StartsWith("Weapon Hold", StringComparison.Ordinal) ||
                         item.name == "Motion Pilot Combat"))
            {
                Debug.LogFormat("RECOVERY CONTROLLER LAYER: {0}, default weight {1:F3}, mask {2}",
                    layer.name, layer.defaultWeight, layer.avatarMask == null ? "(none)" : layer.avatarMask.name);
                foreach (ChildAnimatorState child in layer.stateMachine.states)
                {
                    AnimatorState state = child.state;
                    Debug.LogFormat("RECOVERY CONTROLLER STATE: {0}, {1}, hash {2}, motion {3}",
                        layer.name, state.name, Animator.StringToHash(state.name),
                        state.motion == null ? "(none)" : state.motion.name);
                }
            }
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static string HierarchyPath(Transform value)
    {
        string path = value.name;
        while (value.parent != null)
        {
            value = value.parent;
            path = value.name + "/" + path;
        }
        return path;
    }

    private static bool IsKinemIQCrawlExit(string path)
    {
        return path == KinemIQCrawlExitPath || path == KinemIQCrawlExitCalibratedPath ||
            path == KinemIQCrawlExitArmatureOnlyPath;
    }

    private static bool IsCmuCandidatePath(string path)
    {
        return path.StartsWith(CmuPrefix, StringComparison.Ordinal) ||
            path.StartsWith(CmuKneelPrefix, StringComparison.Ordinal) ||
            path == CmuAgileLungePath || path == CmuAlternateLungePath;
    }

    private static bool IsExternalCandidatePath(string path)
    {
        return !string.IsNullOrEmpty(path) && !path.Contains("..") &&
            (IsKinemIQCrawlExit(path) ||
             path == Mesh2MotionPronePath ||
             path.StartsWith(AccadPrefix, StringComparison.Ordinal) ||
             IsCmuCandidatePath(path) ||
             path.StartsWith(TomazodPrefix, StringComparison.Ordinal) ||
             path.StartsWith(RocketboxPrefix, StringComparison.Ordinal));
    }

    private static void ConfigureSprintScreenClip(string path, string clipName)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
            throw new InvalidOperationException("The sprint screening source is missing: " + path);
        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Human ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }
        ModelImporterClipAnimation[] clips = importer.clipAnimations.Length == 0 ?
            importer.defaultClipAnimations : importer.clipAnimations;
        ModelImporterClipAnimation selected = clips.SingleOrDefault(item => item.name == clipName);
        if (selected == null)
            throw new InvalidOperationException("The sprint screening clip is missing: " + clipName +
                "; available takes: " + string.Join(", ", clips.Select(item => item.name).ToArray()));
        if (!selected.loopTime)
        {
            selected.loopTime = true;
            importer.clipAnimations = clips;
            changed = true;
        }
        if (changed) importer.SaveAndReimport();
        if (!AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>()
            .Any(item => item.isHuman && item.isValid))
            throw new InvalidOperationException("The sprint screening source has no valid Humanoid avatar.");
    }

    private static void InspectGenericSourceCandidate()
    {
        const string temporaryPath =
            "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/__recovery_source_screen.fbx";
        if (AssetDatabase.LoadMainAssetAtPath(temporaryPath) != null)
            throw new InvalidOperationException("Temporary source asset already exists: " + temporaryPath);
        if (!AssetDatabase.CopyAsset(ClipPath, temporaryPath))
            throw new InvalidOperationException("Could not copy the recovery source for Generic inspection.");

        GameObject source = null;
        PlayableGraph graph = default;
        try
        {
            ModelImporter importer = AssetImporter.GetAtPath(temporaryPath) as ModelImporter;
            if (importer == null)
                throw new InvalidOperationException("The temporary source importer is missing.");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(temporaryPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(temporaryPath);
            AnimationClip clip = assets.OfType<AnimationClip>().SingleOrDefault(item => item.name == ClipName);
            Avatar avatar = assets.OfType<Avatar>().SingleOrDefault(item => item.isValid);
            if (prefab == null || clip == null || avatar == null || clip.humanMotion)
                throw new InvalidOperationException("The Generic source model, avatar, or clip is invalid.");

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (!binding.propertyName.EndsWith("m_LocalPosition.y", StringComparison.Ordinal))
                    continue;
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve != null)
                    Debug.LogFormat("RECOVERY GENERIC CURVE: {0}, start {1:F3}, end {2:F3}",
                        binding.path, curve.Evaluate(0f), curve.Evaluate(clip.length));
            }

            source = UnityEngine.Object.Instantiate(prefab);
            Animator animator = source.GetComponent<Animator>();
            if (animator == null)
                animator = source.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            Transform[] bones = source.GetComponentsInChildren<Transform>(true)
                .Where(item => item.name.IndexOf("hip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               item.name.IndexOf("pelvis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               item.name.Equals("root", StringComparison.OrdinalIgnoreCase) ||
                               item.name.IndexOf("upperarm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               item.name.IndexOf("foot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               item.name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToArray();
            if (bones.Length < 4)
                throw new InvalidOperationException("The Generic source skeleton could not be identified.");
            Transform pelvis = bones.Single(item => item.name == "pelvis");
            Transform head = bones.Single(item => item.name == "Head");
            Transform leftUpperArm = bones.Single(item => item.name == "upperarm_l");
            Transform rightUpperArm = bones.Single(item => item.name == "upperarm_r");

            graph = PlayableGraph.Create("Recovery Generic source inspection");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Recovery source", animator);
            output.SetSourcePlayable(playable);
            graph.Play();
            float previousTime = 0f;
            foreach (float time in new[] { 0f, clip.length / 2f, clip.length - 0.0001f })
            {
                graph.Evaluate(time - previousTime);
                previousTime = time;
                foreach (Transform bone in bones)
                    Debug.LogFormat("RECOVERY GENERIC POSE: time {0:F3}, {1}, position {2:F3},{3:F3},{4:F3}",
                        time, bone.name, bone.position.x, bone.position.y, bone.position.z);
                Vector3 normal = Vector3.Cross(rightUpperArm.position - leftUpperArm.position,
                    head.position - pelvis.position);
                if (normal.sqrMagnitude < 0.000001f)
                    throw new InvalidOperationException("The Generic source torso orientation could not be measured.");
                normal.Normalize();
                Debug.LogFormat("RECOVERY GENERIC TORSO: time {0:F3}, normal {1:F3},{2:F3},{3:F3}",
                    time, normal.x, normal.y, normal.z);
            }
        }
        finally
        {
            if (graph.IsValid()) graph.Destroy();
            if (source != null) UnityEngine.Object.DestroyImmediate(source);
            if (!AssetDatabase.DeleteAsset(temporaryPath))
                throw new InvalidOperationException("Could not remove temporary source asset: " + temporaryPath);
        }
    }

    private static void InspectCorrectedMappingCandidate()
    {
        const string temporaryPath =
            "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/__recovery_corrected_screen.fbx";
        if (AssetDatabase.LoadMainAssetAtPath(temporaryPath) != null)
            throw new InvalidOperationException("Temporary source asset already exists: " + temporaryPath);
        if (!AssetDatabase.CopyAsset(ClipPath, temporaryPath))
            throw new InvalidOperationException("Could not copy the recovery source for mapping inspection.");
        try
        {
            Avatar original = AssetDatabase.LoadAllAssetsAtPath(ClipPath)
                .OfType<Avatar>().SingleOrDefault(item => item.isValid && item.isHuman);
            ModelImporter importer = AssetImporter.GetAtPath(temporaryPath) as ModelImporter;
            if (original == null || importer == null)
                throw new InvalidOperationException("The original avatar or temporary importer is missing.");

            ConfigureSourcePelvis(importer, original);
            InspectHumanoidSourceCandidate(temporaryPath, "CORRECTED");
        }
        finally
        {
            if (!AssetDatabase.DeleteAsset(temporaryPath))
                throw new InvalidOperationException("Could not remove temporary source asset: " + temporaryPath);
        }
    }

    private static void ConfigureSourcePelvis(ModelImporter importer, Avatar source)
    {
        HumanDescription description = source.humanDescription;
        if (description.human == null || description.skeleton == null)
            throw new InvalidOperationException("The recovery source has no Humanoid mapping.");
        int hipsIndex = Array.FindIndex(description.human, item => item.humanName == "Hips");
        if (hipsIndex < 0 || !description.skeleton.Any(item => item.name == "pelvis"))
            throw new InvalidOperationException("The recovery source pelvis was not found in the Humanoid mapping.");
        HumanBone hips = description.human[hipsIndex];
        if (hips.boneName == "pelvis")
            return;
        if (hips.boneName != "root")
            throw new InvalidOperationException("The recovery source has an unexpected Hips mapping: " + hips.boneName);
        hips.boneName = "pelvis";
        description.human[hipsIndex] = hips;
        importer.humanDescription = description;
        importer.SaveAndReimport();
    }

    private static void InspectHumanoidSourceCandidate(string path, string tag)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        AnimationClip[] clips = assets.OfType<AnimationClip>()
            .Where(item => !item.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
        AnimationClip clip = clips.SingleOrDefault(item => item.name == ClipName);
        if (clip == null && clips.Length == 1)
            clip = clips[0];
        Avatar avatar = assets.OfType<Avatar>().SingleOrDefault(item => item.isValid && item.isHuman);
        if (prefab == null || clip == null || avatar == null || !clip.humanMotion)
            throw new InvalidOperationException("The Humanoid source model, avatar, or clip is invalid.");

        GameObject source = UnityEngine.Object.Instantiate(prefab);
        PlayableGraph graph = default;
        try
        {
            Animator animator = source.GetComponent<Animator>();
            if (animator == null)
                animator = source.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            Debug.LogFormat("RECOVERY {0} TRANSFORM: position {1}, rotation {2}, local scale {3}, avatar scale {4:F4}",
                tag, animator.transform.position, animator.transform.rotation.eulerAngles,
                animator.transform.localScale, animator.humanScale);
            HumanBodyBones[] bones = {
                HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot
            };
            for (HumanBodyBones bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++)
            {
                Transform mapped = animator.GetBoneTransform(bone);
                if (mapped != null)
                    Debug.LogFormat("RECOVERY {0} MAPPING: {1} -> {2}", tag, bone, mapped.name);
            }

            graph = PlayableGraph.Create("Recovery Humanoid source inspection");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Recovery source", animator);
            output.SetSourcePlayable(playable);
            graph.Play();
            float previousTime = 0f;
            foreach (float time in new[] { 0f, clip.length / 2f, clip.length - 0.0001f })
            {
                if (time == 0f)
                    graph.Evaluate(0f);
                int steps = Mathf.CeilToInt((time - previousTime) * FrameRate);
                float startTime = previousTime;
                for (int step = 1; step <= steps; step++)
                {
                    float nextTime = Mathf.Min(startTime + step / (float)FrameRate, time);
                    graph.Evaluate(nextTime - previousTime);
                    previousTime = nextTime;
                }
                foreach (HumanBodyBones bone in bones)
                {
                    Transform transform = RequireBone(animator, bone);
                    Debug.LogFormat("RECOVERY {0} POSE: time {1:F3}, {2}, position {3:F3},{4:F3},{5:F3}",
                        tag, time, bone, transform.position.x, transform.position.y, transform.position.z);
                }
            }
        }
        finally
        {
            if (graph.IsValid()) graph.Destroy();
            UnityEngine.Object.DestroyImmediate(source);
        }
    }

    private static void CaptureCandidate()
    {
        string output = Environment.GetEnvironmentVariable("MOTION_RECOVERY_SCREEN_OUTPUT");
        if (string.IsNullOrEmpty(output))
            throw new InvalidOperationException("Set MOTION_RECOVERY_SCREEN_OUTPUT to a new directory.");
        output = Path.GetFullPath(output);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new InvalidOperationException("The recovery screen output directory must be empty: " + output);
        Directory.CreateDirectory(Path.Combine(output, "front"));
        Directory.CreateDirectory(Path.Combine(output, "side"));

        string selectedClipPath = Environment.GetEnvironmentVariable("MOTION_RECOVERY_CLIP_PATH");
        string selectedClipName = Environment.GetEnvironmentVariable("MOTION_RECOVERY_NAMED_CLIP");
        string expectedMotion = Environment.GetEnvironmentVariable("MOTION_RECOVERY_EXPECTED_MOTION");
        if (!string.IsNullOrEmpty(expectedMotion) && expectedMotion != "idle")
            throw new InvalidOperationException("The recovery screening expectation is invalid.");
        if (string.IsNullOrEmpty(selectedClipPath))
            selectedClipPath = ClipPath;
        bool isQuaterniusKneel = selectedClipPath == OriginalSprintPath &&
            selectedClipName == QuaterniusKneelClipName;
        if ((selectedClipPath != ClipPath && !IsExternalCandidatePath(selectedClipPath) && !isQuaterniusKneel) ||
            (!string.IsNullOrEmpty(selectedClipName) && !isQuaterniusKneel))
            throw new InvalidOperationException("The selected recovery candidate is outside the screening assets.");
        ModelImporter importer = AssetImporter.GetAtPath(selectedClipPath) as ModelImporter;
        if (importer == null)
            throw new InvalidOperationException("The recovery animation importer is missing: " + selectedClipPath);
        if (importer.animationType != ModelImporterAnimationType.Human ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }
        bool isCmu = IsCmuCandidatePath(selectedClipPath);
        bool hasCmuReferenceFrame = isCmu && selectedClipPath != CmuAgileLungePath &&
            selectedClipPath != CmuAlternateLungePath &&
            !selectedClipPath.EndsWith("-tpose.fbx", StringComparison.Ordinal);
        string endFrameValue = Environment.GetEnvironmentVariable("MOTION_RECOVERY_END_FRAME");
        if (!string.IsNullOrEmpty(endFrameValue) && !hasCmuReferenceFrame)
            throw new InvalidOperationException("The end-frame screening option requires a CMU reference-frame clip.");
        if (hasCmuReferenceFrame)
        {
            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            if (defaults.Length != 1)
                throw new InvalidOperationException("Expected one imported CMU recovery clip.");
            float endFrame = defaults[0].lastFrame;
            if (!string.IsNullOrEmpty(endFrameValue) &&
                (!float.TryParse(endFrameValue, NumberStyles.Float, CultureInfo.InvariantCulture, out endFrame) ||
                 float.IsNaN(endFrame) || float.IsInfinity(endFrame) ||
                 endFrame <= defaults[0].firstFrame + 1f || endFrame > defaults[0].lastFrame))
                throw new InvalidOperationException("The CMU screening end frame is invalid.");
            if (importer.clipAnimations.Length == 0)
            {
                defaults[0].firstFrame += 1f;
                defaults[0].lastFrame = endFrame;
                importer.clipAnimations = defaults;
                importer.SaveAndReimport();
            }
            else if (importer.clipAnimations.Length != 1 ||
                     Mathf.Abs(importer.clipAnimations[0].firstFrame - defaults[0].firstFrame - 1f) > 0.001f ||
                     Mathf.Abs(importer.clipAnimations[0].lastFrame - endFrame) > 0.001f)
            {
                throw new InvalidOperationException("The CMU screening frame range does not match the requested clip.");
            }
        }
        string heightMode = Environment.GetEnvironmentVariable("MOTION_RECOVERY_HEIGHT_MODE");
        if (!string.IsNullOrEmpty(heightMode))
        {
            if (selectedClipPath == ClipPath || isCmu ||
                (heightMode != "feet" && heightMode != "bake" && heightMode != "bake-xyz" &&
                 heightMode != "bake-all"))
                throw new InvalidOperationException("Unsupported recovery height-mode experiment.");
            ModelImporterClipAnimation[] settings = importer.defaultClipAnimations;
            if (settings.Length != 1)
                throw new InvalidOperationException("Expected one imported recovery clip for the height experiment.");
            settings[0].keepOriginalPositionY = heightMode != "feet";
            settings[0].heightFromFeet = heightMode == "feet";
            settings[0].lockRootHeightY = heightMode == "bake" || heightMode == "bake-xyz" ||
                heightMode == "bake-all";
            if (heightMode == "bake-xyz" || heightMode == "bake-all")
                settings[0].lockRootPositionXZ = true;
            if (heightMode == "bake-all") settings[0].lockRootRotation = true;
            importer.clipAnimations = settings;
            importer.SaveAndReimport();
        }

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(selectedClipPath);
        foreach (Avatar avatar in assets.OfType<Avatar>())
            Debug.LogFormat("RECOVERY SOURCE AVATAR: {0}, valid {1}, human {2}",
                avatar.name, avatar.isValid, avatar.isHuman);
        Avatar sourceAvatar = assets.OfType<Avatar>().SingleOrDefault(avatar => avatar.isValid && avatar.isHuman);
        if (sourceAvatar == null)
            throw new InvalidOperationException("Recovery candidate has no valid Humanoid source avatar.");
        if (selectedClipPath == ClipPath || selectedClipPath == Mesh2MotionPronePath)
            ConfigureSourcePelvis(importer, sourceAvatar);
        assets = AssetDatabase.LoadAllAssetsAtPath(selectedClipPath);
        sourceAvatar = assets.OfType<Avatar>().SingleOrDefault(avatar => avatar.isValid && avatar.isHuman);
        AnimationClip[] clips = assets.OfType<AnimationClip>()
            .Where(item => !item.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
        AnimationClip clip = isQuaterniusKneel ?
            clips.SingleOrDefault(item => item.name == QuaterniusKneelClipName) :
            selectedClipPath == ClipPath ?
            clips.SingleOrDefault(item => item.name == ClipName) :
            clips.SingleOrDefault();
        if (sourceAvatar == null || clip == null || !clip.humanMotion || clip.isLooping ||
            clip.length <= MotionPilotRecoveryRuntimeProbe.EndMargin)
            throw new InvalidOperationException("Recovery candidate is not a valid, non-looping Humanoid clip.");
        HumanBone sourceHips = sourceAvatar.humanDescription.human.Single(item => item.humanName == "Hips");
        string expectedHips = selectedClipPath == ClipPath || selectedClipPath == Mesh2MotionPronePath ||
            isQuaterniusKneel ? "pelvis" :
            selectedClipPath.StartsWith(RocketboxPrefix, StringComparison.Ordinal) ? "Bip01 Pelvis" : "Hips";
        if (sourceHips.boneName != expectedHips)
            throw new InvalidOperationException("The recovery source Hips mapping was not saved correctly.");
        Debug.LogFormat("RECOVERY SOURCE: {0}, clip {1}, Hips {2}, frame rate {3:F2}",
            selectedClipPath, clip.name, sourceHips.boneName, clip.frameRate);
        ModelImporterClipAnimation[] importSettings = importer.clipAnimations.Length == 0 ?
            importer.defaultClipAnimations : importer.clipAnimations;
        foreach (ModelImporterClipAnimation settings in importSettings)
        {
            Debug.LogFormat("RECOVERY IMPORT: {0}, lock Y {1}, original Y {2}, feet Y {3}, height offset {4:F3}, first {5:F2}, last {6:F2}",
                settings.name, settings.lockRootHeightY, settings.keepOriginalPositionY,
                settings.heightFromFeet, settings.heightOffset, settings.firstFrame, settings.lastFrame);
        }
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (!binding.propertyName.StartsWith("RootT.", StringComparison.Ordinal) &&
                !binding.propertyName.StartsWith("MotionT.", StringComparison.Ordinal))
                continue;
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            if (curve != null)
                Debug.LogFormat("RECOVERY CURVE: {0} {1}, start {2:F3}, end {3:F3}",
                    binding.path, binding.propertyName, curve.Evaluate(0f), curve.Evaluate(clip.length));
        }

        EditorSceneManager.OpenScene(ScenePath);
        MotionPilotPlayback playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
        if (playback == null || playback.authorDemo == null || playback.authorDemo.animator == null ||
            playback.subject == null || playback.frontCamera == null || playback.sideCamera == null)
            throw new InvalidOperationException("The existing isolated pilot scene is incomplete.");
        Animator animator = playback.authorDemo.animator;
        if (animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
            throw new InvalidOperationException("The pilot target avatar is not a valid Humanoid.");
        Transform hips = RequireBone(animator, HumanBodyBones.Hips);
        Transform head = RequireBone(animator, HumanBodyBones.Head);
        Transform leftHand = RequireBone(animator, HumanBodyBones.LeftHand);
        Transform rightHand = RequireBone(animator, HumanBodyBones.RightHand);
        Transform leftUpperArm = RequireBone(animator, HumanBodyBones.LeftUpperArm);
        Transform rightUpperArm = RequireBone(animator, HumanBodyBones.RightUpperArm);
        Transform leftFoot = RequireBone(animator, HumanBodyBones.LeftFoot);
        Transform rightFoot = RequireBone(animator, HumanBodyBones.RightFoot);
        bool measureFootAngles = IsKinemIQCrawlExit(selectedClipPath) ||
            selectedClipPath == CmuAgileLungePath || selectedClipPath == CmuAlternateLungePath;
        Transform leftKnee = measureFootAngles ? RequireBone(animator, HumanBodyBones.LeftLowerLeg) : null;
        Transform rightKnee = measureFootAngles ? RequireBone(animator, HumanBodyBones.RightLowerLeg) : null;
        Transform leftToes = measureFootAngles ? RequireBone(animator, HumanBodyBones.LeftToes) : null;
        Transform rightToes = measureFootAngles ? RequireBone(animator, HumanBodyBones.RightToes) : null;
        MotionPilotTurnRootMotion turnMotion = animator.GetComponent<MotionPilotTurnRootMotion>();
        if (turnMotion != null)
            UnityEngine.Object.DestroyImmediate(turnMotion);
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = true;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();

        Camera front = playback.frontCamera;
        Camera side = playback.sideCamera;
        front.rect = side.rect = new Rect(0f, 0f, 1f, 1f);
        front.aspect = side.aspect = (float)Width / Height;
        MotionPilotPlayback.PositionCamera(front, playback.subject, new Vector3(3f, 2f, -4f));
        MotionPilotPlayback.PositionCamera(side, playback.subject, new Vector3(-4.5f, 1.65f, 0f));

        RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        if (!target.Create())
            throw new InvalidOperationException("Could not create the recovery screen render texture.");
        Texture2D pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        PlayableGraph graph = PlayableGraph.Create("Motion pilot recovery screening");
        SkinnedMeshRenderer[] skins = playback.subject.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Where(item => item.enabled && item.gameObject.activeInHierarchy).ToArray();
        Mesh[] bakedMeshes = new Mesh[skins.Length];
        GameObject[] bakedObjects = new GameObject[skins.Length];
        bool[] originalRendering = new bool[skins.Length];
        bool[][] leftFootVertices = new bool[skins.Length][];
        bool[][] rightFootVertices = new bool[skins.Length][];
        int configuredSkins = 0;
        try
        {
            if (skins.Length == 0)
                throw new InvalidOperationException("The pilot has no active skinned mesh to capture.");
            int leftVertexCount = 0;
            int rightVertexCount = 0;
            for (int index = 0; index < skins.Length; index++)
            {
                SkinnedMeshRenderer skin = skins[index];
                leftFootVertices[index] = MotionPilotRecoveryRuntimeProbe.WeightedBoneVertexMask(skin, leftFoot);
                rightFootVertices[index] = MotionPilotRecoveryRuntimeProbe.WeightedBoneVertexMask(skin, rightFoot);
                leftVertexCount += leftFootVertices[index].Count(item => item);
                rightVertexCount += rightFootVertices[index].Count(item => item);
                originalRendering[index] = skin.forceRenderingOff;
                skin.forceRenderingOff = true;
                configuredSkins++;
                var visual = new GameObject("Recovery baked skin " + index);
                bakedObjects[index] = visual;
                visual.transform.SetParent(skin.transform, false);
                visual.layer = skin.gameObject.layer;
                var mesh = new Mesh { name = "Recovery baked pose " + index };
                bakedMeshes[index] = mesh;
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = visual.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = skin.sharedMaterials;
                renderer.shadowCastingMode = skin.shadowCastingMode;
                renderer.receiveShadows = skin.receiveShadows;
            }
            if (leftVertexCount == 0 || rightVertexCount == 0)
                throw new InvalidOperationException("The pilot mesh has no weighted vertices for both feet.");
            Debug.LogFormat("RECOVERY SKIN: {0} meshes, {1} left-foot and {2} right-foot vertices.",
                skins.Length, leftVertexCount, rightVertexCount);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            AnimationPlayableOutput animationOutput = AnimationPlayableOutput.Create(graph, "Recovery", animator);
            animationOutput.SetSourcePlayable(playable);
            graph.Play();

            var evidence = new StringBuilder(
                "frame,time,normalized_time,root_x,root_y,root_z,hips_x,hips_y,hips_z,head_x,head_y,head_z," +
                "left_hand_x,left_hand_y,left_hand_z,right_hand_x,right_hand_y,right_hand_z," +
                "left_foot_x,left_foot_y,left_foot_z,right_foot_x,right_foot_y,right_foot_z," +
                "torso_normal_x,torso_normal_y,torso_normal_z,skin_min_y,skin_max_y," +
                "left_foot_mesh_min_y,right_foot_mesh_min_y,ground_offset_y\n");
            StringBuilder footAngles = measureFootAngles ?
                new StringBuilder("frame,time,left_shin_foot_angle_deg,right_shin_foot_angle_deg\n") : null;
            int count = MotionPilotRecoveryRuntimeProbe.SampleCount(clip.length, FrameRate);
            float[] groundOffsets = ReadGroundOffsets(
                Environment.GetEnvironmentVariable("MOTION_RECOVERY_GROUND_OFFSETS"), selectedClipPath, count, clip.length);
            float minimumHeadHeight = float.PositiveInfinity;
            float maximumHeadHeight = float.NegativeInfinity;
            float previousTime = 0f;
            float previousOffset = 0f;
            for (int frame = 0; frame < count; frame++)
            {
                float time = Mathf.Min(frame / (float)FrameRate, clip.length - 0.0001f);
                // Remove the previous correction before integrating the clip's root motion.
                animator.transform.position -= Vector3.up * previousOffset;
                graph.Evaluate(time - previousTime);
                previousTime = time;
                float groundOffset = groundOffsets[frame];
                animator.transform.position += Vector3.up * groundOffset;
                previousOffset = groundOffset;
                float skinMinY = float.PositiveInfinity;
                float skinMaxY = float.NegativeInfinity;
                float leftFootMinY = float.PositiveInfinity;
                float rightFootMinY = float.PositiveInfinity;
                for (int index = 0; index < configuredSkins; index++)
                {
                    skins[index].BakeMesh(bakedMeshes[index]);
                    if (bakedMeshes[index].vertexCount == 0)
                        throw new InvalidOperationException("The recovery skin pose did not bake.");
                    Vector3[] vertices = bakedMeshes[index].vertices;
                    if (vertices.Length != leftFootVertices[index].Length ||
                        vertices.Length != rightFootVertices[index].Length)
                        throw new InvalidOperationException("The baked recovery mesh changed vertex count.");
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        float y = skins[index].transform.TransformPoint(vertices[vertex]).y;
                        skinMinY = Mathf.Min(skinMinY, y);
                        skinMaxY = Mathf.Max(skinMaxY, y);
                        if (leftFootVertices[index][vertex]) leftFootMinY = Mathf.Min(leftFootMinY, y);
                        if (rightFootVertices[index][vertex]) rightFootMinY = Mathf.Min(rightFootMinY, y);
                    }
                }
                minimumHeadHeight = Mathf.Min(minimumHeadHeight, head.position.y);
                maximumHeadHeight = Mathf.Max(maximumHeadHeight, head.position.y);

                CaptureFrame(front, target, pixels, Path.Combine(output, "front", frame.ToString("D4") + ".png"));
                CaptureFrame(side, target, pixels, Path.Combine(output, "side", frame.ToString("D4") + ".png"));
                Vector3 torsoNormal = Vector3.Cross(rightUpperArm.position - leftUpperArm.position,
                    head.position - hips.position);
                if (torsoNormal.sqrMagnitude < 0.000001f)
                    throw new InvalidOperationException("The torso orientation could not be measured.");
                torsoNormal.Normalize();
                if (footAngles != null)
                {
                    Vector3 leftShin = leftKnee.position - leftFoot.position;
                    Vector3 rightShin = rightKnee.position - rightFoot.position;
                    Vector3 leftShoe = leftToes.position - leftFoot.position;
                    Vector3 rightShoe = rightToes.position - rightFoot.position;
                    if (leftShin.sqrMagnitude < 0.000001f || rightShin.sqrMagnitude < 0.000001f ||
                        leftShoe.sqrMagnitude < 0.000001f || rightShoe.sqrMagnitude < 0.000001f)
                        throw new InvalidOperationException("The shin or foot direction could not be measured.");
                    footAngles.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F5},{2:F3},{3:F3}\n",
                        frame, time, Vector3.Angle(leftShin, leftShoe), Vector3.Angle(rightShin, rightShoe));
                }
                evidence.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1:F5},{2:F5},{3:F5},{4:F5},{5:F5},{6:F5},{7:F5},{8:F5}," +
                    "{9:F5},{10:F5},{11:F5},{12:F5},{13:F5},{14:F5}," +
                    "{15:F5},{16:F5},{17:F5},{18:F5},{19:F5},{20:F5}," +
                    "{21:F5},{22:F5},{23:F5},{24:F5},{25:F5},{26:F5}," +
                    "{27:F5},{28:F5},{29:F5},{30:F5},{31:F5}\n",
                    frame, time, time / clip.length,
                    animator.transform.position.x, animator.transform.position.y, animator.transform.position.z,
                    hips.position.x, hips.position.y, hips.position.z,
                    head.position.x, head.position.y, head.position.z,
                    leftHand.position.x, leftHand.position.y, leftHand.position.z,
                    rightHand.position.x, rightHand.position.y, rightHand.position.z,
                    leftFoot.position.x, leftFoot.position.y, leftFoot.position.z,
                    rightFoot.position.x, rightFoot.position.y, rightFoot.position.z,
                    torsoNormal.x, torsoNormal.y, torsoNormal.z,
                    skinMinY, skinMaxY, leftFootMinY, rightFootMinY, groundOffset);
            }
            if (expectedMotion != "idle" && maximumHeadHeight - minimumHeadHeight < 0.05f)
                throw new InvalidOperationException("The target Humanoid pose did not visibly change during sampling.");
            File.WriteAllText(Path.Combine(output, "recovery-evidence.csv"), evidence.ToString());
            if (footAngles != null)
                File.WriteAllText(Path.Combine(output, "foot-angle-evidence.csv"), footAngles.ToString());
            Debug.LogFormat("RECOVERY SCREEN: {0} frames, {1:F3} seconds, head height range {2:F3} m.",
                count, clip.length, maximumHeadHeight - minimumHeadHeight);
        }
        finally
        {
            graph.Destroy();
            for (int index = 0; index < configuredSkins; index++)
            {
                skins[index].forceRenderingOff = originalRendering[index];
                if (bakedObjects[index] != null) UnityEngine.Object.DestroyImmediate(bakedObjects[index]);
                if (bakedMeshes[index] != null) UnityEngine.Object.DestroyImmediate(bakedMeshes[index]);
            }
            front.targetTexture = null;
            side.targetTexture = null;
            if (RenderTexture.active == target) RenderTexture.active = null;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
    }

    private struct GroundCalibration
    {
        public float[] offsets;
        public int rate;
    }

    private static GroundCalibration ReadGroundCalibration(string path, string clipPath, float clipLength)
    {
        int rate = FrameRate;
        if (string.IsNullOrEmpty(path))
            return new GroundCalibration {
                offsets = new float[MotionPilotRecoveryRuntimeProbe.SampleCount(clipLength, rate)], rate = rate
            };
        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2)
            throw new InvalidOperationException("The ground-offset evidence is missing its header.");
        if (lines[0] != "clip," + clipPath)
            throw new InvalidOperationException("The ground-offset evidence does not match the requested clip or transition plan.");
        int header = 1;
        if (lines.Length > 1 && lines[1].StartsWith("rate,", StringComparison.Ordinal))
        {
            if (!int.TryParse(lines[1].Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out rate) ||
                (rate != 30 && rate != 60 && rate != 120 && rate != 240))
                throw new InvalidOperationException("The ground-offset evidence has an invalid sampling rate.");
            header++;
        }
        int count = MotionPilotRecoveryRuntimeProbe.SampleCount(clipLength, rate);
        if (lines.Length != count + header + 1 || lines[header] != "frame,time,offset_y")
            throw new InvalidOperationException("The ground-offset evidence has the wrong header or frame count.");
        float[] offsets = new float[count];
        for (int frame = 0; frame < count; frame++)
        {
            string[] fields = lines[frame + header + 1].Split(',');
            if (fields.Length != 3 ||
                !int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) ||
                !float.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float time) ||
                !float.TryParse(fields[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float offset))
                throw new InvalidOperationException("The ground-offset evidence contains an invalid row.");
            float expectedTime = Mathf.Min(frame / (float)rate, clipLength - 0.0001f);
            if (index != frame || float.IsNaN(time) || float.IsInfinity(time) ||
                float.IsNaN(offset) || float.IsInfinity(offset) ||
                Mathf.Abs(time - expectedTime) > 0.0001f || Mathf.Abs(offset) > 1f)
                throw new InvalidOperationException("The ground-offset evidence does not match this clip.");
            offsets[frame] = offset;
        }
        Debug.LogFormat("RECOVERY GROUND OFFSETS: {0}, {1} frames at {2} Hz.", path, count, rate);
        return new GroundCalibration { offsets = offsets, rate = rate };
    }

    private static float[] ReadGroundOffsets(string path, string clipPath, int count, float clipLength)
    {
        GroundCalibration calibration = ReadGroundCalibration(path, clipPath, clipLength);
        if (calibration.rate != FrameRate || calibration.offsets.Length != count)
            throw new InvalidOperationException("The editor screen requires offsets sampled at 30 Hz.");
        return calibration.offsets;
    }

    private static float[] ResampleGroundOffsets(GroundCalibration calibration, float duration, int rate, int count)
    {
        float[] source = calibration.offsets;
        if (source.Length < 2 ||
            (source.Length - 2) / (float)calibration.rate >= duration - 0.0001f)
            throw new InvalidOperationException("The ground-offset calibration times are not strictly increasing.");
        float[] result = new float[count];
        for (int frame = 0; frame < count; frame++)
        {
            float time = Mathf.Min(frame / (float)rate, duration - 0.0001f);
            int index = Mathf.Min(Mathf.FloorToInt(time * calibration.rate), source.Length - 2);
            float start = index / (float)calibration.rate;
            float end = Mathf.Min((index + 1) / (float)calibration.rate, duration - 0.0001f);
            result[frame] = Mathf.Lerp(source[index], source[index + 1], (time - start) / (end - start));
        }
        return result;
    }

    private static Transform RequireBone(Animator animator, HumanBodyBones bone)
    {
        Transform result = animator.GetBoneTransform(bone);
        if (result == null)
            throw new InvalidOperationException("The target Humanoid has no " + bone + " bone.");
        return result;
    }

    private static void CaptureFrame(Camera camera, RenderTexture target, Texture2D pixels, string path)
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
}
