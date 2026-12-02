using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MotionPilotKneelSequenceCheck
{
    private static double deadline;

    static MotionPilotKneelSequenceCheck()
    {
        if (Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_CHECK") != "1") return;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        deadline = EditorApplication.timeSinceStartup +
            (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_IMAGES")) ? 180d : 600d);
        EditorApplication.update += Watchdog;
    }

    public static void Run()
    {
        try
        {
            if (Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_CHECK") != "1")
                throw new InvalidOperationException("Set MOTION_KNEEL_SEQUENCE_CHECK to 1.");
            string path = Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_EVIDENCE");
            if (string.IsNullOrEmpty(path) || File.Exists(path))
                throw new InvalidOperationException("Set MOTION_KNEEL_SEQUENCE_EVIDENCE to a new file.");
            EditorSceneManager.OpenScene("Assets/MotionPilot/MotionPilot.unity", OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }
        catch (Exception exception) { Fail(exception); }
    }

    private static void Watchdog()
    {
        if (EditorApplication.timeSinceStartup >= deadline)
            Fail(new TimeoutException("The kneel sequence check timed out."));
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        MotionPilotPlayback playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
        if (playback == null)
        {
            Fail(new InvalidOperationException("The saved playable pilot is missing."));
            return;
        }
        playback.gameObject.AddComponent<Runner>();
    }

    [DefaultExecutionOrder(11000)]
    private sealed class Runner : MonoBehaviour
    {
        private enum Phase { Settle, StartRequested, Active, Interrupted, Moving, MoveRequest, Finish }
        private MotionPilotPlayback playback;
        private MotionPilotKneelAction action;
        private Animator animator;
        private StreamWriter evidence;
        private System.Random expected;
        private string captureDirectory;
        private RenderTexture renderTarget;
        private Texture2D pixels;
        private Phase phase;
        private int rate, seed, rounds, round, variant, entries, combatLayer, frame, phaseFrames;
        private bool shooting, requestedDuringAction, heldMovement;
        private int lockedMovementFrames;
        private Vector3 actionStart, movementStart;
        private int seenVariants;
        private bool interruptFirst, interruptQueued, interrupted, originalProxyEnabled;
        private KevinIglesias.SpineProxy spineProxy;
        private Transform rig;
        private Vector3 rigStart;
        private float originalAnimatorSpeed;

        private void Start()
        {
            try
            {
                if (!int.TryParse(Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_RATE"),
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out rate) ||
                    rate < 10 || rate > 240)
                    throw new InvalidOperationException("The sequence rate must be between 10 and 240.");
                string seedValue = Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_SEED");
                string roundsValue = Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_ROUNDS");
                seed = 2;
                rounds = 4;
                if (!string.IsNullOrEmpty(seedValue) &&
                    !int.TryParse(seedValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
                    throw new InvalidOperationException("The sequence seed must be an integer.");
                if (!string.IsNullOrEmpty(roundsValue) &&
                    (!int.TryParse(roundsValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out rounds) ||
                     rounds < 4 || rounds > 32))
                    throw new InvalidOperationException("The sequence must have between 4 and 32 rounds.");
                string interrupt = Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_INTERRUPT");
                if (!string.IsNullOrEmpty(interrupt) && interrupt != "0" &&
                    interrupt != "1" && interrupt != "queued")
                    throw new InvalidOperationException("The interruption option must be 0, 1 or queued.");
                interruptFirst = interrupt == "1" || interrupt == "queued";
                interruptQueued = interrupt == "queued";
                playback = GetComponent<MotionPilotPlayback>();
                action = playback.kneelAction;
                if (action == null)
                    throw new InvalidOperationException("The playable kneel action is missing.");
                animator = action.animator;
                if (animator == null)
                    throw new InvalidOperationException("The playable kneel references are missing.");
                originalAnimatorSpeed = animator.speed;
                if (interruptQueued && originalAnimatorSpeed <= 0f)
                    throw new InvalidOperationException("The queued-shot fixture needs a running animator.");
                MotionPilotKneelGrounding grounding = animator.GetComponent<MotionPilotKneelGrounding>();
                if (grounding == null || !grounding.enabled || grounding.action != action)
                    throw new InvalidOperationException("The saved playable grounding is not enabled.");
                rig = grounding.rig;
                KevinIglesias.SpineProxy[] proxies =
                    playback.subject.GetComponentsInChildren<KevinIglesias.SpineProxy>(true);
                if (rig == null || proxies.Length != 1)
                    throw new InvalidOperationException("The playable rig or spine proxy is missing.");
                rigStart = rig.localPosition;
                spineProxy = proxies[0];
                originalProxyEnabled = spineProxy.enabled;
                combatLayer = animator.GetLayerIndex("Motion Pilot Combat");
                if (combatLayer < 0) throw new InvalidOperationException("The combat layer is missing.");
                FieldInfo random = typeof(MotionPilotKneelAction).GetField("random",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (random == null) throw new InvalidOperationException("The random selector is missing.");
                random.SetValue(action, new System.Random(seed));
                expected = new System.Random(seed);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Time.captureFramerate = rate;
                playback.SetReviewInput(0, 0, false, false, false, false);
                evidence = new StreamWriter(new FileStream(
                    Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_EVIDENCE"),
                    FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
                evidence.WriteLine("frame,time,round,phase,active,variant,action_elapsed,shot_entries,movement,speed,root_x,root_y,root_z,combat_state,combat_next,combat_transition,fire_pending");
                captureDirectory = Environment.GetEnvironmentVariable("MOTION_KNEEL_SEQUENCE_IMAGES");
                if (!string.IsNullOrEmpty(captureDirectory))
                {
                    if (rate != 30 || Directory.Exists(captureDirectory) ||
                        SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                        throw new InvalidOperationException("Image capture needs a new directory and 30 Hz graphics.");
                    Directory.CreateDirectory(Path.Combine(captureDirectory, "front"));
                    Directory.CreateDirectory(Path.Combine(captureDirectory, "side"));
                    renderTarget = new RenderTexture(560, 480, 24);
                    pixels = new Texture2D(560, 480, TextureFormat.RGB24, false);
                    playback.frontCamera.enabled = false;
                    playback.sideCamera.enabled = false;
                    playback.frontCamera.rect = new Rect(0f, 0f, 1f, 1f);
                    playback.sideCamera.rect = new Rect(0f, 0f, 1f, 1f);
                    playback.frontCamera.aspect = 560f / 480f;
                    playback.sideCamera.aspect = 560f / 480f;
                }
            }
            catch (Exception exception) { Fail(exception); }
        }

        private void LateUpdate()
        {
            if (evidence == null) return;
            try
            {
                AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(combatLayer);
                bool transitioning = animator.IsInTransition(combatLayer);
                AnimatorStateInfo next = transitioning ? animator.GetNextAnimatorStateInfo(combatLayer) : current;
                int shootingHash = Animator.StringToHash("Shooting");
                bool nowShooting = current.shortNameHash == shootingHash || next.shortNameHash == shootingHash;
                if (nowShooting && !shooting)
                {
                    Require(phase == Phase.Active, "A shooting state began outside a kneel.");
                    entries++;
                }
                shooting = nowShooting;
                Vector3 position = playback.subject.position;
                evidence.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1:F5},{2},{3},{4},{5},{6:F5},{7},{8},{9:F5},{10:F5},{11:F5},{12:F5},{13},{14},{15},{16}",
                    frame, (double)frame / rate, round, phase, action.IsActive, action.SelectedVariant,
                    action.Elapsed, entries, playback.CurrentMovement, playback.CurrentSpeed,
                    position.x, position.y, position.z, current.shortNameHash, next.shortNameHash,
                    transitioning, action.FirePending));
                if (renderTarget != null && frame % 2 == 0)
                {
                    Capture(playback.sideCamera, "side");
                    Capture(playback.frontCamera, "front");
                }
                frame++;

                switch (phase)
                {
                    case Phase.Settle:
                        Require(!action.IsActive, "An unexpected kneel began while settling.");
                        if (++phaseFrames < rate || playback.CombatStatus != "持枪" || nowShooting) break;
                        if (round == rounds)
                        {
                            Require(seenVariants == 3, "The repeated sequence did not exercise both variants.");
                            Require(!interruptFirst || interrupted, "The interruption was not exercised.");
                            phase = Phase.Finish;
                            break;
                        }
                        variant = expected.Next(2);
                        playback.RequestReviewKneel();
                        phase = Phase.StartRequested;
                        phaseFrames = 0;
                        break;

                    case Phase.StartRequested:
                        Require(action.IsActive && action.SelectedVariant == variant,
                            "The requested action did not choose the next seeded variant.");
                        seenVariants |= 1 << variant;
                        actionStart = position;
                        entries = 0;
                        requestedDuringAction = false;
                        heldMovement = false;
                        lockedMovementFrames = 0;
                        if (interruptQueued && !interrupted)
                            animator.speed = 0f;
                        phase = Phase.Active;
                        break;

                    case Phase.Active:
                        Require(action.SelectedVariant == variant, "The selected variant changed during the action.");
                        if (action.IsActive)
                        {
                            Require(Vector3.Distance(position, actionStart) < 0.0001f,
                                "The root moved during the kneel.");
                            bool interruptNow = interruptQueued ? action.FirePending : action.Elapsed >= 0.3f;
                            if (interruptFirst && !interrupted && interruptNow)
                            {
                                Require(entries == 0 && action.FirePending == interruptQueued,
                                    "The interruption did not reach the intended pending-shot state.");
                                action.enabled = false;
                                Require(!action.IsActive && !action.AimEnabled && !action.FirePending &&
                                    spineProxy.enabled == originalProxyEnabled,
                                    "Interruption did not clear the action or restore the spine proxy.");
                                animator.speed = originalAnimatorSpeed;
                                interrupted = true;
                                phase = Phase.Interrupted;
                                break;
                            }
                            if (heldMovement)
                            {
                                Require(playback.CurrentMovement == MotionPilotMovement.Idle &&
                                    Math.Abs(playback.CurrentSpeed) < 0.0001f,
                                    "Movement was not locked while the kneel was active.");
                                lockedMovementFrames++;
                            }
                            if (!requestedDuringAction && action.Elapsed >= 0.3f)
                            {
                                playback.RequestReviewKneel();
                                requestedDuringAction = true;
                            }
                            if (entries == 1 && action.Elapsed >= 3f)
                            {
                                playback.SetReviewInput(1, 0, round % 2 == 1, false, false, false);
                                heldMovement = true;
                            }
                            break;
                        }
                        Require(requestedDuringAction && lockedMovementFrames > 0 &&
                            entries == 1 && !action.FirePending,
                            "A completed kneel missed the locked input or did not consume exactly one shot.");
                        movementStart = position;
                        playback.SetReviewInput(1, 0, round % 2 == 1, false, false, false);
                        phase = Phase.Moving;
                        phaseFrames = 0;
                        break;

                    case Phase.Interrupted:
                        Require(!action.IsActive && !action.FirePending && entries == 0 &&
                            Vector3.Distance(rig.localPosition, rigStart) < 0.0001f &&
                            !animator.GetBool("MotionPilotAim") &&
                            Mathf.Abs(animator.GetFloat("MotionPilotKneelSpeed") - 1f) < 0.0001f,
                            "Interrupted action cleanup did not restore the rig or animator.");
                        action.enabled = true;
                        movementStart = position;
                        playback.SetReviewInput(1, 0, round % 2 == 1, false, false, false);
                        phase = Phase.Moving;
                        phaseFrames = 0;
                        break;

                    case Phase.Moving:
                        Require(!action.IsActive, "The active-action request restarted the kneel.");
                        MotionPilotMovement wanted = round % 2 == 0 ?
                            MotionPilotMovement.ForwardWalk : MotionPilotMovement.ForwardRun;
                        if (++phaseFrames < rate / 3) break;
                        Require(playback.CurrentMovement == wanted &&
                            Vector3.Distance(position, movementStart) > 0.05f,
                            "The requested locomotion exit did not move.");
                        playback.RequestReviewKneel();
                        phase = Phase.MoveRequest;
                        break;

                    case Phase.MoveRequest:
                        Require(!action.IsActive && action.SelectedVariant == variant,
                            "A moving kneel request was not rejected.");
                        playback.SetReviewInput(0, 0, false, false, false, false);
                        round++;
                        phaseFrames = 0;
                        phase = Phase.Settle;
                        break;

                    case Phase.Finish:
                        evidence.Dispose();
                        evidence = null;
                        Time.captureFramerate = 0;
                        Debug.LogFormat("KNEEL SEQUENCE PASS: {0} requests, seed {1}, both variants, " +
                            "one shooting entry per completed action, interruption={2}, walk/run exits " +
                            "and rejected active/moving requests at {3} Hz.", rounds, seed, interrupted, rate);
                        EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception exception) { Fail(exception); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private void Capture(Camera camera, string view)
        {
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = renderTarget;
                camera.Render();
                RenderTexture.active = renderTarget;
                pixels.ReadPixels(new Rect(0, 0, 560, 480), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(captureDirectory, view,
                    (frame / 2).ToString("D4") + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
            }
        }

        private void OnDestroy()
        {
            if (evidence != null) evidence.Dispose();
            if (renderTarget != null) Destroy(renderTarget);
            if (pixels != null) Destroy(pixels);
        }
    }

    private static void Fail(Exception exception)
    {
        Debug.LogException(exception);
        EditorApplication.Exit(1);
    }
}
