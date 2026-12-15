using System;

namespace Shanhe.Prototype
{
    public enum NanjingStage
    {
        GateDefense,
        Withdrawal,
        DockDefense,
        Boarding,
        GateOverrun,
        DockOverrun,
        Escaped
    }

    public sealed class NanjingCampaign
    {
        public const float DefenseSeconds = 180f;
        public const float CaptureSeconds = 20f;
        public const float OpeningWaitSeconds = 30f;

        public NanjingStage Stage { get; private set; } = NanjingStage.GateDefense;
        public float Remaining { get; private set; } = DefenseSeconds;
        public float OpeningWait { get; private set; } = OpeningWaitSeconds;
        public float CaptureProgress { get; private set; }
        public bool AssaultStarted => OpeningWait <= 0;

        public void Advance(float seconds, bool gateFriendly, bool gateEnemy, bool dockFriendly, bool dockEnemy,
            bool openingCiviliansResolved = false)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (Stage == NanjingStage.GateDefense && OpeningWait > 0)
            {
                OpeningWait = openingCiviliansResolved ? 0 : Math.Max(0, OpeningWait - seconds);
                return;
            }
            if (Stage != NanjingStage.GateDefense && Stage != NanjingStage.DockDefense &&
                Stage != NanjingStage.Boarding) return;

            bool friendly = Stage == NanjingStage.GateDefense ? gateFriendly : dockFriendly;
            bool enemy = Stage == NanjingStage.GateDefense ? gateEnemy : dockEnemy;
            CaptureProgress = enemy && !friendly ? Math.Min(CaptureSeconds, CaptureProgress + seconds) : 0;
            if (CaptureProgress >= CaptureSeconds)
            {
                Stage = Stage == NanjingStage.GateDefense ? NanjingStage.GateOverrun : NanjingStage.DockOverrun;
                return;
            }
            if (Stage == NanjingStage.Boarding) return;
            Remaining = Math.Max(0, Remaining - seconds);
            if (Remaining > 0) return;
            Stage = Stage == NanjingStage.GateDefense ? NanjingStage.Withdrawal : NanjingStage.Boarding;
            if (Stage == NanjingStage.Withdrawal) CaptureProgress = 0;
        }

        public bool ReachDock()
        {
            if (Stage != NanjingStage.Withdrawal) return false;
            Stage = NanjingStage.DockDefense;
            Remaining = DefenseSeconds;
            CaptureProgress = 0;
            return true;
        }

        public bool Board()
        {
            if (Stage != NanjingStage.Boarding) return false;
            Stage = NanjingStage.Escaped;
            return true;
        }
    }
}
