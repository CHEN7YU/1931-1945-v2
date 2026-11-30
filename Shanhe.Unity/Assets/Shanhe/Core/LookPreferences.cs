using System;

namespace Shanhe.Core
{
    public sealed class LookPreferences
    {
        public const int MinimumPercent = 25;
        public const int MaximumPercent = 300;
        public const int StepPercent = 5;
        public static LookPreferences Default { get; } = new LookPreferences(100, 100);
        public int LookPercent { get; }
        public int AimPercent { get; }

        public LookPreferences(int lookPercent, int aimPercent)
        {
            Validate(lookPercent, nameof(lookPercent));
            Validate(aimPercent, nameof(aimPercent));
            LookPercent = lookPercent;
            AimPercent = aimPercent;
        }

        public float DegreesPerPixel(bool aiming) =>
            0.0022f * (180f / (float)Math.PI) * (aiming ? 0.6f * AimPercent : LookPercent) / 100;

        private static void Validate(int percent, string parameter)
        {
            if (percent < MinimumPercent || percent > MaximumPercent || percent % StepPercent != 0)
                throw new ArgumentOutOfRangeException(parameter, "Sensitivity must be 25-300 percent in steps of five.");
        }
    }
}
