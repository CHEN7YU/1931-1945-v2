using System;

namespace Shanhe.Core
{
    public enum DefensePhase { Preparing, Assault, Regrouping, Won, Lost }
    public enum DefenseFailure { None, SquadLost, PositionOverrun, TimeExpired }

    public sealed class DefenseMission
    {
        public const int WaveCount = 3;
        public const float PreparationSeconds = 12;
        public const float RegroupSeconds = 8;
        public const float TimeLimit = 180;
        private bool waveSpawned;

        public DefensePhase Phase { get; private set; } = DefensePhase.Preparing;
        public DefenseFailure Failure { get; private set; }
        public int CurrentWave { get; private set; }
        public int WaveSize => CurrentWave == 0 ? 0 : CurrentWave + 2;
        public double Elapsed { get; private set; }
        public float PhaseRemaining { get; private set; } = PreparationSeconds;
        public float Capture { get; private set; }
        public bool Finished => Phase == DefensePhase.Won || Phase == DefensePhase.Lost;
        public bool NeedsWave => Phase == DefensePhase.Assault && !waveSpawned;

        public void ConfirmWaveSpawned()
        {
            if (!NeedsWave) throw new InvalidOperationException("No defense wave is awaiting deployment.");
            waveSpawned = true;
        }

        public void Tick(float seconds, int livingFriends, int livingEnemies, int friendsInZone, int enemiesInZone)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (livingFriends < 0 || friendsInZone < 0 || friendsInZone > livingFriends)
                throw new ArgumentOutOfRangeException(nameof(livingFriends));
            if (livingEnemies < 0 || enemiesInZone < 0 || enemiesInZone > livingEnemies)
                throw new ArgumentOutOfRangeException(nameof(livingEnemies));
            if (Finished) return;
            Elapsed += seconds;
            if (livingFriends == 0) { Lose(DefenseFailure.SquadLost); return; }

            if (Phase == DefensePhase.Preparing || Phase == DefensePhase.Regrouping)
            {
                Capture = Math.Max(0, Capture - 5 * seconds);
                PhaseRemaining = Math.Max(0, PhaseRemaining - seconds);
                if (PhaseRemaining == 0)
                {
                    CurrentWave++;
                    waveSpawned = false;
                    Phase = DefensePhase.Assault;
                }
            }
            else if (waveSpawned)
            {
                if (enemiesInZone == 0) Capture = Math.Max(0, Capture - 5 * seconds);
                else if (friendsInZone == 0) Capture = Math.Min(100, Capture + 10 * seconds);
                if (Capture >= 100) { Lose(DefenseFailure.PositionOverrun); return; }
                if (livingEnemies == 0)
                {
                    if (CurrentWave == WaveCount) Phase = DefensePhase.Won;
                    else
                    {
                        Phase = DefensePhase.Regrouping;
                        PhaseRemaining = RegroupSeconds;
                    }
                }
            }
            if (!Finished && Elapsed >= TimeLimit) Lose(DefenseFailure.TimeExpired);
        }

        private void Lose(DefenseFailure failure)
        {
            Failure = failure;
            Phase = DefensePhase.Lost;
        }
    }
}
