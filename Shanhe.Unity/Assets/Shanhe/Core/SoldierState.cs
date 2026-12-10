using System;

namespace Shanhe.Core
{
    public enum Stance { Standing, Crouching, Prone }

    public sealed class SoldierState
    {
        private float recoveryDelay;
        private bool lastStandEnabled;
        private bool lastShotTaken;
        private bool hadLastStand;

        public const float LastStandDuration = 1.5f;
        public const float SprintRecoveryDuration = 0.45f;

        public SoldierState(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Soldier needs a name.", nameof(name));
            Name = name;
        }

        public string Name { get; }
        public WeaponState Weapon { get; } = new WeaponState();
        public int GrenadesRemaining { get; private set; } = GrenadeRules.StartingCount;
        public int Health { get; private set; } = 100;
        public float Stamina { get; private set; } = 100;
        public float FireLockRemaining { get; private set; }
        public float SprintRecoveryRemaining { get; private set; }
        public Stance Stance { get; private set; }
        public float DyingRemaining { get; private set; }
        public bool IsDying => DyingRemaining > 0;
        public bool IsAlive => Health > 0 || IsDying;
        public bool LastShotAvailable => IsDying && !lastShotTaken;
        public float DyingProgress => hadLastStand ? 1 - DyingRemaining / LastStandDuration : 0;
        public bool IsSprinting { get; set; }
        public bool IsMoving { get; set; }
        public bool IsSlowWalking { get; set; }
        public bool IsPlayerControlled { get; internal set; }
        public bool IsFatigued { get; private set; }

        public bool SetStance(Stance stance)
        {
            if (!Enum.IsDefined(typeof(Stance), stance)) throw new ArgumentOutOfRangeException(nameof(stance));
            if (!IsAlive || IsDying) return false;
            Stance = stance;
            IsSprinting = false;
            IsSlowWalking = false;
            return true;
        }

        public bool TryUseGrenade()
        {
            if (!IsAlive || IsDying || GrenadesRemaining == 0) return false;
            GrenadesRemaining--;
            return true;
        }

        public bool TakeDamage(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!IsAlive || IsDying) return false;
            Health = Math.Max(0, Health - amount);
            if (Health == 0)
            {
                IsSprinting = false;
                IsMoving = false;
                IsSlowWalking = false;
                if (lastStandEnabled)
                {
                    Weapon.CancelReload();
                    hadLastStand = true;
                    DyingRemaining = LastStandDuration;
                }
                else Weapon.CancelActions();
            }
            return true;
        }

        public void Tick(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!IsAlive) return;
            float active = IsDying ? Math.Min(seconds, DyingRemaining) : seconds;
            SprintRecoveryRemaining = IsSprinting && IsMoving && !IsDying ?
                SprintRecoveryDuration : Math.Max(0, SprintRecoveryRemaining - active);
            Weapon.Tick(active);
            FireLockRemaining = Math.Max(0, FireLockRemaining - active);
            if (IsDying)
            {
                DyingRemaining = Math.Max(0, DyingRemaining - active);
                IsSprinting = false;
                IsMoving = false;
                IsSlowWalking = false;
                if (!IsDying) Weapon.CancelActions();
                return;
            }
            if (IsSprinting && !IsFatigued && Stance == Stance.Standing)
            {
                Stamina = Math.Max(0, Stamina - seconds * (IsPlayerControlled ? 14f / 1.5f : 14f));
                recoveryDelay = 1.4f;
                if (Stamina == 0)
                {
                    IsFatigued = true;
                    IsSprinting = false;
                }
            }
            else
            {
                float delayed = Math.Min(seconds, recoveryDelay);
                recoveryDelay -= delayed;
                float rate = !IsPlayerControlled ? 10 : !IsMoving ? 20 :
                    Stance == Stance.Crouching || IsSlowWalking ? 14 : 6.5f;
                Stamina = Math.Min(100, Stamina + (seconds - delayed) * rate);
                if (Stamina >= 35) IsFatigued = false;
            }
        }

        internal void RecordShot()
        {
            if (!IsDying) return;
            lastShotTaken = true;
            Weapon.CancelReload();
        }

        internal void EnableLastStand() => lastStandEnabled = IsPlayerControlled && Health > 0;

        internal void ChangeControl(bool playerControlled, bool allowLastStand = true)
        {
            IsPlayerControlled = playerControlled;
            lastStandEnabled = playerControlled && allowLastStand;
            IsSprinting = false;
            IsMoving = false;
            IsSlowWalking = false;
            if (playerControlled) FireLockRemaining = Math.Max(FireLockRemaining, 0.35f);
        }
    }
}
