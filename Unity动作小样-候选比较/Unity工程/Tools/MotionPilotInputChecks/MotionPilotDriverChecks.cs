using System;
using System.Reflection;
using KevinIglesias;
using UnityEngine;

internal static class MotionPilotDriverChecks
{
    public static void Run()
    {
        ForwardRunAndRelease();
        BackwardRunAndRelease();
        OpposingKeysAndFocusLoss();
        TurningAndCameraFollow();
        ReviewInputUsesTheSameDriver();
        ContinuousLocomotionBlendsAndAccelerates();
        AlignedLocomotionProfileSelectsItsOwnState();
        KneelHotkeyStartsAndCanBeRepeated();
        ReviewKneelUsesTheInputGuards();
        KneelActionSuppressesAndRestoresMovement();
        KneelFiresOnceWhenReady();
        KneelSchedulesOnTheExpectedFrame();
        KneelReportsAnUnfiredShot();
        InterruptedKneelClearsState();
        InterruptedKneelDefersAnimatorCleanup();
        KneelPreservesDisabledSpineProxy();
        ShotWithoutAimIsRejected();
        GrenadeRequiresStationaryLoweredRifle();
        FocusLossBlocksHeldAimUntilRelease();
        MissingBackwardStateFailsExplicitly();
    }

    private static void ForwardRunAndRelease()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Input.SetKeys(KeyCode.W);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.ForwardWalk, SoldierMovement.Walk, "Movement.Walk");
        Near(pilot.subject.position.z, 2f, "forward walk distance");

        Update(pilot);
        Equal(pilot.authorDemo.animator.transitions.Count, 1, "stable movement must not restart its transition");
        Input.SetKeys(KeyCode.UpArrow, KeyCode.LeftControl);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.ForwardRun, SoldierMovement.Run, "Movement.Run");
        Near(pilot.subject.position.z, 8f, "forward run distance");

        Input.SetKeys(KeyCode.W, KeyCode.LeftShift);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.ForwardSprint, SoldierMovement.NoMovement, "Movement.Sprint");
        Near(pilot.subject.position.z, 14f, "forward sprint distance");

        Input.SetKeys(KeyCode.LeftShift);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.Idle, SoldierMovement.NoMovement, "Movement.None");
        Near(pilot.subject.position.z, 14f, "released movement must stop");
    }

    private static void BackwardRunAndRelease()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Input.SetKeys(KeyCode.S);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.BackwardWalk, SoldierMovement.NoMovement, "Movement.WalkBackward");
        Near(pilot.subject.position.z, -2f, "backward walk distance");

        Input.SetKeys(KeyCode.DownArrow, KeyCode.RightControl);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.BackwardRun, SoldierMovement.NoMovement, "Movement.RunBackward");
        Near(pilot.subject.position.z, -6f, "backward run distance");

        Input.SetKeys();
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.Idle, SoldierMovement.NoMovement, "Movement.None");
        Near(pilot.subject.position.z, -6f, "backward release must stop");
    }

    private static void OpposingKeysAndFocusLoss()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Input.SetKeys(KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.LeftShift);
        Update(pilot);
        Equal(pilot.CurrentMovement, MotionPilotMovement.Idle, "opposite movement keys");
        Near(pilot.subject.position.z, 0f, "opposite movement distance");
        Near(pilot.subject.rotation.yaw, 0f, "opposite turn keys");

        Input.SetKeys(KeyCode.W, KeyCode.D);
        Application.isFocused = false;
        Update(pilot);
        Equal(pilot.CurrentMovement, MotionPilotMovement.Idle, "focus loss movement");
        Near(pilot.subject.position.z, 0f, "focus loss distance");
        Near(pilot.subject.rotation.yaw, 0f, "focus loss turn");
        Application.isFocused = true;
        Update(pilot);
        Equal(pilot.CurrentMovement, MotionPilotMovement.Idle, "held keys stay blocked after focus returns");
        Input.SetKeys();
        Update(pilot);
        Equal(pilot.CurrentMovement, MotionPilotMovement.Idle, "released keys clear the focus guard");
        Input.SetKeys(KeyCode.W);
        Update(pilot);
        Equal(pilot.CurrentMovement, MotionPilotMovement.ForwardWalk, "focus restored");
    }

    private static void TurningAndCameraFollow()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Input.SetKeys(KeyCode.W, KeyCode.D);
        Update(pilot);
        Near(pilot.subject.rotation.yaw, 120f, "turn speed");
        Near(pilot.subject.position.x, 1.73205f, "turned movement x");
        Near(pilot.subject.position.z, -1f, "turned movement z");
        Invoke(pilot, "LateUpdate");
        Near(pilot.frontCamera.transform.position.x, -3.23205f, "follow camera x");
        Near(pilot.frontCamera.transform.position.z, -1.59808f, "follow camera z");
        Near(pilot.sideCamera.transform.position.x, 3.98205f, "side camera x");
        Near(pilot.sideCamera.transform.position.z, 2.89711f, "side camera z");
        Near(pilot.frontCamera.transform.lookAt.y, 1f, "camera target height");
    }

    private static void ReviewInputUsesTheSameDriver()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Application.isFocused = false;
        Input.SetKeys(KeyCode.W);
        pilot.SetReviewInput(-1, 0, true, false, false, false);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.BackwardRun, SoldierMovement.NoMovement, "Movement.RunBackward");
        Near(pilot.subject.position.z, -4f, "review input distance");
        try
        {
            pilot.SetReviewInput(0, 2, false, false, false, false);
            throw new Exception("Invalid review input was accepted.");
        }
        catch (ArgumentOutOfRangeException)
        {
        }
    }

    private static void ShotWithoutAimIsRejected()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Application.isFocused = false;
        pilot.SetReviewInput(0, 0, false, false, true, false);
        Update(pilot);
        Equal(pilot.CombatFeedback, "按住鼠标右键瞄准后再射击", "unaimed shot feedback");
        Equal(pilot.authorDemo.animator.triggers.Count, 0, "unaimed shot trigger count");
    }

    private static void ContinuousLocomotionBlendsAndAccelerates()
    {
        MotionPilotPlayback pilot = CreatePilot();
        pilot.SetContinuousLocomotion(true);
        Time.deltaTime = 0.25f;

        Input.SetKeys(KeyCode.W);
        Update(pilot);
        Near(pilot.CurrentSpeed, 0.875f, "blended walk acceleration");
        Near(pilot.subject.position.z, 0.21875f, "blended walk distance");
        Near(pilot.authorDemo.animator.floats["MotionPilotSpeed"], 0.875f, "blend tree speed parameter");
        Equal(pilot.authorDemo.animator.transitions[pilot.authorDemo.animator.transitions.Count - 1],
            "Movement.LocomotionBlend", "continuous locomotion state");

        Input.SetKeys(KeyCode.W, KeyCode.LeftControl);
        Update(pilot);
        Near(pilot.CurrentSpeed, 1.75f, "walk-to-run acceleration");
        Equal(pilot.authorDemo.animator.transitions.Count, 1, "walk-to-run must blend inside the same state");

        Input.SetKeys();
        Update(pilot);
        Near(pilot.CurrentSpeed, 0.875f, "smoothed deceleration");
        Equal(pilot.CurrentMovement, MotionPilotMovement.Idle, "decelerating movement label");
        Equal(pilot.authorDemo.animator.transitions.Count, 1, "deceleration keeps the locomotion blend active");

        Update(pilot);
        Near(pilot.CurrentSpeed, 0f, "completed deceleration");
        Equal(pilot.authorDemo.animator.transitions[pilot.authorDemo.animator.transitions.Count - 1],
            "Movement.None", "blend exits after deceleration");
    }

    private static void AlignedLocomotionProfileSelectsItsOwnState()
    {
        MotionPilotPlayback pilot = CreatePilot();
        pilot.SetContinuousLocomotion(true, true);
        Time.deltaTime = 0.25f;
        Input.SetKeys(KeyCode.W);
        Update(pilot);

        Equal(pilot.PhaseAlignedLocomotion, true, "phase-aligned locomotion profile");
        Equal(pilot.authorDemo.animator.transitions[pilot.authorDemo.animator.transitions.Count - 1],
            "Movement.LocomotionBlendAligned", "phase-aligned locomotion state");
    }

    private static void KneelActionSuppressesAndRestoresMovement()
    {
        MotionPilotPlayback pilot = CreatePilot();
        pilot.kneelAction.TryStartRandom();
        Input.SetKeys(KeyCode.W, KeyCode.LeftControl);
        Update(pilot);
        Equal(pilot.CurrentMovement, MotionPilotMovement.Idle, "kneel movement lock");
        Near(pilot.subject.position.z, 0f, "kneel movement distance");

        while (pilot.kneelAction.IsActive) Update(pilot);
        Update(pilot);
        AssertMovement(pilot, MotionPilotMovement.ForwardRun, SoldierMovement.Run, "Movement.Run");
    }

    private static void KneelHotkeyStartsAndCanBeRepeated()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Input.SetKeys(KeyCode.W, KeyCode.K);
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, false, "moving kneel request");

        Input.SetKeys();
        Update(pilot);
        Input.SetKeys(KeyCode.K);
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, true, "first kneel request activates action");
        int variant = pilot.kneelAction.SelectedVariant;
        Update(pilot);
        Equal(pilot.kneelAction.SelectedVariant, variant, "held K does not change the variant");

        Input.SetKeys();
        Update(pilot);
        while (pilot.kneelAction.IsActive) Update(pilot);
        Input.SetKeys(KeyCode.K);
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, true, "repeated kneel request activates action");
    }

    private static void ReviewKneelUsesTheInputGuards()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Application.isFocused = false;
        pilot.SetReviewInput(1, 0, false, false, false, false);
        pilot.RequestReviewKneel();
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, false, "review kneel while moving");

        pilot.SetReviewInput(0, 0, false, false, false, false);
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, false, "rejected review request is not queued");
        pilot.SetReviewInput(0, 1, false, false, false, false);
        pilot.RequestReviewKneel();
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, false, "review kneel while turning");
        pilot.SetReviewInput(0, 0, false, false, false, false);
        Update(pilot);
        pilot.SetReviewInput(0, 0, false, true, false, false);
        pilot.RequestReviewKneel();
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, false, "review kneel while aiming");

        pilot.SetReviewInput(0, 0, false, false, false, false);
        Update(pilot);
        pilot.SetReviewInput(0, 0, false, false, false, true);
        pilot.RequestReviewKneel();
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, false, "review kneel while requesting reload");
        pilot.SetReviewInput(0, 0, false, false, false, false);
        Update(pilot);
        pilot.RequestReviewKneel();
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, true, "stationary review request activates kneel");
    }

    private static void KneelFiresOnceWhenReady()
    {
        foreach (int seed in new[] { 1, 2 })
        {
            MotionPilotPlayback pilot = CreatePilot();
            typeof(MotionPilotKneelAction).GetField("random", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(pilot.kneelAction, new Random(seed));
            Time.deltaTime = 0.1f;
            Input.SetKeys(KeyCode.K);
            Update(pilot);
            int variant = pilot.kneelAction.SelectedVariant;
            Equal(variant, seed == 1 ? 0 : 1, "seeded kneel variant");
            Input.SetKeys();
            for (int i = 0; i < 30; i++) Update(pilot);
            Equal(pilot.authorDemo.animator.triggers.Count, 0, "no shot before aiming is ready");
            pilot.authorDemo.animator.combatState = "Aiming";
            pilot.authorDemo.animator.combatTransition = true;
            Update(pilot);
            Equal(pilot.authorDemo.animator.triggers.Count, 0, "no shot during an aim transition");
            pilot.authorDemo.animator.combatTransition = false;
            while (pilot.kneelAction.IsActive)
            {
                Update(pilot);
                Equal(pilot.kneelAction.SelectedVariant, variant, "variant remains fixed");
            }

            Equal(pilot.authorDemo.animator.triggers.Count, 1, "one shot per kneel action");
            Equal(pilot.authorDemo.animator.triggers[0], "MotionPilotFire", "kneel fire trigger");

            Input.SetKeys(KeyCode.K);
            Update(pilot);
            Equal(pilot.kneelAction.IsActive, true, "second kneel starts");
            Input.SetKeys();
            while (pilot.kneelAction.IsActive) Update(pilot);
            Equal(pilot.authorDemo.animator.triggers.Count, 2, "one additional shot on the next action");
        }
    }

    private static void KneelSchedulesOnTheExpectedFrame()
    {
        foreach (int rate in new[] { 10, 30, 60, 120, 144 })
        foreach (int seed in new[] { 1, 2 })
        {
            MotionPilotPlayback pilot = CreatePilot();
            typeof(MotionPilotKneelAction).GetField("random", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(pilot.kneelAction, new Random(seed));
            Equal(pilot.kneelAction.TryStartRandom(), true, "timing test starts kneel");
            int expected = seed == 1 ? (rate * 27 + 9) / 10 : (rate * 3 + 3) / 4;
            for (int frame = 1; frame < expected; frame++)
            {
                pilot.kneelAction.Advance(1f / rate);
                Equal(pilot.kneelAction.FirePending, false, "shot is not queued before its expected frame");
            }
            pilot.kneelAction.Advance(1f / rate);
            Equal(pilot.kneelAction.FirePending, true, "shot is queued on its expected frame");
        }

        MotionPilotPlayback boundary = CreatePilot();
        typeof(MotionPilotKneelAction).GetField("random", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(boundary.kneelAction, new Random(1));
        Equal(boundary.kneelAction.TryStartRandom(), true, "boundary test starts kneel");
        float target = 2.7f;
        float previous = MathF.BitDecrement(target);
        float step = target - previous;
        boundary.kneelAction.Advance(previous);
        boundary.kneelAction.Advance(step * 0.75f);
        Equal(boundary.kneelAction.FirePending, false, "rounded float clock does not queue early");
        boundary.kneelAction.Advance(step * 0.3f);
        Equal(boundary.kneelAction.FirePending, true, "precise clock queues after the threshold");

        foreach (float delta in new[] { 0.02f, 0.0199999921f })
        {
            MotionPilotPlayback quantized = CreatePilot();
            typeof(MotionPilotKneelAction).GetField("random", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(quantized.kneelAction, new Random(1));
            Equal(quantized.kneelAction.TryStartRandom(), true, "quantized-step test starts kneel");
            for (int frame = 0; frame < 135; frame++)
                quantized.kneelAction.Advance(delta);
            Equal(quantized.kneelAction.FirePending, false, "quantized time below 2.7 seconds does not queue early");
            quantized.kneelAction.Advance(delta);
            Equal(quantized.kneelAction.FirePending, true, "quantized time queues after exceeding 2.7 seconds");
        }
    }

    private static void KneelReportsAnUnfiredShot()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Debug.warnings.Clear();
        Time.deltaTime = 0.1f;
        Input.SetKeys(KeyCode.K);
        Update(pilot);
        Input.SetKeys();
        while (pilot.kneelAction.IsActive) Update(pilot);
        Equal(pilot.authorDemo.animator.triggers.Count, 0, "unready aim does not fire");
        Equal(Debug.warnings.Count, 1, "unfired shot produces a warning");
        pilot.authorDemo.animator.combatState = "Aiming";
        Update(pilot);
        Equal(pilot.authorDemo.animator.triggers.Count, 0, "unfired shot does not leak after kneeling");
    }

    private static void InterruptedKneelClearsState()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Time.deltaTime = 0.1f;
        Input.SetKeys(KeyCode.K);
        Update(pilot);
        Input.SetKeys();
        for (int i = 0; i < 100 && !pilot.kneelAction.FirePending; i++) Update(pilot);
        Equal(pilot.kneelAction.FirePending, true, "kneel shot was queued before interruption");
        Equal(pilot.subject.spineProxies[0].enabled, false, "active kneel disables the spine proxy");

        pilot.kneelAction.enabled = false;
        MethodInfo disable = typeof(MotionPilotKneelAction).GetMethod("OnDisable",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (disable == null) throw new Exception("The kneel action has no interruption cleanup.");
        disable.Invoke(pilot.kneelAction, null);
        Equal(pilot.kneelAction.IsActive, false, "interrupted kneel clears active state");
        Equal(pilot.kneelAction.FirePending, false, "interrupted kneel clears its queued shot");
        Equal(pilot.kneelAction.AimEnabled, false, "interrupted kneel clears aim");
        Equal(pilot.subject.spineProxies[0].enabled, true, "interrupted kneel restores the spine proxy");
        Near(pilot.authorDemo.animator.floats["MotionPilotKneelSpeed"], 1f, "interrupted kneel resets speed");
        Equal(pilot.authorDemo.animator.bools["MotionPilotAim"], false, "interrupted kneel resets aim");
        Equal(pilot.authorDemo.animator.transitions[pilot.authorDemo.animator.transitions.Count - 1],
            "Movement.None", "interrupted kneel returns the movement layer");

        Input.SetKeys(KeyCode.W);
        Update(pilot);
        Equal(pilot.CurrentMovement, MotionPilotMovement.ForwardWalk, "movement resumes after interruption");
        Equal(pilot.authorDemo.animator.triggers.Count, 0, "interrupted shot does not fire");
        pilot.kneelAction.enabled = true;
        Input.SetKeys();
        Update(pilot);
        Input.SetKeys(KeyCode.K);
        Update(pilot);
        Equal(pilot.kneelAction.IsActive, true, "kneeling can restart after interruption");
    }

    private static void KneelPreservesDisabledSpineProxy()
    {
        MotionPilotPlayback pilot = CreatePilot();
        pilot.subject.spineProxies[0].enabled = false;
        pilot.kneelAction.TryStartRandom();
        while (pilot.kneelAction.IsActive) Update(pilot);
        Equal(pilot.subject.spineProxies[0].enabled, false, "kneel preserves a disabled spine proxy");
    }

    private static void InterruptedKneelDefersAnimatorCleanup()
    {
        MotionPilotPlayback pilot = CreatePilot();
        pilot.subject.spineProxies[0].enabled = false;
        pilot.kneelAction.TryStartRandom();
        pilot.authorDemo.animator.isActiveAndEnabled = false;
        pilot.kneelAction.enabled = false;
        typeof(MotionPilotKneelAction).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(pilot.kneelAction, null);
        Equal(pilot.kneelAction.IsActive, false, "disabled animator interruption clears action state");
        Equal(pilot.subject.spineProxies[0].enabled, false, "interruption preserves disabled spine proxy");
        pilot.kneelAction.enabled = true;
        Equal(pilot.kneelAction.TryStartRandom(), false, "cannot restart before animator cleanup");

        MethodInfo enable = typeof(MotionPilotKneelAction).GetMethod("OnEnable",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (enable == null) throw new Exception("Deferred animator cleanup is missing.");
        enable.Invoke(pilot.kneelAction, null);
        pilot.authorDemo.animator.isActiveAndEnabled = true;
        MethodInfo actionUpdate = typeof(MotionPilotKneelAction).GetMethod("Update",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (actionUpdate == null) throw new Exception("Deferred animator update is missing.");
        actionUpdate.Invoke(pilot.kneelAction, null);
        Equal(pilot.authorDemo.animator.bools["MotionPilotAim"], false, "deferred cleanup resets aim");
        Near(pilot.authorDemo.animator.floats["MotionPilotKneelSpeed"], 1f, "deferred cleanup resets speed");
        Equal(pilot.authorDemo.animator.transitions[pilot.authorDemo.animator.transitions.Count - 1],
            "Movement.None", "deferred cleanup returns the movement layer");
        Equal(pilot.kneelAction.TryStartRandom(), true, "kneeling restarts after deferred cleanup");
    }

    private static void GrenadeRequiresStationaryLoweredRifle()
    {
        MotionPilotPlayback pilot = CreatePilot();
        pilot.SetReviewInput(1, 0, false, false, false, false, true);
        Update(pilot);
        Equal(pilot.authorDemo.animator.triggers.Count, 0, "moving grenade trigger count");
        Equal(pilot.CombatFeedback, "停步并放下步枪后再投掷", "moving grenade feedback");
        pilot.SetReviewInput(0, 0, false, true, false, false, true);
        Update(pilot);
        Equal(pilot.authorDemo.animator.triggers.Count, 0, "aiming grenade trigger count");
        pilot.SetReviewInput(0, 0, false, false, false, false, true);
        Update(pilot);
        Equal(pilot.authorDemo.animator.triggers.Count, 1, "stationary grenade trigger count");
        Equal(pilot.authorDemo.animator.triggers[0], "MotionPilotGrenade", "grenade trigger name");
    }

    private static void FocusLossBlocksHeldAimUntilRelease()
    {
        MotionPilotPlayback pilot = CreatePilot();
        Input.SetMouseButtons(1);
        Application.isFocused = false;
        Update(pilot);
        Equal(pilot.authorDemo.animator.bools["MotionPilotAim"], false, "aim clears on focus loss");

        Application.isFocused = true;
        Update(pilot);
        Equal(pilot.authorDemo.animator.bools["MotionPilotAim"], false, "held aim stays blocked after focus returns");

        Input.SetMouseButtons();
        Update(pilot);
        Equal(pilot.authorDemo.animator.bools["MotionPilotAim"], false, "released aim clears the focus guard");
        Input.SetMouseButtons(1);
        Update(pilot);
        Equal(pilot.authorDemo.animator.bools["MotionPilotAim"], true, "aim works after release and repress");
    }

    private static void MissingBackwardStateFailsExplicitly()
    {
        MotionPilotPlayback pilot = NewPilot();
        pilot.authorDemo.animator.RemoveState("Movement.RunBackward");
        try
        {
            Invoke(pilot, "Start");
            throw new Exception("A missing animator state was accepted.");
        }
        catch (TargetInvocationException exception) when (exception.InnerException is InvalidOperationException)
        {
            Equal(pilot.enabled, false, "missing state disables the pilot");
        }
    }

    private static MotionPilotPlayback CreatePilot()
    {
        MotionPilotPlayback pilot = NewPilot();
        Invoke(pilot, "Start");
        typeof(MotionPilotKneelAction).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(pilot.kneelAction, null);
        return pilot;
    }

    private static MotionPilotPlayback NewPilot()
    {
        Input.SetKeys();
        Input.SetMouseButtons();
        Application.isFocused = true;
        Time.deltaTime = 1f;
        MotionPilotPlayback pilot = new MotionPilotPlayback
        {
            authorDemo = new HumanSoldierController { animator = new Animator() },
            subject = new Transform(),
            frontCamera = new Camera(),
            sideCamera = new Camera(),
            kneelAction = new MotionPilotKneelAction
            {
                originalClip = new AnimationClip { length = 6f },
                agileClip = new AnimationClip { length = 2.4f }
            }
        };
        pilot.kneelAction.animator = pilot.authorDemo.animator;
        return pilot;
    }

    private static void Update(MotionPilotPlayback pilot)
    {
        try { Invoke(pilot, "Update"); }
        finally { Input.EndFrame(); }
    }

    private static void Invoke(MotionPilotPlayback pilot, string name)
    {
        MethodInfo method = typeof(MotionPilotPlayback).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null) throw new Exception("Missing pilot method: " + name);
        method.Invoke(pilot, null);
    }

    private static void AssertMovement(MotionPilotPlayback pilot, MotionPilotMovement expected,
        SoldierMovement authorExpected, string expectedState)
    {
        Equal(pilot.CurrentMovement, expected, "pilot movement");
        Equal(pilot.authorDemo.movement, authorExpected, "author trigger selection");
        int last = pilot.authorDemo.animator.transitions.Count - 1;
        if (last < 0 || pilot.authorDemo.animator.transitions[last] != expectedState)
            throw new Exception("Expected transition " + expectedState);
    }

    private static void Equal<T>(T actual, T expected, string name)
    {
        if (!Equals(actual, expected)) throw new Exception(name + ": expected " + expected + ", got " + actual);
    }

    private static void Near(float actual, float expected, string name)
    {
        if (Math.Abs(actual - expected) > 0.0001f)
            throw new Exception(name + ": expected " + expected + ", got " + actual);
    }
}
