using System;

public enum MotionPilotMovement
{
    Idle,
    ForwardWalk,
    ForwardRun,
    ForwardSprint,
    BackwardWalk,
    BackwardRun,
    TurnLeft,
    TurnRight
}

public enum MotionPilotTurnCandidate
{
    FixedRate,
    Hybrid
}

public static class MotionPilotInput
{
    public static float MoveTowards(float current, float target, float maxDelta)
    {
        if (float.IsNaN(maxDelta) || float.IsInfinity(maxDelta) || maxDelta < 0f)
            throw new ArgumentOutOfRangeException(nameof(maxDelta));
        float difference = target - current;
        if (Math.Abs(difference) <= maxDelta) return target;
        return current + Math.Sign(difference) * maxDelta;
    }

    public static int Axis(bool positive, bool negative)
    {
        return (positive ? 1 : 0) - (negative ? 1 : 0);
    }

    public static MotionPilotMovement Movement(int forward, bool run)
    {
        return Movement(forward, run, false);
    }

    public static MotionPilotMovement Movement(int forward, bool run, bool sprint)
    {
        switch (forward)
        {
            case 0:
                return MotionPilotMovement.Idle;
            case 1:
                return sprint ? MotionPilotMovement.ForwardSprint :
                    run ? MotionPilotMovement.ForwardRun : MotionPilotMovement.ForwardWalk;
            case -1:
                return run ? MotionPilotMovement.BackwardRun : MotionPilotMovement.BackwardWalk;
            default:
                throw new ArgumentOutOfRangeException(nameof(forward));
        }
    }

    public static MotionPilotMovement Movement(int forward, int turn, bool run,
        MotionPilotTurnCandidate candidate)
    {
        return Movement(forward, turn, run, false, candidate);
    }

    public static MotionPilotMovement Movement(int forward, int turn, bool run, bool sprint,
        MotionPilotTurnCandidate candidate)
    {
        if (turn < -1 || turn > 1)
            throw new ArgumentOutOfRangeException(nameof(turn));
        if (candidate != MotionPilotTurnCandidate.FixedRate && candidate != MotionPilotTurnCandidate.Hybrid)
            throw new ArgumentOutOfRangeException(nameof(candidate));
        if (forward == 0)
        {
            if (turn < 0) return MotionPilotMovement.TurnLeft;
            if (turn > 0) return MotionPilotMovement.TurnRight;
        }
        return Movement(forward, run, sprint);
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
            case MotionPilotMovement.ForwardSprint:
                return 6f;
            case MotionPilotMovement.BackwardWalk:
                return -2f;
            case MotionPilotMovement.BackwardRun:
                return -4f;
            default:
                throw new ArgumentOutOfRangeException(nameof(movement));
        }
    }
}
