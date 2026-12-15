using System;
using Shanhe.Core;

namespace Shanhe.Prototype
{
    public enum NanjingRole { Rifleman, Engineer, Assault, MachineGunner, Marksman, Mortarman, Discharger }

    internal sealed class NanjingInfantry
    {
        internal const int SectionSize = 11;
        internal const int SupportLoad = 12;

        internal readonly NanjingRole Role;
        internal readonly bool Friendly;
        internal readonly WeaponState Rifle;
        internal readonly int Magazine;
        internal int Rounds { get; private set; }
        internal int SupportRounds { get; private set; }
        internal float Reload { get; private set; }
        internal float Cycle { get; private set; }
        internal float SupportReadyIn { get; private set; }
        internal bool Automatic => Role == NanjingRole.Assault || Role == NanjingRole.MachineGunner;
        internal bool HasSupport => Role == NanjingRole.Mortarman || Role == NanjingRole.Discharger;
        internal int Loaded => Automatic ? Rounds : Rifle.Rounds;
        internal bool Reloading => Automatic ? Reload > 0 : Rifle.IsReloading;
        internal bool Cycling => Automatic ? Cycle > 0 : Rifle.IsCycling;
        internal float SupportSetup => Role == NanjingRole.Mortarman ? 1.5f : 1.2f;
        internal float MinimumSupportDistance => Role == NanjingRole.Mortarman ? 19f : 14f;
        internal float ReloadSeconds => Role == NanjingRole.Assault ? 3.2f : Friendly ? 3.8f : 5f;

        internal NanjingInfantry(bool friendly, NanjingRole role, WeaponState rifle = null)
        {
            Friendly = friendly;
            Role = role;
            Rifle = rifle ?? new WeaponState();
            Magazine = role == NanjingRole.Assault ? 50 :
                role == NanjingRole.MachineGunner ? (friendly ? 20 : 30) : WeaponState.Capacity;
            Rounds = Magazine;
            SupportRounds = HasSupport ? SupportLoad : 0;
        }

        internal static NanjingRole RoleAt(bool friendly, int slot)
        {
            if (slot < 0 || slot >= SectionSize) throw new ArgumentOutOfRangeException(nameof(slot));
            if (friendly)
                return slot switch
                {
                    0 => NanjingRole.Mortarman,
                    1 => NanjingRole.Engineer,
                    2 => NanjingRole.Assault,
                    9 => NanjingRole.Marksman,
                    10 => NanjingRole.MachineGunner,
                    _ => NanjingRole.Rifleman
                };
            return slot switch
            {
                0 or 1 => NanjingRole.Discharger,
                3 => NanjingRole.Engineer,
                8 or 10 => NanjingRole.MachineGunner,
                9 => NanjingRole.Marksman,
                _ => NanjingRole.Rifleman
            };
        }

        internal string Label => Role switch
        {
            NanjingRole.Engineer => "工兵",
            NanjingRole.Assault => "花機關衝鋒槍",
            NanjingRole.MachineGunner => Friendly ? "ZB-26 輕機槍" : "大正十一年式輕機槍",
            NanjingRole.Marksman => "狙擊手",
            NanjingRole.Mortarman => "迫擊炮手",
            NanjingRole.Discharger => "擲彈筒手",
            _ => "步槍手"
        };

        internal WeaponResult Fire()
        {
            if (!Automatic) return Rifle.Fire();
            if (Reload > 0) return WeaponResult.Reloading;
            if (Cycle > 0) return WeaponResult.Cycling;
            if (Rounds == 0) return WeaponResult.Empty;
            Rounds--;
            Cycle = Role == NanjingRole.Assault ? 0.10f : 0.12f;
            return WeaponResult.Accepted;
        }

        internal WeaponResult RequestReload()
        {
            if (!Automatic) return Rifle.RequestReload();
            if (Reload > 0) return WeaponResult.Reloading;
            if (Rounds == Magazine) return WeaponResult.Full;
            Reload = ReloadSeconds;
            return WeaponResult.Accepted;
        }

        internal void Tick(float seconds)
        {
            SupportReadyIn = Math.Max(0, SupportReadyIn - seconds);
            if (!Automatic) return;
            Cycle = Math.Max(0, Cycle - seconds);
            if (Reload <= 0) return;
            Reload = Math.Max(0, Reload - seconds);
            if (Reload == 0) Rounds = Magazine;
        }

        internal bool UseSupportRound()
        {
            if (SupportRounds == 0 || SupportReadyIn > 0) return false;
            SupportRounds--;
            SupportReadyIn = Role == NanjingRole.Mortarman ? 3.2f : 8f;
            return true;
        }
    }
}
