using System;

internal static class Program
{
    private static void Main()
    {
        CheckMovement("idle", false, false, false, MotionPilotMovement.Idle, 0f);
        CheckMovement("forward walk", true, false, false, MotionPilotMovement.ForwardWalk, 2f);
        CheckMovement("forward run", true, false, true, MotionPilotMovement.ForwardRun, 4f);
        CheckMovement("backward walk", false, true, false, MotionPilotMovement.BackwardWalk, -2f);
        CheckMovement("backward run", false, true, true, MotionPilotMovement.BackwardRun, -4f);
        CheckMovement("opposing directions cancel", true, true, true, MotionPilotMovement.Idle, 0f);
        CheckMovement("shift without movement", false, false, true, MotionPilotMovement.Idle, 0f);
        CheckAxis("left", false, true, -1);
        CheckAxis("right", true, false, 1);
        CheckAxis("opposing turns cancel", true, true, 0);
        CheckAxis("released turn", false, false, 0);

        try
        {
            MotionPilotInput.Movement(2, false);
            throw new Exception("Invalid input was accepted.");
        }
        catch (ArgumentOutOfRangeException)
        {
        }

        MotionPilotDriverChecks.Run();
        Console.WriteLine("Motion pilot input and driver checks passed.");
    }

    private static void CheckMovement(string name, bool forward, bool backward, bool run,
        MotionPilotMovement expected, float expectedSpeed)
    {
        int axis = MotionPilotInput.Axis(forward, backward);
        MotionPilotMovement actual = MotionPilotInput.Movement(axis, run);
        if (actual != expected || MotionPilotInput.SignedSpeed(actual) != expectedSpeed)
            throw new Exception(name + " failed: " + actual + ", speed " + MotionPilotInput.SignedSpeed(actual));
    }

    private static void CheckAxis(string name, bool positive, bool negative, int expected)
    {
        int actual = MotionPilotInput.Axis(positive, negative);
        if (actual != expected) throw new Exception(name + " failed: " + actual);
    }
}
