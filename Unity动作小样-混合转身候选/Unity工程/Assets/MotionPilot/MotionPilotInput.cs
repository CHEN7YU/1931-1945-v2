using System;

public enum MotionPilotMovement
{
    Idle,
    ForwardWalk,
    ForwardRun,
    BackwardWalk,
    BackwardRun,
    TurnLeft,
    TurnRight
}

public static class MotionPilotInput
{
    public static int Axis(bool positive, bool negative)
    {
        return (positive ? 1 : 0) - (negative ? 1 : 0);
    }

    public static MotionPilotMovement Movement(int forward, int turn, bool run)
    {
        if (turn < -1 || turn > 1)
            throw new ArgumentOutOfRangeException(nameof(turn));
        switch (forward)
        {
            case 0:
                return turn < 0 ? MotionPilotMovement.TurnLeft :
                    turn > 0 ? MotionPilotMovement.TurnRight : MotionPilotMovement.Idle;
            case 1:
                return run ? MotionPilotMovement.ForwardRun : MotionPilotMovement.ForwardWalk;
            case -1:
                return run ? MotionPilotMovement.BackwardRun : MotionPilotMovement.BackwardWalk;
            default:
                throw new ArgumentOutOfRangeException(nameof(forward));
        }
    }

    public static float SignedSpeed(MotionPilotMovement movement)
    {
        switch (movement)
        {
            case MotionPilotMovement.Idle:
            case MotionPilotMovement.TurnLeft:
            case MotionPilotMovement.TurnRight:
                return 0f;
            case MotionPilotMovement.ForwardWalk:
                return 2f;
            case MotionPilotMovement.ForwardRun:
                return 4f;
            case MotionPilotMovement.BackwardWalk:
                return -2f;
            case MotionPilotMovement.BackwardRun:
                return -4f;
            default:
                throw new ArgumentOutOfRangeException(nameof(movement));
        }
    }
}
