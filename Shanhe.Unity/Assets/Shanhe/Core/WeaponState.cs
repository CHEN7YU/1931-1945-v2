using System;

namespace Shanhe.Core
{
    public enum WeaponResult { Accepted, Cycling, Reloading, Full, Empty }

    public sealed class WeaponState
    {
        public const int Capacity = 5;
        public const float CycleDuration = 0.65f;

        public int Rounds { get; private set; } = Capacity;
        public float CycleRemaining { get; private set; }
        public float ReloadRemaining { get; private set; }
        public float ReloadDuration { get; private set; }
        public bool ReloadQueued { get; private set; }
        public bool IsReloading => ReloadRemaining > 0;
        public bool IsCycling => CycleRemaining > 0;

        public WeaponResult Fire()
        {
            if (IsReloading) return WeaponResult.Reloading;
            if (IsCycling) return WeaponResult.Cycling;
            if (Rounds == 0) return WeaponResult.Empty;
            Rounds--;
            CycleRemaining = CycleDuration;
            ReloadQueued = Rounds == 0;
            return WeaponResult.Accepted;
        }

        public WeaponResult RequestReload()
        {
            if (IsReloading || ReloadQueued) return WeaponResult.Reloading;
            if (Rounds == Capacity) return WeaponResult.Full;
            if (IsCycling) ReloadQueued = true;
            else BeginReload();
            return WeaponResult.Accepted;
        }

        public void Tick(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));

            if (IsCycling)
            {
                float step = Math.Min(seconds, CycleRemaining);
                CycleRemaining = Math.Max(0, CycleRemaining - step);
                seconds -= step;
                if (!IsCycling && ReloadQueued) BeginReload();
            }
            if (IsReloading)
            {
                ReloadRemaining = Math.Max(0, ReloadRemaining - seconds);
                if (!IsReloading) Rounds = Capacity;
            }
        }

        public void CancelActions()
        {
            CycleRemaining = 0;
            CancelReload();
        }

        internal void CancelReload()
        {
            ReloadRemaining = 0;
            ReloadDuration = 0;
            ReloadQueued = false;
        }

        private void BeginReload()
        {
            ReloadQueued = false;
            ReloadRemaining = Rounds == 0 ? 3.8f : 2.8f + (Capacity - Rounds) * 0.4f;
            ReloadDuration = ReloadRemaining;
        }
    }
}
