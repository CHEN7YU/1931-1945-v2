using System;

namespace Shanhe.Core
{
    public enum SkirmishResult { InProgress, Victory, Defeat, Draw }

    public sealed class SkirmishRound
    {
        public const int TeamSize = 3;
        public const float TimeLimit = 180;

        public SkirmishResult Result { get; private set; }
        public double Elapsed { get; private set; }
        public bool Finished => Result != SkirmishResult.InProgress;

        public void Tick(float seconds, int livingFriends, int livingEnemies, bool resolutionPending)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (livingFriends < 0 || livingFriends > TeamSize)
                throw new ArgumentOutOfRangeException(nameof(livingFriends));
            if (livingEnemies < 0 || livingEnemies > TeamSize)
                throw new ArgumentOutOfRangeException(nameof(livingEnemies));
            if (Finished) return;

            Elapsed += seconds;
            if (resolutionPending) return;
            if (livingFriends == 0 && livingEnemies == 0) Result = SkirmishResult.Draw;
            else if (livingFriends == 0) Result = SkirmishResult.Defeat;
            else if (livingEnemies == 0) Result = SkirmishResult.Victory;
            else if (Elapsed >= TimeLimit) Result = SkirmishResult.Draw;
        }
    }
}
