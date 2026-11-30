using System;
using System.Collections.Generic;

namespace Shanhe.Core
{
    public sealed class SquadSimulation
    {
        private readonly SoldierState[] members;
        private readonly IReadOnlyList<SoldierState> readOnlyMembers;
        private readonly (float X, float Y, float Z)[] positions;
        private (float X, float Y, float Z) casualtyPosition;
        private bool waitingForSelection;
        private float initialHandoffOpacity;
        private int selected;

        public const float AutomaticSelectionTime = 0.6f;
        public const float MemorialEndTime = 2.6f;
        public const float HandoffDuration = 2.9f;

        public SquadSimulation(params SoldierState[] members)
        {
            if (members == null || members.Length == 0)
                throw new ArgumentException("Squad cannot be empty.", nameof(members));
            this.members = (SoldierState[])members.Clone();
            positions = new (float X, float Y, float Z)[members.Length];
            var unique = new HashSet<SoldierState>();
            foreach (SoldierState member in this.members)
                if (member == null || !unique.Add(member) || !member.IsAlive || member.IsPlayerControlled)
                    throw new ArgumentException("Members must be distinct, alive and unassigned.", nameof(members));
            readOnlyMembers = Array.AsReadOnly(this.members);
            this.members[0].ChangeControl(true);
        }

        public IReadOnlyList<SoldierState> Members => readOnlyMembers;
        public SoldierState Controlled => selected < 0 ? null : members[selected];
        public int ControlledIndex => selected;
        public bool Paused { get; private set; }
        public double Elapsed { get; private set; }
        public SoldierState LastCasualty { get; private set; }
        public float HandoffElapsed { get; private set; } = HandoffDuration;
        public bool IsHandoffActive => HandoffElapsed < HandoffDuration;
        public bool IsCasualtyActive => IsHandoffActive || Controlled != null && Controlled.IsDying;
        public bool IsRepeatedCasualty { get; private set; }
        public bool InputLocked => IsHandoffActive || Controlled == null || !Controlled.IsAlive;
        public float HandoffOpacity => !IsHandoffActive ? 0 :
            HandoffElapsed < AutomaticSelectionTime ?
                initialHandoffOpacity + (1 - initialHandoffOpacity) * HandoffElapsed / AutomaticSelectionTime :
            HandoffElapsed < MemorialEndTime ? 1 :
                Math.Min(1, (HandoffDuration - HandoffElapsed) / (HandoffDuration - MemorialEndTime));

        public void SetMemberPosition(int index, float x, float y, float z)
        {
            if (index < 0 || index >= members.Length) throw new ArgumentOutOfRangeException(nameof(index));
            RequireFinite(x, nameof(x));
            RequireFinite(y, nameof(y));
            RequireFinite(z, nameof(z));
            positions[index] = (x, y, z);
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            foreach (SoldierState member in members)
            {
                member.IsSprinting = false;
                member.IsMoving = false;
                member.IsSlowWalking = false;
            }
        }

        public bool SelectNext()
        {
            if (Paused || InputLocked || Controlled.IsDying) return false;
            for (int step = 1; step < members.Length; step++)
            {
                int next = (selected + step) % members.Length;
                if (!members[next].IsAlive) continue;
                members[selected].ChangeControl(false);
                selected = next;
                members[selected].ChangeControl(true);
                return true;
            }
            return false;
        }

        public void Tick(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (Paused) return;
            Elapsed += seconds;
            RegisterCasualty();
            while (seconds > 0)
            {
                float step = seconds;
                bool handoff = IsHandoffActive;
                if (handoff)
                {
                    float boundary = waitingForSelection ? AutomaticSelectionTime : HandoffDuration;
                    step = Math.Min(step, boundary - HandoffElapsed);
                }
                else if (Controlled != null && Controlled.IsDying)
                    step = Math.Min(step, Controlled.DyingRemaining);
                TickMembers(step);
                seconds -= step;
                if (handoff)
                {
                    HandoffElapsed = Math.Min(HandoffDuration, HandoffElapsed + step);
                    if (waitingForSelection && HandoffElapsed >= AutomaticSelectionTime)
                        SelectNearestSurvivor();
                    if (!IsHandoffActive && Controlled != null) Controlled.EnableLastStand();
                }
                RegisterCasualty();
            }
        }

        public WeaponResult? FireControlled()
        {
            if (Paused || InputLocked || Controlled.IsSprinting || Controlled.SprintRecoveryRemaining > 0 ||
                Controlled.FireLockRemaining > 0 ||
                Controlled.IsDying && !Controlled.LastShotAvailable) return null;
            WeaponResult result = Controlled.Weapon.Fire();
            if (result == WeaponResult.Accepted) Controlled.RecordShot();
            return result;
        }

        public WeaponResult? ReloadControlled()
        {
            if (Paused || InputLocked || Controlled.IsDying) return null;
            WeaponResult result = Controlled.Weapon.RequestReload();
            if (result == WeaponResult.Accepted) Controlled.IsSprinting = false;
            return result;
        }

        private void TickMembers(float seconds)
        {
            foreach (SoldierState member in members) member.Tick(seconds);
        }

        private void RegisterCasualty()
        {
            if (Controlled == null || Controlled.IsAlive || waitingForSelection) return;
            initialHandoffOpacity = Math.Max(HandoffOpacity, Controlled.DyingProgress * 0.65f);
            IsRepeatedCasualty = IsHandoffActive;
            LastCasualty = Controlled;
            casualtyPosition = positions[selected];
            Controlled.ChangeControl(false);
            waitingForSelection = true;
            HandoffElapsed = 0;
        }

        private void SelectNearestSurvivor()
        {
            selected = -1;
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < members.Length; i++)
            {
                if (!members[i].IsAlive) continue;
                double dx = (double)positions[i].X - casualtyPosition.X;
                double dy = ((double)positions[i].Y - casualtyPosition.Y) * 3;
                double dz = (double)positions[i].Z - casualtyPosition.Z;
                double distance = dx * dx + dy * dy + dz * dz;
                if (distance >= nearest) continue;
                selected = i;
                nearest = distance;
            }
            if (selected >= 0) members[selected].ChangeControl(true, false);
            waitingForSelection = false;
        }

        private static void RequireFinite(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Squad positions must be finite.");
        }
    }
}
