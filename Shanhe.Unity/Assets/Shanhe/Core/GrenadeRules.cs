using System;

namespace Shanhe.Core
{
    public static class GrenadeRules
    {
        public const int StartingCount = 2;
        public const float FuseSeconds = 3;
        public const float BlastRadius = 5;
        public const int MaximumDamage = 120;

        public static int DamageAtDistance(float distance)
        {
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0)
                throw new ArgumentOutOfRangeException(nameof(distance));
            if (distance >= BlastRadius) return 0;
            return (int)Math.Ceiling(MaximumDamage * (1 - distance / BlastRadius));
        }
    }
}
