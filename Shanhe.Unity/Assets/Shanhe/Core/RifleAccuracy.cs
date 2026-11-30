using System;

namespace Shanhe.Core
{
    public static class RifleAccuracy
    {
        private static readonly float[] Distances = { 0, 10, 20, 40, 60, 75 };
        private static readonly float[] Probabilities = { 0.55f, 0.5f, 0.25f, 0.1f, 0.03f, 0.01f };

        public static float HitProbability(float distance)
        {
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0)
                throw new ArgumentOutOfRangeException(nameof(distance));
            for (int i = 1; i < Distances.Length; i++)
            {
                if (distance > Distances[i]) continue;
                float fraction = (distance - Distances[i - 1]) / (Distances[i] - Distances[i - 1]);
                return Probabilities[i - 1] + (Probabilities[i] - Probabilities[i - 1]) * fraction;
            }
            return Probabilities[Probabilities.Length - 1];
        }
    }
}
