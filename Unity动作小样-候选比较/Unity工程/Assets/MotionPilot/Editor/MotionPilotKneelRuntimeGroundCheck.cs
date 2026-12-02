using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MotionPilotKneelRuntimeGroundCheck
{
    private static double deadline;
    private static bool sawExpectedRejection;

    static MotionPilotKneelRuntimeGroundCheck()
    {
        if (Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_GROUND_CHECK") != "1") return;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        deadline = EditorApplication.timeSinceStartup + 90;
        EditorApplication.update += Watchdog;
        Application.logMessageReceived += ObserveRejection;
    }

    public static void Run()
    {
        try
        {
            if (Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_GROUND_CHECK") != "1")
                throw new InvalidOperationException("Set MOTION_KNEEL_RUNTIME_GROUND_CHECK to 1.");
            string path = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_GROUND_EVIDENCE");
            if (string.IsNullOrEmpty(path) || File.Exists(path))
                throw new InvalidOperationException("Set MOTION_KNEEL_RUNTIME_GROUND_EVIDENCE to a new file.");
            EditorSceneManager.OpenScene("Assets/MotionPilot/MotionPilot.unity", OpenSceneMode.Single);
            string reject = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_REJECT");
            if (reject == "slope")
                GameObject.Find("Ground").transform.rotation = Quaternion.Euler(10f, 0f, 0f);
            else if (reject == "rig-collider")
            {
                var obstacle = new GameObject("Diagnostic rig collider");
                obstacle.transform.SetParent(UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>()
                    .authorDemo.animator.transform.Find("Rig"), false);
                obstacle.AddComponent<BoxCollider>();
            }

            else if (!string.IsNullOrEmpty(reject))
                throw new InvalidOperationException("Unsupported kneel rejection case: " + reject);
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
            Fail(new TimeoutException("The runtime ground check did not complete."));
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
        bool resetElapsed = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_RESET_FIRST_ELAPSED") == "1";
        bool primeAnimator = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_PRIME_ANIMATOR") == "1";
        bool primeShot = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_PRIME_SHOT") == "1";
        bool reference30 = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_REFERENCE_30") == "1";
        string startTimingSetting = Environment.GetEnvironmentVariable("MOTION_KNEEL_START_TIMING_PROBE");
        if (!string.IsNullOrEmpty(startTimingSetting) && startTimingSetting != "0" && startTimingSetting != "1")
        {
            Fail(new InvalidOperationException("The start timing diagnostic setting must be 0 or 1."));
            return;
        }
        bool startTiming = startTimingSetting == "1";
        string referenceStartSetting = Environment.GetEnvironmentVariable("MOTION_KNEEL_REFERENCE_START_PROBE");
        if (!string.IsNullOrEmpty(referenceStartSetting) &&
            referenceStartSetting != "0" && referenceStartSetting != "1")
        {
            Fail(new InvalidOperationException("The reference start diagnostic setting must be 0 or 1."));
            return;
        }
        bool referenceStart = referenceStartSetting == "1";
        if (referenceStart)
        {
            if (Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_USE_INPUT") != "1" ||
                startTiming || resetElapsed || primeAnimator || primeShot || reference30)
            {
                Fail(new InvalidOperationException("The reference start diagnostic requires review input without other timing probes."));
                return;
            }
            playback.gameObject.AddComponent<ReferenceStartProbe>();
        }
        if (startTiming)
        {
            if (Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_USE_INPUT") != "1" ||
                resetElapsed || primeAnimator || primeShot || reference30)
            {
                Fail(new InvalidOperationException("The start timing diagnostic requires review input without other timing probes."));
                return;
            }
            playback.gameObject.AddComponent<StartTimingProbe>();
        }
        if (reference30 && (resetElapsed || primeAnimator || primeShot))
        {
            Fail(new InvalidOperationException("The 30 Hz reference cannot be combined with other timing probes."));
            return;
        }
        if (primeShot && !primeAnimator)
        {
            Fail(new InvalidOperationException("The shot diagnostic also requires the initial animator diagnostic."));
            return;
        }
        if (resetElapsed || primeAnimator || reference30)
        {
            if (Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_USE_INPUT") != "1" ||
                (resetElapsed && primeAnimator))
            {
                Fail(new InvalidOperationException("Choose one first-frame diagnostic with review input."));
                return;
            }
            if (resetElapsed) playback.gameObject.AddComponent<FirstFrameElapsedProbe>();
            else if (primeAnimator) playback.gameObject.AddComponent<FirstFrameAnimatorProbe>();
            else playback.gameObject.AddComponent<Reference30Probe>();
        }
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_REJECT")))
            playback.gameObject.AddComponent<Runner>();
        else
            playback.gameObject.AddComponent<RejectionRunner>();
    }

    [DefaultExecutionOrder(-90)]
    internal sealed class Reference30Probe : MonoBehaviour
    {
        private MotionPilotKneelAction action;
        private FieldInfo fireScheduled;
        private FieldInfo shotTime;
        private MethodInfo sourceTime;
        private bool shotForwarded;

        private void Start()
        {
            action = GetComponent<MotionPilotPlayback>().kneelAction;
            fireScheduled = typeof(MotionPilotKneelAction).GetField("fireScheduled",
                BindingFlags.Instance | BindingFlags.NonPublic);
            shotTime = typeof(MotionPilotKneelAction).GetField("shotTime",
                BindingFlags.Instance | BindingFlags.NonPublic);
            sourceTime = typeof(MotionPilotKneelAction).GetMethod("SourceTime",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (action == null || action.animator == null || fireScheduled == null ||
                shotTime == null || sourceTime == null)
            {
                enabled = false;
                Fail(new InvalidOperationException("The 30 Hz diagnostic timing sources are missing."));
            }
        }

        private void Update()
        {
            if (!action.IsActive)
            {
                shotForwarded = false;
                return;
            }
            float delta = Time.deltaTime;
            float now = action.Elapsed;
            if (!shotForwarded && (bool)fireScheduled.GetValue(action) && !action.FirePending)
            {
                action.animator.ResetTrigger("MotionPilotFire");
                float referenceShot = Mathf.Ceil((float)(double)shotTime.GetValue(action) * 30f - 0.00001f) / 30f;
                if (now + 0.000001f >= referenceShot)
                {
                    action.animator.SetTrigger("MotionPilotFire");
                    shotForwarded = true;
                }
            }
            if (delta <= 0f) return;
            float initialAdvance = (float)sourceTime.Invoke(action, new object[] { 1f / 30f });
            float sourceBefore = Mathf.Max(0f,
                (float)sourceTime.Invoke(action, new object[] { Mathf.Max(0f, now - delta) }) - initialAdvance);
            float sourceAfter = Mathf.Max(0f,
                (float)sourceTime.Invoke(action, new object[] { now }) - initialAdvance);
            action.animator.SetFloat("MotionPilotKneelSpeed", Mathf.Max(0f, (sourceAfter - sourceBefore) / delta));
            action.animator.SetBool("MotionPilotAim", now + 0.000001f >= 1f / 30f);
        }
    }

    [DefaultExecutionOrder(-75)]
    internal sealed class ReferenceStartProbe : MonoBehaviour
    {
        private const float ReferenceDelay = 1f / 30f;
        private MotionPilotKneelAction action;
        private MethodInfo sourceTime;
        private int movementLayer;
        private int combatLayer;
        private bool aimStarted;
        private bool wasActive;

        private void Start()
        {
            try
            {
                action = GetComponent<MotionPilotPlayback>().kneelAction;
                sourceTime = typeof(MotionPilotKneelAction).GetMethod("SourceTime",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (action == null || action.animator == null || sourceTime == null)
                    throw new InvalidOperationException("The reference start diagnostic is missing timing sources.");
                movementLayer = action.animator.GetLayerIndex("Movement");
                combatLayer = action.animator.GetLayerIndex("Motion Pilot Combat");
                if (movementLayer < 0 || combatLayer < 0)
                    throw new InvalidOperationException("The reference start diagnostic is missing animator layers.");
            }
            catch (Exception exception)
            {
                enabled = false;
                Fail(exception);
            }
        }

        private void Update()
        {
            if (!action.IsActive)
            {
                aimStarted = false;
                wasActive = false;
                return;
            }
            float delta = Time.deltaTime;
            float now = action.Elapsed;
            float after = 0f;
            float speed = 0f;
            if (delta > 0f)
            {
                float initial = (float)sourceTime.Invoke(action, new object[] { ReferenceDelay });
                float before = Mathf.Max(0f,
                    (float)sourceTime.Invoke(action, new object[] { Mathf.Max(0f, now - delta) }) - initial);
                after = Mathf.Max(0f,
                    (float)sourceTime.Invoke(action, new object[] { now }) - initial);
                speed = Mathf.Max(0f, (after - before) / delta);
                action.animator.SetFloat("MotionPilotKneelSpeed", speed);
            }
            if (!wasActive)
            {
                string state = action.SelectedVariant == 0
                    ? "Movement.MotionPilotKneelOriginal" : "Movement.MotionPilotKneelAgile";
                action.animator.CrossFadeInFixedTime(state, 0.1f, movementLayer, speed > 0f ? after / speed : 0f);
            }
            wasActive = true;
            if (!aimStarted && now > ReferenceDelay + 0.000001f)
            {
                float overshoot = now - ReferenceDelay - delta;
                action.animator.SetBool("MotionPilotAim", true);
                action.animator.CrossFadeInFixedTime("Motion Pilot Combat.Aiming", 0.1f, combatLayer,
                    Mathf.Max(0f, now - ReferenceDelay), Mathf.Clamp(overshoot / 0.1f, -1f, 1f));
                aimStarted = true;
            }
            else if (!aimStarted) action.animator.SetBool("MotionPilotAim", false);
        }
    }

    [DefaultExecutionOrder(-75)]
    internal sealed class StartTimingProbe : MonoBehaviour
    {
        private MotionPilotKneelAction action;
        private int movementLayer;
        private int combatLayer;
        private bool wasActive;

        private void Start()
        {
            try
            {
                action = GetComponent<MotionPilotPlayback>().kneelAction;
                if (action == null || action.animator == null)
                    throw new InvalidOperationException("The start timing diagnostic is missing the action or animator.");
                movementLayer = action.animator.GetLayerIndex("Movement");
                combatLayer = action.animator.GetLayerIndex("Motion Pilot Combat");
                if (movementLayer < 0 || combatLayer < 0)
                    throw new InvalidOperationException("The start timing diagnostic is missing animator layers.");
            }
            catch (Exception exception)
            {
                enabled = false;
                Fail(exception);
            }
        }

        private void Update()
        {
            if (action.IsActive && !wasActive)
            {
                Animator animator = action.animator;
                string state = action.SelectedVariant == 0
                    ? "Movement.MotionPilotKneelOriginal" : "Movement.MotionPilotKneelAgile";
                animator.CrossFadeInFixedTime(state, 0.1f, movementLayer, Time.deltaTime);
                animator.SetBool("MotionPilotAim", true);
                animator.CrossFadeInFixedTime("Motion Pilot Combat.Aiming", 0.1f, combatLayer, Time.deltaTime);
            }
            wasActive = action.IsActive;
        }
    }

    [DefaultExecutionOrder(-75)]
    internal sealed class FirstFrameAnimatorProbe : MonoBehaviour
    {
        private MotionPilotKneelAction action;
        private FieldInfo fireScheduled;
        private bool wasActive;
        private bool shotPrimed;
        private bool primeShot;

        private void Start()
        {
            action = GetComponent<MotionPilotPlayback>().kneelAction;
            primeShot = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_PRIME_SHOT") == "1";
            fireScheduled = typeof(MotionPilotKneelAction).GetField("fireScheduled",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (action == null || action.animator == null || fireScheduled == null)
            {
                enabled = false;
                Fail(new InvalidOperationException("First-frame animator probe is missing its animator."));
            }
        }

        private void Update()
        {
            if (!action.IsActive) shotPrimed = false;
            if (action.IsActive && !wasActive) action.animator.Update(0f);
            if (primeShot && action.IsActive && !shotPrimed &&
                (bool)fireScheduled.GetValue(action) && !action.FirePending)
            {
                action.animator.Update(0f);
                shotPrimed = true;
            }
            wasActive = action.IsActive;
        }
    }

    [DefaultExecutionOrder(-75)]
    private sealed class FirstFrameElapsedProbe : MonoBehaviour
    {
        private MotionPilotKneelAction action;
        private FieldInfo elapsed;
        private FieldInfo preciseElapsed;
        private bool wasActive;

        private void Start()
        {
            try
            {
                action = GetComponent<MotionPilotPlayback>().kneelAction;
                elapsed = typeof(MotionPilotKneelAction).GetField("elapsed",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                preciseElapsed = typeof(MotionPilotKneelAction).GetField("preciseElapsed",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (action == null || elapsed == null || preciseElapsed == null)
                    throw new InvalidOperationException("First-frame timing probe is missing its action clock.");
            }
            catch (Exception exception)
            {
                enabled = false;
                Fail(exception);
            }
        }

        private void Update()
        {
            if (action.IsActive && !wasActive)
            {
                elapsed.SetValue(action, 0f);
                preciseElapsed.SetValue(action, 0d);
            }
            wasActive = action.IsActive;
        }
    }

    private static void ObserveRejection(string message, string trace, LogType type)
    {
        string reject = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_REJECT");
        string expected = reject == "slope"
            ? "Isolated kneel grounding only supports the static horizontal pilot floor."
            : reject == "rig-collider" ? "Kneel grounding must not move a character collider." : null;
        if (expected != null && message.Contains(expected)) sawExpectedRejection = true;
    }

    [DefaultExecutionOrder(1000)]
    private sealed class RejectionRunner : MonoBehaviour
    {
        private void Start()
        {
            MotionPilotPlayback playback = GetComponent<MotionPilotPlayback>();
            MotionPilotKneelGrounding grounding =
                playback.authorDemo.animator.GetComponent<MotionPilotKneelGrounding>();
            if (!sawExpectedRejection || grounding == null || grounding.enabled ||
                playback.kneelAction.enabled || playback.kneelAction.IsActive ||
                Mathf.Abs(grounding.AppliedOffset) > 0.0001f)
            {
                Fail(new InvalidOperationException("Unsafe kneel setup was not explicitly rejected and stopped."));
                return;
            }
            File.WriteAllText(Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_GROUND_EVIDENCE"),
                "rejected,reason\nTrue," +
                Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_REJECT") + "\n");
            Debug.Log("KNEEL GROUND REJECTION CHECK: unsafe setup explicitly rejected and stopped.");
            EditorApplication.Exit(0);
        }
    }

    private sealed class GroundProbe : MonoBehaviour
    {
        public SkinnedMeshRenderer skin;

        private Mesh baked;

        public void Initialize()
        {
            baked = new Mesh();
        }

        public float Minimum()
        {
            skin.BakeMesh(baked);
            float minimum = float.PositiveInfinity;
            Matrix4x4 world = skin.transform.localToWorldMatrix;
            foreach (Vector3 vertex in baked.vertices)
                minimum = Mathf.Min(minimum, world.MultiplyPoint3x4(vertex).y);
            if (float.IsNaN(minimum) || float.IsInfinity(minimum))
                throw new InvalidOperationException("The diagnostic body minimum is invalid.");
            return minimum;
        }

        private void OnDestroy()
        {
            if (baked != null) UnityEngine.Object.Destroy(baked);
        }
    }

    [DefaultExecutionOrder(1000)]
    private sealed class Runner : MonoBehaviour
    {
        private MotionPilotPlayback playback;
        private MotionPilotKneelAction action;
        private Animator animator;
        private Transform rig;
        private Transform head;
        private Transform knee;
        private Transform[] witnesses;
        private FieldInfo elapsed;
        private Vector3 rigStart;
        private Vector3 relativeStart;
        private GroundProbe probe;
        private MotionPilotKneelGrounding grounding;
        private StringBuilder evidence;
        private int[] rates;
        private float[] variableSteps =
            { 1f / 30f, 1f / 144f, 1f / 60f, 1f / 24f, 1f / 120f };
        private bool variableDelta;
        private int variableFrame;
        private int rateIndex;
        private int variant;
        private int warmup;
        private int frames;
        private int shotEntries;
        private bool started;
        private bool inputRequested;
        private bool shooting;
        private bool resumeGrounding;
        private bool interruptionExercised;
        private Vector3 rootStart;
        private Quaternion rootRotation;
        private Vector3 frontStart;
        private Vector3 sideStart;
        private float maximumMotion;
        private int combatLayer;
        private int movementLayer;
        private int idleLayer;

        private void Start()
        {
            try
            {
                playback = GetComponent<MotionPilotPlayback>();
                action = playback.kneelAction;
                animator = action.animator;
                rig = animator.transform.Find("Rig");
                Transform rifle = playback.subject.GetComponentsInChildren<Transform>(true)
                    .Single(item => item.name == "HumanM_Rifle");
                SkinnedMeshRenderer skin = playback.subject.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .Single(item => item.enabled && item.gameObject.activeInHierarchy);
                Collider floor = GameObject.Find("Ground").GetComponent<Collider>();
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                knee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                witnesses = new[]
                {
                    head, animator.GetBoneTransform(HumanBodyBones.LeftHand),
                    animator.GetBoneTransform(HumanBodyBones.RightHand),
                    animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                    animator.GetBoneTransform(HumanBodyBones.RightFoot), knee
                };
                elapsed = typeof(MotionPilotKneelAction).GetField("elapsed",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (rig == null || head == null || knee == null || !rifle.IsChildOf(rig) ||
                    elapsed == null || witnesses.Any(item => item == null || !item.IsChildOf(rig)) ||
                    playback.frontCamera.transform.IsChildOf(rig) ||
                    playback.sideCamera.transform.IsChildOf(rig) ||
                    playback.subject.GetComponentsInChildren<Collider>(true)
                        .Any(item => item.transform.IsChildOf(rig)) ||
                    floor == null || Mathf.Abs(floor.bounds.max.y) > 0.0001f)
                    throw new InvalidOperationException("The diagnostic rig or flat floor is incompatible.");
                rigStart = rig.localPosition;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                combatLayer = animator.GetLayerIndex("Motion Pilot Combat");
                movementLayer = animator.GetLayerIndex("Movement");
                idleLayer = animator.GetLayerIndex("Idles");
                if (combatLayer < 0 || movementLayer < 0 || idleLayer < 0)
                    throw new InvalidOperationException("The diagnostic animation layers are missing.");
                grounding = animator.GetComponent<MotionPilotKneelGrounding>();
                Require(grounding != null && grounding.enabled && grounding.action == action,
                    "The saved playable grounding component is missing or disabled.");
                probe = animator.gameObject.AddComponent<GroundProbe>();
                probe.skin = skin;
                probe.Initialize();
                MotionPilotKneelIdleLock.AddIfRequested(action);
                string deltaMode = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_VARIABLE_DELTA");
                if (!string.IsNullOrEmpty(deltaMode) && deltaMode != "0" && deltaMode != "1")
                    throw new InvalidOperationException("The variable delta diagnostic must be 0 or 1.");
                variableDelta = deltaMode == "1";
                string customSteps = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_VARIABLE_STEPS");
                if (!string.IsNullOrEmpty(customSteps))
                {
                    if (!variableDelta)
                        throw new InvalidOperationException("Custom frame intervals require variable delta mode.");
                    string[] parts = customSteps.Split(',');
                    variableSteps = new float[parts.Length];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture,
                                out variableSteps[i]) ||
                            float.IsNaN(variableSteps[i]) || float.IsInfinity(variableSteps[i]) ||
                            variableSteps[i] < 1f / 240f || variableSteps[i] > 0.1f)
                            throw new InvalidOperationException(
                                "Frame intervals must be finite values between 1/240 and 0.1 seconds.");
                    }
                }
                rates = variableDelta ? new[] { 60 } : new[] { 24, 30, 60, 120, 144 };
                Time.captureFramerate = rates[rateIndex];
                playback.SetReviewInput(0, 0, false, false, false, false);
                evidence = new StringBuilder("rate,variant,frame,raw_min_y,offset,corrected_min_y,action_elapsed,delta_time," +
                    "head_x,head_y,head_z,left_hand_x,left_hand_y,left_hand_z," +
                    "right_hand_x,right_hand_y,right_hand_z,left_foot_x,left_foot_y,left_foot_z," +
                    "right_foot_x,right_foot_y,right_foot_z,right_knee_x,right_knee_y,right_knee_z," +
                    "current_state,current_state_normalized,next_state,next_state_normalized," +
                    "movement_transition,movement_transition_progress,kneel_speed," +
                    "combat_current,combat_current_normalized,combat_next,combat_next_normalized," +
                    "combat_transition,combat_transition_progress," +
                    "idle_current,idle_current_normalized,idle_next,idle_next_normalized,idle_transition,idle_transition_progress\n");
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private void LateUpdate()
        {
            if (evidence == null) return;
            try
            {
                if (variableDelta)
                    Time.captureDeltaTime = variableSteps[variableFrame++ % variableSteps.Length];
                if (!started)
                {
                    if (inputRequested)
                    {
                        inputRequested = false;
                        int expectedVariant = variant == 0 ? 0 : 1;
                        Require(action.IsActive && action.SelectedVariant == expectedVariant,
                            "The review input did not start the requested kneel variant.");
                        BeginObservation();
                        return;
                    }
                    if (++warmup < rates[rateIndex]) return;
                    FieldInfo random = typeof(MotionPilotKneelAction).GetField("random",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (random == null) throw new InvalidOperationException("The variant selector is missing.");
                    int selectedVariant = variant == 0 ? 0 : 1;
                    random.SetValue(action, new System.Random(selectedVariant == 0 ? 1 : 2));
                    if (Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_USE_INPUT") == "1")
                    {
                        playback.RequestReviewKneel();
                        inputRequested = true;
                        return;
                    }
                    Require(action.TryStartRandom() && action.SelectedVariant == selectedVariant,
                        "Could not start the diagnostic kneel.");
                    BeginObservation();
                    return;
                }

                if (resumeGrounding)
                {
                    grounding.enabled = true;
                    resumeGrounding = false;
                    return;
                }
                AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(combatLayer);
                AnimatorStateInfo next = animator.IsInTransition(combatLayer)
                    ? animator.GetNextAnimatorStateInfo(combatLayer) : current;
                int hash = Animator.StringToHash("Shooting");
                bool nowShooting = current.shortNameHash == hash || next.shortNameHash == hash;
                if (nowShooting && !shooting) shotEntries++;
                shooting = nowShooting;
                if (action.IsActive)
                {
                    Require(Vector3.Distance(playback.subject.position, rootStart) < 0.0001f &&
                        Quaternion.Angle(playback.subject.rotation, rootRotation) < 0.001f,
                        "Kneel grounding moved the character root.");
                    Require(Vector3.Distance(playback.frontCamera.transform.position, frontStart) < 0.0001f &&
                        Vector3.Distance(playback.sideCamera.transform.position, sideStart) < 0.0001f,
                        "Kneel grounding moved a pilot camera.");
                    float corrected = probe.Minimum();
                    Require(corrected >= 0.0009f, "The corrected body fell below the clearance.");
                    maximumMotion = Mathf.Max(maximumMotion,
                        Vector3.Distance(relativeStart, knee.position - head.position));
                    evidence.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F6},{4:F6},{5:F6},{6:F5},{7:F6}",
                        rates[rateIndex], variant, ++frames, grounding.MinimumBeforeCorrection,
                        grounding.AppliedOffset, corrected,
                        (float)elapsed.GetValue(action), Time.deltaTime);
                    foreach (Transform witness in witnesses)
                    {
                        Vector3 relative = witness.position - playback.subject.position;
                        evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F5},{1:F5},{2:F5}",
                            relative.x, relative.y, relative.z);
                    }
                    AnimatorStateInfo movement = animator.GetCurrentAnimatorStateInfo(movementLayer);
                    bool inTransition = animator.IsInTransition(movementLayer);
                    AnimatorStateInfo movementNext = inTransition
                        ? animator.GetNextAnimatorStateInfo(movementLayer) : movement;
                    evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0},{1:F5},{2},{3:F5},{4},{5:F5},{6:F5}",
                        movement.shortNameHash, movement.normalizedTime, movementNext.shortNameHash,
                        movementNext.normalizedTime, inTransition,
                        inTransition ? animator.GetAnimatorTransitionInfo(movementLayer).normalizedTime : 0f,
                        animator.GetFloat("MotionPilotKneelSpeed"));
                    bool combatTransition = animator.IsInTransition(combatLayer);
                    evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0},{1:F5},{2},{3:F5},{4},{5:F5}",
                        current.shortNameHash, current.normalizedTime, next.shortNameHash, next.normalizedTime,
                        combatTransition,
                        combatTransition ? animator.GetAnimatorTransitionInfo(combatLayer).normalizedTime : 0f);
                    AnimatorStateInfo idle = animator.GetCurrentAnimatorStateInfo(idleLayer);
                    bool idleTransition = animator.IsInTransition(idleLayer);
                    AnimatorStateInfo idleNext = idleTransition
                        ? animator.GetNextAnimatorStateInfo(idleLayer) : idle;
                    evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0},{1:F5},{2},{3:F5},{4},{5:F5}",
                        idle.shortNameHash, idle.normalizedTime, idleNext.shortNameHash, idleNext.normalizedTime,
                        idleTransition, idleTransition ? animator.GetAnimatorTransitionInfo(idleLayer).normalizedTime : 0f);
                    evidence.Append('\n');
                    bool interruptionDue = !interruptionExercised && (variableDelta
                        ? (float)elapsed.GetValue(action) >= 0.6f
                        : frames == Mathf.RoundToInt(rates[rateIndex] * 0.6f));
                    if (variant == 2 && interruptionDue)
                    {
                        Require(Mathf.Abs(grounding.AppliedOffset) > 0.02f,
                            "The interruption did not exercise an applied rig offset.");
                        interruptionExercised = true;
                        action.enabled = false;
                        Require(!action.IsActive, "The interrupted action remained active.");
                    }
                    if (variant == 3 && interruptionDue)
                    {
                        Require(Mathf.Abs(grounding.AppliedOffset) > 0.02f,
                            "Disabling grounding did not exercise an applied offset.");
                        interruptionExercised = true;
                        grounding.enabled = false;
                        Require(Vector3.Distance(rig.localPosition, rigStart) < 0.0001f &&
                            Mathf.Abs(grounding.AppliedOffset) < 0.0001f,
                            "Disabling grounding did not immediately restore the Rig.");
                        resumeGrounding = true;
                    }
                    return;
                }

                Require(frames > 1 && maximumMotion > 0.05f, "The diagnostic skeleton did not animate.");
                Require(Vector3.Distance(rig.localPosition, rigStart) < 0.0001f,
                    "The rig offset remained after the action.");
                if (variant != 2)
                    Require(shotEntries == 1, "The diagnostic kneel observed " + shotEntries +
                        " shooting-state entries for case " + variant + ".");
                variant++;
                action.enabled = true;
                if (variant == 4)
                {
                    rateIndex++;
                    if (rateIndex == rates.Length)
                    {
                        File.WriteAllText(Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_GROUND_EVIDENCE"),
                            evidence.ToString());
                        Time.captureFramerate = 0;
                        if (variableDelta) Time.captureDeltaTime = 0f;
                        string startMode = Environment.GetEnvironmentVariable("MOTION_KNEEL_RUNTIME_USE_INPUT") == "1"
                            ? "Editor review-input" : "direct scripted";
                        string timing = variableDelta ? "mixed frame times" : "five rates";
                        Debug.Log("KNEEL RUNTIME GROUND CHECK: saved playable component, both " + startMode + " variants " +
                            "and action/grounding disable-reenable completed at " + timing + "; root/cameras unchanged.");
                        EditorApplication.Exit(0);
                        return;
                    }
                    variant = 0;
                    Time.captureFramerate = rates[rateIndex];
                }
                warmup = 0;
                frames = 0;
                shotEntries = 0;
                shooting = false;
                interruptionExercised = false;
                maximumMotion = 0f;
                started = false;
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private void BeginObservation()
        {
            relativeStart = knee.position - head.position;
            rootStart = playback.subject.position;
            rootRotation = playback.subject.rotation;
            frontStart = playback.frontCamera.transform.position;
            sideStart = playback.sideCamera.transform.position;
            started = true;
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
