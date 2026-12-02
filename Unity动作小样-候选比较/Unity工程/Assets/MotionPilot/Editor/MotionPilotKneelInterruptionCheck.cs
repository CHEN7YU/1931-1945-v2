using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MotionPilotKneelInterruptionCheck
{
    private static double deadline;

    static MotionPilotKneelInterruptionCheck()
    {
        if (Environment.GetEnvironmentVariable("MOTION_KNEEL_INTERRUPTION_CHECK") != "1") return;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        deadline = EditorApplication.timeSinceStartup + 90;
        EditorApplication.update += Watchdog;
    }

    public static void Run()
    {
        try
        {
            if (Environment.GetEnvironmentVariable("MOTION_KNEEL_INTERRUPTION_CHECK") != "1")
                throw new InvalidOperationException("Set MOTION_KNEEL_INTERRUPTION_CHECK to 1.");
            EditorSceneManager.OpenScene("Assets/MotionPilot/MotionPilot.unity", OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private static void Watchdog()
    {
        if (EditorApplication.timeSinceStartup >= deadline)
            Fail(new TimeoutException("The headless interruption check did not complete."));
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        MotionPilotPlayback playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
        if (playback == null)
        {
            Fail(new InvalidOperationException("The playable pilot is missing."));
            return;
        }
        playback.gameObject.AddComponent<Runner>();
    }

    [DefaultExecutionOrder(1000)]
    private sealed class Runner : MonoBehaviour
    {
        private MotionPilotKneelAction action;
        private Animator animator;
        private KevinIglesias.SpineProxy proxy;
        private bool proxyWasEnabled;
        private int stage;

        private void Start()
        {
            try
            {
                MotionPilotPlayback playback = GetComponent<MotionPilotPlayback>();
                action = playback.kneelAction;
                animator = action.animator;
                proxy = playback.subject.GetComponentsInChildren<KevinIglesias.SpineProxy>(true).Single();
                proxyWasEnabled = proxy.enabled;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Time.captureFramerate = 30;
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private void LateUpdate()
        {
            try
            {
                if (stage == 0)
                {
                    StartAgile();
                    action.Advance(1f);
                    Require(action.FirePending, "The shot was not queued.");
                    action.enabled = false;
                    Require(!action.IsActive && !action.FirePending && !action.AimEnabled,
                        "Disabling the action left kneel state active.");
                    Require(proxy.enabled == proxyWasEnabled, "The initial spine proxy state was not restored.");
                    CheckAnimator();
                    action.enabled = true;
                    proxy.enabled = false;
                    StartAgile();
                    action.Advance(1f);
                    Require(action.FirePending, "The second shot was not queued.");
                    animator.enabled = false;
                    action.enabled = false;
                    Require(!action.IsActive && !action.FirePending && !proxy.enabled,
                        "Interrupting an inactive animator did not restore the proxy and clear the action.");
                    action.enabled = true;
                    Require(!action.TryStartRandom(), "Kneeling restarted before deferred cleanup.");
                    animator.enabled = true;
                    stage = 1;
                    return;
                }

                CheckAnimator();
                Require(!proxy.enabled, "The originally disabled spine proxy was changed.");
                Require(action.TryStartRandom(), "Kneeling did not restart after cleanup.");
                action.enabled = false;
                proxy.enabled = proxyWasEnabled;
                Time.captureFramerate = 0;
                Debug.Log("KNEEL INTERRUPTION CHECK: active and deferred cleanup verified.");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private void StartAgile()
        {
            FieldInfo random = typeof(MotionPilotKneelAction).GetField("random",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (random == null) throw new InvalidOperationException("The diagnostic random selector is missing.");
            random.SetValue(action, new System.Random(2));
            Require(action.TryStartRandom() && action.SelectedVariant == 1, "Could not start the agile kneel.");
        }

        private void CheckAnimator()
        {
            Require(!animator.GetBool("MotionPilotAim"), "The aim parameter was not cleared.");
            Require(Mathf.Abs(animator.GetFloat("MotionPilotKneelSpeed") - 1f) < 0.0001f,
                "The kneel speed was not restored.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }

    private static void Fail(Exception exception)
    {
        Debug.LogException(exception);
        EditorApplication.Exit(1);
    }
}
