using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MotionPilotKneelPlaybackScreen
{
    private const int Width = 840;
    private const int Height = 720;
    private static int frameRate = 30;
    private static int imageStride = 1;
    private static int imagePhase;
    private static bool captureImages = true;
    private static bool swapExits;
    private static MotionPilotPlayback playback;
    private static MotionPilotKneelAction action;
    private static MotionPilotKneelGrounding playableGrounding;
    private static Animator animator;
    private static Transform groundTarget;
    private static Transform rifle;
    private static Transform[] rifleMeshes;
    private static Vector3[][] rifleVertices;
    private static int[][] rifleTriangles;
    private static MotionPilotKneelDiagnosticIk diagnosticIk;
    private static MotionPilotKneelDiagnosticStarter diagnosticStarter;
    private static FieldInfo elapsedField;
    private static int movementLayer;
    private static int idleLayer;
    private static RenderTexture target;
    private static Texture2D pixels;
    private static SkinnedMeshRenderer[] skins;
    private static Mesh[] meshes;
    private static Vector3[][] bindVertices;
    private static BoneWeight[][] bindWeights;
    private static Matrix4x4[][] bindPoses;
    private static Transform[][] skinBones;
    private static SupportVertex[][] supportVertices;
    private static bool[][] leftFootVertices;
    private static bool[][] rightFootVertices;
    private static bool[][] rightLegVertices;
    private static bool[][] leftHandVertices;
    private static bool[][] rightHandVertices;
    private static bool captureHandProximity;
    private static StringBuilder handProximityEvidence;
    private static StringBuilder handProximitySample;
    private static bool handProximitySampleCaptured;
    private static float handProximitySampleTime = -1f;
    private static Transform rightKnee;
    private static Transform[] witnessBones;
    private static int minimumSkin;
    private static int minimumVertex;
    private static Vector3 minimumWorld;
    private static StringBuilder evidence;
    private static string output;
    private static int previousFrame = -1;
    private static int warmup;
    private static int attempt;
    private static int frame;
    private static int exitFrame;
    private static int shotEntries;
    private static bool shooting;
    private static bool started;
    private static bool startRequested;
    private static bool correctGround;
    private static float previousGroundOffset;
    private static Vector3 exitPosition;
    private static Vector3 initialKneeRelativeToHead;
    private static float maximumRelativeKneeMotion;

    private struct SupportVertex
    {
        public int skin;
        public int vertex;
    }

    static MotionPilotKneelPlaybackScreen()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    public static void Capture()
    {
        try
        {
            string path = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_OUTPUT");
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException("Set MOTION_KNEEL_PLAYBACK_OUTPUT to a new directory.");
            path = Path.GetFullPath(path);
            if (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any())
                throw new InvalidOperationException("The capture directory must be empty.");
            EditorSceneManager.OpenScene("Assets/MotionPilot/MotionPilot.unity", OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_OUTPUT")))
            return;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        try
        {
            if (!EditorApplication.isPlaying || Time.frameCount == previousFrame) return;
            previousFrame = Time.frameCount;
            if (playback == null)
            {
                playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
                if (playback == null || playback.kneelAction == null || playback.authorDemo == null)
                    throw new InvalidOperationException("The playable scene is missing its kneel action.");
                action = playback.kneelAction;
                animator = playback.authorDemo.animator;
                movementLayer = animator.GetLayerIndex("Movement");
                idleLayer = animator.GetLayerIndex("Idles");
                elapsedField = typeof(MotionPilotKneelAction).GetField("elapsed",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (movementLayer < 0 || idleLayer < 0 || elapsedField == null)
                    throw new InvalidOperationException("The diagnostic animation timing sources are missing.");
                output = Path.GetFullPath(Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_OUTPUT"));
                string groundMode = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_GROUND");
                string handProximity = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_HAND_PROXIMITY");
                if (!string.IsNullOrEmpty(handProximity) && handProximity != "0" && handProximity != "1")
                    throw new InvalidOperationException("The hand proximity setting must be 0 or 1.");
                captureHandProximity = handProximity == "1";
                if (captureHandProximity && groundMode != "playable")
                    throw new InvalidOperationException("Hand proximity requires the playable grounding mode.");
                string handSampleTime = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_HAND_SAMPLE_TIME");
                if (!string.IsNullOrEmpty(handSampleTime) &&
                    (!captureHandProximity ||
                     !float.TryParse(handSampleTime, NumberStyles.Float, CultureInfo.InvariantCulture,
                         out handProximitySampleTime) ||
                     float.IsNaN(handProximitySampleTime) || float.IsInfinity(handProximitySampleTime) ||
                     handProximitySampleTime < 0f))
                    throw new InvalidOperationException("The hand proximity sample time is invalid.");
                if (!string.IsNullOrEmpty(groundMode) && groundMode != "body" && groundMode != "body-ik" &&
                    groundMode != "body-rig" && groundMode != "body-rig-ik" && groundMode != "playable")
                    throw new InvalidOperationException("Unsupported diagnostic grounding mode: " + groundMode);
                playableGrounding = animator.GetComponent<MotionPilotKneelGrounding>();
                if (groundMode == "playable")
                {
                    if (playableGrounding == null || !playableGrounding.enabled)
                        throw new InvalidOperationException("The saved playable grounding is missing or disabled.");
                }
                else if (playableGrounding != null) playableGrounding.enabled = false;
                string rate = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_RATE");
                if (!string.IsNullOrEmpty(rate) &&
                    (!int.TryParse(rate, out frameRate) || frameRate < 15 || frameRate > 240))
                    throw new InvalidOperationException("The diagnostic frame rate must be between 15 and 240.");
                string imageMode = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_CAPTURE_IMAGES");
                if (!string.IsNullOrEmpty(imageMode) && imageMode != "0" && imageMode != "1")
                    throw new InvalidOperationException("The diagnostic image setting must be 0 or 1.");
                captureImages = imageMode != "0";
                string stride = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_IMAGE_STRIDE");
                if (!string.IsNullOrEmpty(stride) &&
                    (!int.TryParse(stride, out imageStride) || imageStride < 1 || imageStride > frameRate))
                    throw new InvalidOperationException("The diagnostic image stride is invalid.");
                string phase = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_IMAGE_PHASE");
                if (!string.IsNullOrEmpty(phase) &&
                    (!int.TryParse(phase, out imagePhase) || imagePhase < 0 || imagePhase >= imageStride))
                    throw new InvalidOperationException("The diagnostic image phase is invalid.");
                string noGraphics = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_NO_GRAPHICS");
                if (!string.IsNullOrEmpty(noGraphics) && noGraphics != "0" && noGraphics != "1")
                    throw new InvalidOperationException("The diagnostic no-graphics setting must be 0 or 1.");
                if (noGraphics == "1" && captureImages)
                    throw new InvalidOperationException("The no-graphics diagnostic cannot capture images.");
                string exits = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_SWAP_EXITS");
                if (!string.IsNullOrEmpty(exits) && exits != "0" && exits != "1")
                    throw new InvalidOperationException("The diagnostic exit setting must be 0 or 1.");
                swapExits = exits == "1";
                string startMode = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_START");
                if (!string.IsNullOrEmpty(startMode) && startMode != "update" && startMode != "review-input")
                    throw new InvalidOperationException("Unsupported diagnostic start mode: " + startMode);
                if (startMode == "update" || startMode == "review-input")
                {
                    diagnosticStarter = playback.gameObject.AddComponent<MotionPilotKneelDiagnosticStarter>();
                    diagnosticStarter.action = action;
                    diagnosticStarter.playback = playback;
                    diagnosticStarter.reviewInput = startMode == "review-input";
                }
                if (Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_PRIME_ANIMATOR") == "1")
                {
                    if (startMode != "review-input")
                        throw new InvalidOperationException("The animator diagnostic requires review input.");
                    playback.gameObject.AddComponent<MotionPilotKneelRuntimeGroundCheck.FirstFrameAnimatorProbe>();
                }
                string timingMode = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_TIMING");
                if (!string.IsNullOrEmpty(timingMode))
                {
                    if (timingMode != "reference-30" || diagnosticStarter == null)
                        throw new InvalidOperationException("The diagnostic timing mode requires an Update start.");
                    MotionPilotKneelDiagnosticTiming timing =
                        playback.gameObject.AddComponent<MotionPilotKneelDiagnosticTiming>();
                    timing.Initialize(action, animator, elapsedField);
                }
                correctGround = !string.IsNullOrEmpty(groundMode) && groundMode != "playable";
                MotionPilotKneelIdleLock.AddIfRequested(action);
                string startTiming = Environment.GetEnvironmentVariable("MOTION_KNEEL_START_TIMING_PROBE");
                if (!string.IsNullOrEmpty(startTiming) && startTiming != "0" && startTiming != "1")
                    throw new InvalidOperationException("The start timing diagnostic setting must be 0 or 1.");
                string referenceStart = Environment.GetEnvironmentVariable("MOTION_KNEEL_REFERENCE_START_PROBE");
                if (!string.IsNullOrEmpty(referenceStart) && referenceStart != "0" && referenceStart != "1")
                    throw new InvalidOperationException("The reference start diagnostic setting must be 0 or 1.");
                if (referenceStart == "1")
                {
                    if (startMode != "review-input" || startTiming == "1" || !string.IsNullOrEmpty(timingMode) ||
                        Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_PRIME_ANIMATOR") == "1")
                        throw new InvalidOperationException("The reference start diagnostic requires review input without other timing probes.");
                    playback.gameObject.AddComponent<MotionPilotKneelRuntimeGroundCheck.ReferenceStartProbe>();
                }
                if (startTiming == "1")
                {
                    if (startMode != "review-input" || !string.IsNullOrEmpty(timingMode) ||
                        Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_PRIME_ANIMATOR") == "1")
                        throw new InvalidOperationException("The start timing diagnostic requires review input without other timing probes.");
                    playback.gameObject.AddComponent<MotionPilotKneelRuntimeGroundCheck.StartTimingProbe>();
                }
                if (groundMode == "body-ik" || groundMode == "body-rig-ik")
                {
                    diagnosticIk = animator.gameObject.AddComponent<MotionPilotKneelDiagnosticIk>();
                    diagnosticIk.Initialize(animator, action);
                }
                Directory.CreateDirectory(output);
                Time.captureFramerate = frameRate;
                if (noGraphics == "1")
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                else
                {
                    target = new RenderTexture(Width, Height, 24);
                    if (!target.Create()) throw new InvalidOperationException("Could not create render texture.");
                    pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                }
                playback.frontCamera.enabled = false;
                playback.sideCamera.enabled = false;
                playback.frontCamera.rect = new Rect(0f, 0f, 1f, 1f);
                playback.sideCamera.rect = new Rect(0f, 0f, 1f, 1f);
                playback.frontCamera.aspect = (float)Width / Height;
                playback.sideCamera.aspect = (float)Width / Height;
                PrepareGroundEvidence();
                rifle = playback.subject.GetComponentsInChildren<Transform>(true)
                    .SingleOrDefault(item => item.name == "HumanM_Rifle");
                if (rifle == null)
                    throw new InvalidOperationException("The diagnostic rifle is missing.");
                PrepareWeaponEvidence();
                groundTarget = animator.transform;
                if (groundMode == "body-rig" || groundMode == "body-rig-ik")
                {
                    groundTarget = animator.transform.Find("Rig");
                    if (groundTarget == null || !rifle.IsChildOf(groundTarget) ||
                        witnessBones.Any(bone => !bone.IsChildOf(groundTarget)))
                        throw new InvalidOperationException("The diagnostic rig does not contain the body and rifle.");
                    if (playback.frontCamera.transform.IsChildOf(groundTarget) ||
                        playback.sideCamera.transform.IsChildOf(groundTarget) ||
                        playback.subject.GetComponentsInChildren<Collider>(true)
                            .Any(collider => collider.transform.IsChildOf(groundTarget)))
                        throw new InvalidOperationException("The diagnostic rig contains a camera or collider.");
                }
                string supportDirectory = Environment.GetEnvironmentVariable("MOTION_KNEEL_PLAYBACK_SUPPORT_SET");
                if (!string.IsNullOrEmpty(supportDirectory))
                    PrepareSupportVertices(Path.GetFullPath(supportDirectory));
            }

            bool runExit = (attempt == 1) != swapExits;
            playback.SetReviewInput(started && !action.IsActive ? 1 : 0, 0, runExit,
                false, false, false);
            if (!started)
            {
                if (startRequested)
                {
                    if (!diagnosticStarter.completed)
                    {
                        RenderFrame(playback.frontCamera);
                        RenderFrame(playback.sideCamera);
                        return;
                    }
                    if (!(diagnosticStarter.reviewInput ? action.IsActive : diagnosticStarter.started) ||
                        action.SelectedVariant != attempt)
                        throw new InvalidOperationException("Could not start the requested kneel variant in Update.");
                    startRequested = false;
                    BeginCapture();
                }
                else
                {
                    if (++warmup < frameRate)
                    {
                        if (diagnosticStarter != null)
                        {
                            RenderFrame(playback.frontCamera);
                            RenderFrame(playback.sideCamera);
                        }
                        return;
                    }
                    BeginAttempt();
                    if (!started)
                    {
                        RenderFrame(playback.frontCamera);
                        RenderFrame(playback.sideCamera);
                        return;
                    }
                }
            }

            int layer = animator.GetLayerIndex("Motion Pilot Combat");
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
            AnimatorStateInfo next = animator.IsInTransition(layer)
                ? animator.GetNextAnimatorStateInfo(layer) : current;
            int shootingHash = Animator.StringToHash("Shooting");
            bool nowShooting = current.shortNameHash == shootingHash || next.shortNameHash == shootingHash;
            if (nowShooting && !shooting) shotEntries++;
            shooting = nowShooting;
            float[] rawGround = MeasureGround();
            float groundOffset = 0f;
            if (correctGround && action.IsActive)
            {
                float requiredOffset = 0.001f - rawGround[0];
                groundOffset = Mathf.Max(requiredOffset, previousGroundOffset - 1.3f / frameRate);
                if (Mathf.Abs(groundOffset) > 1f)
                    throw new InvalidOperationException("Diagnostic grounding exceeds one meter.");
            }
            previousGroundOffset = groundOffset;
            float[] ground;
            int minimumSkinIndex;
            int minimumVertexIndex;
            float skinningError;
            bool supportAvailable = supportVertices != null && action.IsActive;
            float supportError = 0f;
            float singleVertexError = 0f;
            Vector3[] bonePositions = new Vector3[witnessBones.Length];
            Vector3 riflePosition;
            Vector3 rifleForward;
            float weaponMinimum;
            float leftHandDistance;
            float rightHandDistance;
            int weaponBelowGround;
            groundTarget.position += Vector3.up * groundOffset;
            try
            {
                ground = correctGround ? MeasureGround() : rawGround;
                minimumSkinIndex = minimumSkin;
                minimumVertexIndex = minimumVertex;
                skinningError = Vector3.Distance(minimumWorld, SkinVertex(minimumSkin, minimumVertex));
                if (supportAvailable)
                {
                    SupportVertex[] selected = supportVertices[action.SelectedVariant];
                    float minimum = float.PositiveInfinity;
                    for (int i = 0; i < selected.Length; i++)
                    {
                        float y = SkinVertex(selected[i].skin, selected[i].vertex).y;
                        if (i == 0) singleVertexError = y - ground[0];
                        minimum = Mathf.Min(minimum, y);
                    }
                    supportError = minimum - ground[0];
                }
                for (int i = 0; i < witnessBones.Length; i++)
                    bonePositions[i] = witnessBones[i].position;
                riflePosition = rifle.position;
                rifleForward = rifle.forward;
                MeasureWeapon(out weaponMinimum, out weaponBelowGround,
                    out leftHandDistance, out rightHandDistance);
                if (captureHandProximity)
                    CaptureHandProximity(nowShooting);
                Vector3 relativeKnee = bonePositions[5] - bonePositions[0];
                if (frame == 0) initialKneeRelativeToHead = relativeKnee;
                if (action.IsActive)
                    maximumRelativeKneeMotion = Mathf.Max(maximumRelativeKneeMotion,
                        Vector3.Distance(initialKneeRelativeToHead, relativeKnee));
                if (captureImages && frame % imageStride == imagePhase)
                {
                    CaptureFrame(playback.frontCamera, "front");
                    CaptureFrame(playback.sideCamera, "side");
                }
                else
                {
                    RenderFrame(playback.frontCamera);
                    RenderFrame(playback.sideCamera);
                }
            }
            finally
            {
                groundTarget.position -= Vector3.up * groundOffset;
            }
            evidence.AppendFormat(CultureInfo.InvariantCulture,
                "{0},{1:F5},{2},{3},{4},{5:F5},{6:F5},{7:F5},{8:F5},{9:F5},{10:F5},{11:F5},{12:F5}",
                frame, frame / (float)frameRate, action.SelectedVariant, action.IsActive,
                nowShooting, playback.subject.position.x, playback.subject.position.z,
                ground[0], ground[1], ground[2], ground[3], groundOffset, rawGround[0]);
            foreach (Vector3 position in bonePositions)
                evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F5},{1:F5},{2:F5}",
                    position.x, position.y, position.z);
            AnimatorStateInfo movementCurrent = animator.GetCurrentAnimatorStateInfo(movementLayer);
            bool movementTransition = animator.IsInTransition(movementLayer);
            AnimatorStateInfo movementNext = movementTransition
                ? animator.GetNextAnimatorStateInfo(movementLayer) : movementCurrent;
            AnimationClip selectedClip = action.SelectedVariant == 0 ? action.originalClip : action.agileClip;
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F5},{1},{2:F5},{3},{4:F5},{5},{6:F5},{7:F5},{8:F5}",
                (float)elapsedField.GetValue(action), movementCurrent.shortNameHash,
                movementCurrent.normalizedTime, movementNext.shortNameHash,
                movementNext.normalizedTime, movementTransition,
                movementTransition ? animator.GetAnimatorTransitionInfo(movementLayer).normalizedTime : 0f,
                animator.GetFloat("MotionPilotKneelSpeed"), selectedClip.length);
            bool combatTransition = animator.IsInTransition(layer);
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0},{1:F5},{2},{3:F5},{4},{5:F5}",
                current.shortNameHash, current.normalizedTime, next.shortNameHash, next.normalizedTime,
                combatTransition, combatTransition ? animator.GetAnimatorTransitionInfo(layer).normalizedTime : 0f);
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0},{1},{2:F6}",
                minimumSkinIndex, minimumVertexIndex, skinningError);
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0},{1:F6},{2:F6}",
                supportAvailable, supportError, singleVertexError);
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F5},{1:F5},{2:F5},{3:F5},{4:F5},{5:F5}",
                riflePosition.x, riflePosition.y, riflePosition.z,
                rifleForward.x, rifleForward.y, rifleForward.z);
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F5},{1},{2:F5},{3:F5}",
                weaponMinimum, weaponBelowGround, leftHandDistance, rightHandDistance);
            AnimatorStateInfo idle = animator.GetCurrentAnimatorStateInfo(idleLayer);
            bool idleTransition = animator.IsInTransition(idleLayer);
            AnimatorStateInfo idleNext = idleTransition ? animator.GetNextAnimatorStateInfo(idleLayer) : idle;
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0},{1:F5},{2},{3:F5},{4},{5:F5}",
                idle.shortNameHash, idle.normalizedTime, idleNext.shortNameHash, idleNext.normalizedTime,
                idleTransition, idleTransition ? animator.GetAnimatorTransitionInfo(idleLayer).normalizedTime : 0f);
            evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F6}",
                playableGrounding != null && playableGrounding.enabled ? playableGrounding.AppliedOffset : 0f);
            evidence.Append('\n');
            frame++;
            if (diagnosticIk != null) diagnosticIk.captureTime = frame / (float)frameRate;

            if (action.IsActive) return;
            if (maximumRelativeKneeMotion < 0.05f)
                throw new InvalidOperationException("The captured skeleton did not animate through the kneel.");
            if (exitFrame == 0) exitPosition = playback.subject.position;
            if (++exitFrame < frameRate * 2) return;
            if (shotEntries != 1)
                throw new InvalidOperationException("Expected one shooting state entry; observed " + shotEntries + ".");
            Vector3 delta = playback.subject.position - exitPosition;
            if (new Vector2(delta.x, delta.z).magnitude < (runExit ? 6f : 3f))
                throw new InvalidOperationException("The selected walk/run exit did not travel far enough.");
            string directory = AttemptDirectory();
            if (captureHandProximity && !handProximitySampleCaptured)
                throw new InvalidOperationException("The hand proximity probe did not capture the requested sample.");
            File.WriteAllText(Path.Combine(directory, "evidence.csv"), evidence.ToString());
            if (captureHandProximity)
            {
                File.WriteAllText(Path.Combine(directory, "hand-proximity.csv"), handProximityEvidence.ToString());
                File.WriteAllText(Path.Combine(directory, "hand-proximity-sample.csv"), handProximitySample.ToString());
            }
            Debug.Log("KNEEL PLAYBACK: verified variant " + attempt + " and one shooting state entry.");
            attempt++;
            if (attempt == 2)
            {
                Time.captureFramerate = 0;
                EditorApplication.Exit(0);
                return;
            }
            started = false;
            warmup = 0;
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void BeginAttempt()
    {
        FieldInfo field = typeof(MotionPilotKneelAction).GetField("random", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new InvalidOperationException("The kneel random selector is missing.");
        int seed = 0;
        while (seed < 1024 && new System.Random(seed).Next(2) != attempt) seed++;
        if (seed == 1024) throw new InvalidOperationException("Could not seed the requested kneel variant.");
        field.SetValue(action, new System.Random(seed));
        if (diagnosticStarter != null)
        {
            diagnosticStarter.Request();
            startRequested = true;
            return;
        }
        if (!action.TryStartRandom() || action.SelectedVariant != attempt)
            throw new InvalidOperationException("Could not start the requested kneel variant.");
        BeginCapture();
    }

    private static void BeginCapture()
    {
        string directory = AttemptDirectory();
        Directory.CreateDirectory(Path.Combine(directory, "front"));
        Directory.CreateDirectory(Path.Combine(directory, "side"));
        evidence = new StringBuilder("frame,time,variant,active,shooting,position_x,position_z," +
            "body_min_y,left_foot_min_y,right_foot_min_y,right_knee_region_min_y," +
            "diagnostic_root_offset,raw_body_min_y," +
            "head_x,head_y,head_z,left_hand_x,left_hand_y,left_hand_z," +
            "right_hand_x,right_hand_y,right_hand_z,left_foot_x,left_foot_y,left_foot_z," +
            "right_foot_x,right_foot_y,right_foot_z,right_knee_x,right_knee_y,right_knee_z," +
            "action_elapsed,current_state,current_state_normalized,next_state,next_state_normalized," +
            "movement_transition,movement_transition_progress,kneel_speed,selected_clip_length," +
            "combat_current,combat_current_normalized,combat_next,combat_next_normalized," +
            "combat_transition,combat_transition_progress,minimum_skin,minimum_vertex,cpu_skinning_error," +
            "support_available,support_error,single_vertex_error," +
            "rifle_x,rifle_y,rifle_z,rifle_forward_x,rifle_forward_y,rifle_forward_z," +
            "weapon_min_y,weapon_vertices_below_ground,left_hand_nearest_vertex_m,right_hand_nearest_vertex_m," +
            "idle_current,idle_current_normalized,idle_next,idle_next_normalized,idle_transition,idle_transition_progress," +
            "playable_rig_offset\n");
        if (captureHandProximity)
        {
            handProximityEvidence = new StringBuilder(
                "frame,time,action_elapsed,variant,active,shooting,left_vertex_count,right_vertex_count," +
                "left_nearest_vertex_m,right_nearest_vertex_m,left_vertices_within_2cm,right_vertices_within_2cm\n");
            handProximitySample = new StringBuilder("frame,region,x,y,z\n");
            handProximitySampleCaptured = false;
        }
        frame = 0;
        if (diagnosticIk != null) diagnosticIk.captureTime = 0f;
        previousGroundOffset = 0f;
        maximumRelativeKneeMotion = 0f;
        exitFrame = 0;
        shotEntries = 0;
        shooting = false;
        started = true;
    }

    [DefaultExecutionOrder(-110)]
    internal sealed class MotionPilotKneelDiagnosticStarter : MonoBehaviour
    {
        public MotionPilotKneelAction action;
        public MotionPilotPlayback playback;
        public bool reviewInput;
        public bool completed;
        public bool started;
        private bool requested;

        public void Request()
        {
            completed = false;
            started = false;
            requested = true;
        }

        private void Update()
        {
            if (!requested) return;
            requested = false;
            if (reviewInput) playback.RequestReviewKneel();
            else started = action.TryStartRandom();
            completed = true;
        }
    }

    [DefaultExecutionOrder(-90)]
    internal sealed class MotionPilotKneelDiagnosticTiming : MonoBehaviour
    {
        private MotionPilotKneelAction action;
        private Animator animator;
        private FieldInfo elapsed;
        private FieldInfo fireScheduled;
        private MethodInfo sourceTime;
        private bool shotForwarded;

        public void Initialize(MotionPilotKneelAction kneel, Animator target, FieldInfo elapsedField)
        {
            action = kneel;
            animator = target;
            elapsed = elapsedField;
            sourceTime = typeof(MotionPilotKneelAction).GetMethod("SourceTime",
                BindingFlags.Instance | BindingFlags.NonPublic);
            fireScheduled = typeof(MotionPilotKneelAction).GetField("fireScheduled",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (sourceTime == null || fireScheduled == null)
                throw new InvalidOperationException("The diagnostic timing sources are missing.");
        }

        private void Update()
        {
            if (!action.IsActive)
            {
                shotForwarded = false;
                return;
            }
            if (action.SelectedVariant != 1 || Time.deltaTime <= 0f) return;
            float now = (float)elapsed.GetValue(action);
            float previous = Mathf.Max(0f, now - Time.deltaTime);
            float current = now;
            float before = (float)sourceTime.Invoke(action, new object[] { previous });
            float after = (float)sourceTime.Invoke(action, new object[] { current });
            before = Mathf.Max(0f, before - 2f / 30f);
            after = Mathf.Max(0f, after - 2f / 30f);
            animator.SetFloat("MotionPilotKneelSpeed", Mathf.Max(0f, (after - before) / Time.deltaTime));
            animator.SetBool("MotionPilotAim", now + 0.00001f >= 1f / 30f);
            if (!shotForwarded && (bool)fireScheduled.GetValue(action) && !action.FirePending)
            {
                animator.ResetTrigger("MotionPilotFire");
                if (now + 0.00001f >= 23f / 30f)
                {
                    animator.SetTrigger("MotionPilotFire");
                    shotForwarded = true;
                }
            }
        }
    }

    internal sealed class MotionPilotKneelDiagnosticIk : MonoBehaviour
    {
        private Animator animator;
        private MotionPilotKneelAction action;
        private int combatLayer;
        public float captureTime;

        public void Initialize(Animator target, MotionPilotKneelAction kneel)
        {
            animator = target;
            action = kneel;
            combatLayer = animator.GetLayerIndex("Motion Pilot Combat");
            if (combatLayer < 0)
                throw new InvalidOperationException("The diagnostic IK needs the combat layer.");
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != combatLayer) return;
            float actionTime = diagnosticStarter != null ? (float)elapsedField.GetValue(action) : captureTime;
            float weight = action.IsActive && action.SelectedVariant == 1
                ? Mathf.SmoothStep(0f, 1f, (actionTime - 0.45f) / 0.2f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (actionTime - 1.8f) / 0.2f))
                : 0f;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, weight);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, weight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
            if (weight <= 0f) return;
            Vector3 left = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
            Vector3 right = animator.GetIKPosition(AvatarIKGoal.RightFoot);
            animator.bodyPosition -= Vector3.up * (0.26f * weight);
            animator.SetIKPosition(AvatarIKGoal.LeftFoot, left - Vector3.up * 0.1f);
            animator.SetIKPosition(AvatarIKGoal.RightFoot, right);
        }
    }

    private static string AttemptDirectory()
    {
        string variant = attempt == 0 ? "original" : "agile";
        bool runExit = (attempt == 1) != swapExits;
        return Path.Combine(output, variant + (runExit ? "-run" : "-walk"));
    }

    private static void PrepareGroundEvidence()
    {
        Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        Transform rightHip = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        witnessBones = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.Head),
            animator.GetBoneTransform(HumanBodyBones.LeftHand),
            animator.GetBoneTransform(HumanBodyBones.RightHand),
            leftFoot, rightFoot, rightKnee
        };
        if (rightHip == null || witnessBones.Any(bone => bone == null))
            throw new InvalidOperationException("The pilot is missing bones required for grounding evidence.");
        skins = playback.subject.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Where(item => item.enabled && item.gameObject.activeInHierarchy).ToArray();
        if (skins.Length == 0) throw new InvalidOperationException("The pilot has no active skinned mesh.");
        meshes = new Mesh[skins.Length];
        bindVertices = new Vector3[skins.Length][];
        bindWeights = new BoneWeight[skins.Length][];
        bindPoses = new Matrix4x4[skins.Length][];
        skinBones = new Transform[skins.Length][];
        leftFootVertices = new bool[skins.Length][];
        rightFootVertices = new bool[skins.Length][];
        rightLegVertices = new bool[skins.Length][];
        if (captureHandProximity)
        {
            leftHandVertices = new bool[skins.Length][];
            rightHandVertices = new bool[skins.Length][];
        }
        for (int i = 0; i < skins.Length; i++)
        {
            meshes[i] = new Mesh();
            Mesh source = skins[i].sharedMesh;
            if (source == null)
                throw new InvalidOperationException("The grounding mesh is missing.");
            bindVertices[i] = source.vertices;
            bindWeights[i] = source.boneWeights;
            bindPoses[i] = source.bindposes;
            skinBones[i] = skins[i].bones;
            if (bindVertices[i].Length != bindWeights[i].Length ||
                bindPoses[i].Length != skinBones[i].Length)
                throw new InvalidOperationException("The grounding mesh has incomplete skinning data.");
            Debug.Log("KNEEL SUPPORT MESH: renderer=" + skins[i].name +
                ", mesh=" + source.name + ", vertices=" + source.vertexCount +
                ", readable=" + source.isReadable + ", asset=" + AssetDatabase.GetAssetPath(source) +
                ", root bone=" + HierarchyPath(skins[i].rootBone) +
                ", renderer path=" + HierarchyPath(skins[i].transform) +
                ", animator path=" + HierarchyPath(animator.transform) +
                ", subject path=" + HierarchyPath(playback.subject));
            for (int blend = 0; blend < source.blendShapeCount; blend++)
                if (Mathf.Abs(skins[i].GetBlendShapeWeight(blend)) > 0.0001f)
                    throw new InvalidOperationException("The diagnostic skinning check does not support active blend shapes.");
            leftFootVertices[i] = MotionPilotRecoveryRuntimeProbe.WeightedBoneVertexMask(skins[i], leftFoot);
            rightFootVertices[i] = MotionPilotRecoveryRuntimeProbe.WeightedBoneVertexMask(skins[i], rightFoot);
            rightLegVertices[i] = MotionPilotRecoveryRuntimeProbe.WeightedBoneVertexMask(skins[i], rightHip);
            if (captureHandProximity)
            {
                leftHandVertices[i] = MotionPilotRecoveryRuntimeProbe.WeightedBoneVertexMask(skins[i], witnessBones[1]);
                rightHandVertices[i] = MotionPilotRecoveryRuntimeProbe.WeightedBoneVertexMask(skins[i], witnessBones[2]);
            }
        }
        if (captureHandProximity &&
            (!leftHandVertices.Any(mask => mask.Any(selected => selected)) ||
             !rightHandVertices.Any(mask => mask.Any(selected => selected))))
            throw new InvalidOperationException("The hand proximity probe found an empty hand region.");
    }

    private static float[] MeasureGround()
    {
        float[] minimum = { float.PositiveInfinity, float.PositiveInfinity,
            float.PositiveInfinity, float.PositiveInfinity };
        for (int i = 0; i < skins.Length; i++)
        {
            skins[i].BakeMesh(meshes[i]);
            Vector3[] vertices = meshes[i].vertices;
            for (int j = 0; j < vertices.Length; j++)
            {
                Vector3 world = skins[i].transform.TransformPoint(vertices[j]);
                if (world.y < minimum[0])
                {
                    minimum[0] = world.y;
                    minimumSkin = i;
                    minimumVertex = j;
                    minimumWorld = world;
                }
                if (leftFootVertices[i][j]) minimum[1] = Mathf.Min(minimum[1], world.y);
                if (rightFootVertices[i][j]) minimum[2] = Mathf.Min(minimum[2], world.y);
                if (rightLegVertices[i][j] && (world - rightKnee.position).sqrMagnitude <= 0.12f * 0.12f)
                    minimum[3] = Mathf.Min(minimum[3], world.y);
            }
        }
        if (minimum.Any(value => float.IsNaN(value) || float.IsInfinity(value)))
            throw new InvalidOperationException("The grounding evidence has an empty or invalid region.");
        return minimum;
    }

    private static void PrepareWeaponEvidence()
    {
        Renderer[] renderers = rifle.GetComponentsInChildren<Renderer>(true)
            .Where(item => item.enabled && item.gameObject.activeInHierarchy).ToArray();
        if (renderers.Length == 0)
            throw new InvalidOperationException("The diagnostic rifle has no active renderer.");
        rifleMeshes = new Transform[renderers.Length];
        rifleVertices = new Vector3[renderers.Length][];
        if (captureHandProximity) rifleTriangles = new int[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshFilter filter = renderers[i].GetComponent<MeshFilter>();
            if (!(renderers[i] is MeshRenderer) || filter == null || filter.sharedMesh == null)
                throw new InvalidOperationException("The diagnostic rifle requires rigid meshes.");
            rifleMeshes[i] = filter.transform;
            using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh))
            using (var vertices = new Unity.Collections.NativeArray<Vector3>(
                data[0].vertexCount, Unity.Collections.Allocator.Temp))
            {
                data[0].GetVertices(vertices);
                rifleVertices[i] = vertices.ToArray();
                if (captureHandProximity)
                {
                    var triangles = new List<int>();
                    for (int submesh = 0; submesh < data[0].subMeshCount; submesh++)
                    {
                        var descriptor = data[0].GetSubMesh(submesh);
                        if (descriptor.topology != MeshTopology.Triangles || descriptor.indexCount % 3 != 0)
                            throw new InvalidOperationException("The hand proximity probe requires triangular weapon meshes.");
                        using (var indices = new Unity.Collections.NativeArray<int>(
                            descriptor.indexCount, Unity.Collections.Allocator.Temp))
                        {
                            data[0].GetIndices(indices, submesh);
                            triangles.AddRange(indices.ToArray());
                        }
                    }
                    rifleTriangles[i] = triangles.ToArray();
                    if (rifleTriangles[i].Length == 0)
                        throw new InvalidOperationException("The hand proximity probe found no weapon triangles.");
                }
            }
            if (rifleVertices[i].Length == 0)
                throw new InvalidOperationException("The diagnostic rifle mesh has no vertices.");
        }
    }

    private static void MeasureWeapon(out float minimum, out int belowGround,
        out float leftDistance, out float rightDistance)
    {
        minimum = float.PositiveInfinity;
        belowGround = 0;
        float leftSquared = float.PositiveInfinity;
        float rightSquared = float.PositiveInfinity;
        for (int i = 0; i < rifleMeshes.Length; i++)
        {
            Matrix4x4 world = rifleMeshes[i].localToWorldMatrix;
            foreach (Vector3 vertex in rifleVertices[i])
            {
                Vector3 point = world.MultiplyPoint3x4(vertex);
                minimum = Mathf.Min(minimum, point.y);
                if (point.y < 0f) belowGround++;
                leftSquared = Mathf.Min(leftSquared, (point - witnessBones[1].position).sqrMagnitude);
                rightSquared = Mathf.Min(rightSquared, (point - witnessBones[2].position).sqrMagnitude);
            }
        }
        if (float.IsNaN(minimum) || float.IsInfinity(minimum) ||
            float.IsNaN(leftSquared) || float.IsInfinity(leftSquared) ||
            float.IsNaN(rightSquared) || float.IsInfinity(rightSquared))
            throw new InvalidOperationException("The diagnostic weapon measurement is invalid.");
        leftDistance = Mathf.Sqrt(leftSquared);
        rightDistance = Mathf.Sqrt(rightSquared);
    }

    private static void CaptureHandProximity(bool shootingState)
    {
        bool sample = !handProximitySampleCaptured &&
            (handProximitySampleTime < 0f ? shootingState :
                action.IsActive && action.Elapsed >= handProximitySampleTime);
        var weaponPoints = new List<Vector3>();
        for (int i = 0; i < rifleMeshes.Length; i++)
        {
            Matrix4x4 world = rifleMeshes[i].localToWorldMatrix;
            foreach (Vector3 vertex in rifleVertices[i])
            {
                Vector3 point = world.MultiplyPoint3x4(vertex);
                weaponPoints.Add(point);
                if (sample) AppendHandProximityPoint("weapon", point);
            }
        }
        if (weaponPoints.Count == 0)
            throw new InvalidOperationException("The hand proximity probe found no weapon vertices.");

        float leftMinimum = float.PositiveInfinity;
        float rightMinimum = float.PositiveInfinity;
        int leftCount = 0, rightCount = 0, leftNear = 0, rightNear = 0;
        for (int skin = 0; skin < skins.Length; skin++)
        {
            Vector3[] vertices = meshes[skin].vertices;
            if (vertices.Length != leftHandVertices[skin].Length)
                throw new InvalidOperationException("The hand proximity mesh changed size.");
            Matrix4x4 world = skins[skin].transform.localToWorldMatrix;
            for (int vertex = 0; vertex < vertices.Length; vertex++)
            {
                bool left = leftHandVertices[skin][vertex];
                bool right = rightHandVertices[skin][vertex];
                if (!left && !right) continue;
                Vector3 point = world.MultiplyPoint3x4(vertices[vertex]);
                float nearest = float.PositiveInfinity;
                foreach (Vector3 weaponPoint in weaponPoints)
                    nearest = Mathf.Min(nearest, (point - weaponPoint).sqrMagnitude);
                if (float.IsNaN(nearest) || float.IsInfinity(nearest))
                    throw new InvalidOperationException("The hand proximity probe found an invalid distance.");
                if (left)
                {
                    leftCount++;
                    leftMinimum = Mathf.Min(leftMinimum, nearest);
                    if (nearest <= 0.02f * 0.02f) leftNear++;
                    if (sample) AppendHandProximityPoint("left", point);
                }
                if (right)
                {
                    rightCount++;
                    rightMinimum = Mathf.Min(rightMinimum, nearest);
                    if (nearest <= 0.02f * 0.02f) rightNear++;
                    if (sample) AppendHandProximityPoint("right", point);
                }
            }
        }
        if (leftCount == 0 || rightCount == 0)
            throw new InvalidOperationException("The hand proximity probe found an empty hand region.");
        if (sample) CaptureHandProximityMeshes();
        handProximityEvidence.AppendFormat(CultureInfo.InvariantCulture,
            "{0},{1:F5},{2:F5},{3},{4},{5},{6},{7},{8:F6},{9:F6},{10},{11}\n",
            frame, frame / (float)frameRate, action.Elapsed, action.SelectedVariant, action.IsActive,
            shootingState, leftCount, rightCount, Mathf.Sqrt(leftMinimum), Mathf.Sqrt(rightMinimum),
            leftNear, rightNear);
        if (sample) handProximitySampleCaptured = true;
    }

    private static void AppendHandProximityPoint(string region, Vector3 point)
    {
        handProximitySample.AppendFormat(CultureInfo.InvariantCulture,
            "{0},{1},{2:F9},{3:F9},{4:F9}\n", frame, region, point.x, point.y, point.z);
    }

    private static void CaptureHandProximityMeshes()
    {
        var left = new StringBuilder();
        var right = new StringBuilder();
        var weapon = new StringBuilder();
        var boneWeights = new StringBuilder("obj_vertex,skin,skin_vertex,bone0,weight0,bone1,weight1,bone2,weight2,bone3,weight3\n");
        var boneNames = new StringBuilder("skin,bone,name\n");
        var boneTransforms = new StringBuilder("skin,bone,parent,x,y,z,qx,qy,qz,qw,scale_x,scale_y,scale_z\n");
        var boneInfluences = new StringBuilder("obj_vertex,skin,bone,weight,x,y,z\n");
        int bodyOffset = 0;
        int weaponOffset = 0;
        for (int skin = 0; skin < skins.Length; skin++)
        {
            Vector3[] vertices = meshes[skin].vertices;
            Matrix4x4 world = skins[skin].transform.localToWorldMatrix;
            for (int bone = 0; bone < skinBones[skin].Length; bone++)
            {
                if (skinBones[skin][bone] == null)
                    throw new InvalidOperationException("The hand proximity snapshot has a missing skin bone.");
                boneNames.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},\"{2}\"\n", skin, bone,
                    skinBones[skin][bone].name.Replace("\"", "\"\""));
                Transform joint = skinBones[skin][bone];
                Vector3 position = joint.position;
                Quaternion rotation = joint.rotation;
                Vector3 scale = joint.lossyScale;
                boneTransforms.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3:F9},{4:F9},{5:F9},{6:F9},{7:F9},{8:F9},{9:F9},{10:F9},{11:F9},{12:F9}\n",
                    skin, bone, Array.IndexOf(skinBones[skin], joint.parent),
                    position.x, position.y, position.z, rotation.x, rotation.y, rotation.z, rotation.w,
                    scale.x, scale.y, scale.z);
            }
            for (int vertex = 0; vertex < vertices.Length; vertex++)
            {
                AppendObjVertex(left, world.MultiplyPoint3x4(vertices[vertex]));
                AppendObjVertex(right, world.MultiplyPoint3x4(vertices[vertex]));
                if (!leftHandVertices[skin][vertex] && !rightHandVertices[skin][vertex]) continue;
                BoneWeight weight = bindWeights[skin][vertex];
                boneWeights.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4:F9},{5},{6:F9},{7},{8:F9},{9},{10:F9}\n",
                    bodyOffset + vertex + 1, skin, vertex,
                    weight.boneIndex0, weight.weight0, weight.boneIndex1, weight.weight1,
                    weight.boneIndex2, weight.weight2, weight.boneIndex3, weight.weight3);
                AppendBoneInfluence(boneInfluences, bodyOffset + vertex + 1, skin, vertex,
                    weight.boneIndex0, weight.weight0);
                AppendBoneInfluence(boneInfluences, bodyOffset + vertex + 1, skin, vertex,
                    weight.boneIndex1, weight.weight1);
                AppendBoneInfluence(boneInfluences, bodyOffset + vertex + 1, skin, vertex,
                    weight.boneIndex2, weight.weight2);
                AppendBoneInfluence(boneInfluences, bodyOffset + vertex + 1, skin, vertex,
                    weight.boneIndex3, weight.weight3);
            }
            int[] triangles = meshes[skin].triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (leftHandVertices[skin][a] && leftHandVertices[skin][b] && leftHandVertices[skin][c])
                    AppendObjFace(left, bodyOffset, a, b, c);
                if (rightHandVertices[skin][a] && rightHandVertices[skin][b] && rightHandVertices[skin][c])
                    AppendObjFace(right, bodyOffset, a, b, c);
            }
            bodyOffset += vertices.Length;
        }
        for (int mesh = 0; mesh < rifleMeshes.Length; mesh++)
        {
            Matrix4x4 world = rifleMeshes[mesh].localToWorldMatrix;
            foreach (Vector3 vertex in rifleVertices[mesh])
                AppendObjVertex(weapon, world.MultiplyPoint3x4(vertex));
            int[] triangles = rifleTriangles[mesh];
            for (int i = 0; i < triangles.Length; i += 3)
                AppendObjFace(weapon, weaponOffset, triangles[i], triangles[i + 1], triangles[i + 2]);
            weaponOffset += rifleVertices[mesh].Length;
        }
        string directory = AttemptDirectory();
        File.WriteAllText(Path.Combine(directory, "hand-left-sample.obj"), left.ToString());
        File.WriteAllText(Path.Combine(directory, "hand-right-sample.obj"), right.ToString());
        File.WriteAllText(Path.Combine(directory, "rifle-sample.obj"), weapon.ToString());
        File.WriteAllText(Path.Combine(directory, "hand-bone-weights.csv"), boneWeights.ToString());
        File.WriteAllText(Path.Combine(directory, "hand-bone-names.csv"), boneNames.ToString());
        File.WriteAllText(Path.Combine(directory, "hand-bone-transforms.csv"), boneTransforms.ToString());
        File.WriteAllText(Path.Combine(directory, "hand-bone-influences.csv"), boneInfluences.ToString());
    }

    private static void AppendBoneInfluence(StringBuilder result, int objVertex, int skin, int vertex,
        int bone, float weight)
    {
        if (weight <= 0f) return;
        if (bone < 0 || bone >= skinBones[skin].Length)
            throw new InvalidOperationException("The hand proximity snapshot has an invalid weighted bone.");
        Vector3 position = (skinBones[skin][bone].localToWorldMatrix * bindPoses[skin][bone])
            .MultiplyPoint3x4(bindVertices[skin][vertex]);
        result.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F9},{4:F9},{5:F9},{6:F9}\n",
            objVertex, skin, bone, weight, position.x, position.y, position.z);
    }

    private static void AppendObjVertex(StringBuilder result, Vector3 point)
    {
        result.AppendFormat(CultureInfo.InvariantCulture, "v {0:F9} {1:F9} {2:F9}\n",
            point.x, point.y, point.z);
    }

    private static void AppendObjFace(StringBuilder result, int offset, int a, int b, int c)
    {
        result.AppendFormat(CultureInfo.InvariantCulture, "f {0} {1} {2}\n",
            offset + a + 1, offset + b + 1, offset + c + 1);
    }

    private static Vector3 SkinVertex(int skin, int vertex)
    {
        BoneWeight weight = bindWeights[skin][vertex];
        Vector3 position = bindVertices[skin][vertex];
        Transform[] bones = skinBones[skin];
        Vector3 world = Vector3.zero;
        world += WeightedVertex(position, bones, bindPoses[skin], weight.boneIndex0, weight.weight0);
        world += WeightedVertex(position, bones, bindPoses[skin], weight.boneIndex1, weight.weight1);
        world += WeightedVertex(position, bones, bindPoses[skin], weight.boneIndex2, weight.weight2);
        world += WeightedVertex(position, bones, bindPoses[skin], weight.boneIndex3, weight.weight3);
        return world;
    }

    private static void PrepareSupportVertices(string directory)
    {
        supportVertices = new SupportVertex[2][];
        for (int variant = 0; variant < 2; variant++)
        {
            string path = Path.Combine(directory, variant == 0 ? "original-walk" : "agile-run", "evidence.csv");
            string[] lines = File.ReadAllLines(path);
            if (lines.Length < 2) throw new InvalidOperationException("The support evidence is empty: " + path);
            string[] header = lines[0].Split(',');
            int variantColumn = Array.IndexOf(header, "variant");
            int activeColumn = Array.IndexOf(header, "active");
            int skinColumn = Array.IndexOf(header, "minimum_skin");
            int vertexColumn = Array.IndexOf(header, "minimum_vertex");
            if (variantColumn < 0 || activeColumn < 0 || skinColumn < 0 || vertexColumn < 0)
                throw new InvalidOperationException("The support evidence is missing required columns: " + path);
            var selected = new List<SupportVertex>();
            var seen = new HashSet<string>();
            for (int row = 1; row < lines.Length; row++)
            {
                string[] cells = lines[row].Split(',');
                if (cells.Length != header.Length)
                    throw new InvalidOperationException("The support evidence row has an unexpected shape.");
                if (cells[activeColumn] != bool.TrueString) continue;
                int rowVariant = int.Parse(cells[variantColumn], CultureInfo.InvariantCulture);
                int skin = int.Parse(cells[skinColumn], CultureInfo.InvariantCulture);
                int vertex = int.Parse(cells[vertexColumn], CultureInfo.InvariantCulture);
                if (rowVariant != variant || skin < 0 || skin >= skins.Length ||
                    vertex < 0 || vertex >= bindVertices[skin].Length)
                    throw new InvalidOperationException("The support evidence refers to an invalid vertex.");
                if (seen.Add(skin + ":" + vertex))
                    selected.Add(new SupportVertex { skin = skin, vertex = vertex });
            }
            if (selected.Count == 0)
                throw new InvalidOperationException("The support evidence contains no active vertices: " + path);
            supportVertices[variant] = selected.ToArray();
        }
    }

    private static Vector3 WeightedVertex(Vector3 vertex, Transform[] bones, Matrix4x4[] poses,
        int index, float weight)
    {
        if (weight <= 0f) return Vector3.zero;
        if (index < 0 || index >= bones.Length || bones[index] == null)
            throw new InvalidOperationException("The diagnostic skinning vertex references a missing bone.");
        return (bones[index].localToWorldMatrix * poses[index]).MultiplyPoint3x4(vertex) * weight;
    }

    private static string HierarchyPath(Transform value)
    {
        if (value == null) return "<none>";
        var names = new List<string>();
        while (value != null)
        {
            names.Add(value.name);
            value = value.parent;
        }
        names.Reverse();
        return string.Join(" > ", names);
    }

    private static void CaptureFrame(Camera camera, string view)
    {
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        pixels.Apply();
        RenderTexture.active = null;
        camera.targetTexture = null;
        File.WriteAllBytes(Path.Combine(AttemptDirectory(), view,
            ((frame - imagePhase) / imageStride).ToString("D4") + ".png"),
            pixels.EncodeToPNG());
    }

    private static void RenderFrame(Camera camera)
    {
        if (target == null) return;
        camera.targetTexture = target;
        try { camera.Render(); }
        finally { camera.targetTexture = null; }
    }

    private static void Fail(Exception exception)
    {
        Debug.LogException(exception);
        EditorApplication.Exit(1);
    }
}
