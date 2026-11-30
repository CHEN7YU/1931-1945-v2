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
        return pilot;
    }

    private static MotionPilotPlayback NewPilot()
    {
        Input.SetKeys();
        Input.SetMouseButtons();
        Application.isFocused = true;
        Time.deltaTime = 1f;
        return new MotionPilotPlayback
        {
            authorDemo = new HumanSoldierController { animator = new Animator() },
            subject = new Transform(),
            frontCamera = new Camera(),
            sideCamera = new Camera()
        };
    }

    private static void Update(MotionPilotPlayback pilot) { Invoke(pilot, "Update"); }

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
