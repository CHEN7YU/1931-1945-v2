using System;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeBootstrap
    {
        private const float RifleShotRange = 180;
        private readonly RaycastHit[] barrelHits = new RaycastHit[16];
        private readonly Collider[] barrelOverlaps = new Collider[16];
        private bool requestedAim;
        private bool worldRifleAiming;
        private bool cycleStartedAimed;
        private double firstPersonCycleEndsAt = double.NegativeInfinity;
        private Vector3 RifleMuzzlePoint => DetailedCharacters ? PrototypeArt.ServiceRifleMuzzle : PrototypeArt.PrototypeRifleMuzzle;
        private Vector3 RearSightPoint => DetailedCharacters ? new Vector3(0, 0.04f, 0.069f) : PrototypeArt.PrototypeRifleRearSight;
        private Vector3 FrontSightPoint => DetailedCharacters ? new Vector3(0, 0.04f, 0.64f) : PrototypeArt.PrototypeRifleFrontSight;
        private Quaternion SightRotation => Quaternion.Inverse(Quaternion.LookRotation(FrontSightPoint - RearSightPoint));
        private Vector3 SightPosition => Vector3.forward * 0.54f - SightRotation * RearSightPoint;

        public bool IsAiming => isAiming;
        public bool MuzzleBlocked { get; private set; }
        public Vector3 PlayerMuzzle => viewRifle.TransformPoint(RifleMuzzlePoint);
        public Vector3 PlayerRearSight => viewRifle.TransformPoint(RearSightPoint);
        public Vector3 PlayerFrontSight => viewRifle.TransformPoint(FrontSightPoint);
        public string ShotRestriction
        {
            get
            {
                if (controlled == null || Simulation.Paused || Simulation.InputLocked) return "";
                SoldierState soldier = controlled.State;
                if (MuzzleBlocked) return "枪口受阻";
                if (soldier.Weapon.IsReloading) return $"正在装填 / {soldier.Weapon.ReloadRemaining:F1}秒";
                if (soldier.IsSprinting) return "正在冲刺 / 武器已放低";
                if (soldier.SprintRecoveryRemaining > 0) return $"冲刺恢复 / {soldier.SprintRecoveryRemaining:F1}秒";
                if (soldier.Weapon.IsCycling) return $"正在拉栓 / {soldier.Weapon.CycleRemaining:F1}秒";
                if (soldier.FireLockRemaining > 0) return "武器尚未就绪";
                return "";
            }
        }

        public void AimRifle(bool requested)
        {
            if (!IsReady) throw new InvalidOperationException("The prototype must initialize before aiming.");
            requestedAim = requested;
            if (controlled != null && !ShowcaseView)
                view.transform.SetPositionAndRotation(controlled.Eye,
                    controlled.transform.rotation * Quaternion.Euler(controlled.Pitch, 0, 0));
            RefreshRifleView();
        }

        private void RefreshRifleView()
        {
            if (controlled == null || viewRifle == null) return;
            bool reload = controlled.State.Weapon.IsReloading;
            float progress = reload ? 1 - controlled.State.Weapon.ReloadRemaining /
                controlled.State.Weapon.ReloadDuration : 0;
            float reach = reload ? Mathf.SmoothStep(0, 1, Mathf.Min(progress / 0.18f, (1 - progress) / 0.14f)) : 0;
            bool cycling = controlled.State.Weapon.IsCycling;
            float cycleProgress = cycling ? 1 - controlled.State.Weapon.CycleRemaining / WeaponState.CycleDuration : 0;
            float cyclePose = StreetCombat && cycling ?
                CycleEase(0.10f, 0.33f, cycleProgress) * (1 - CycleEase(0.83f, 1, cycleProgress)) : 0;
            bool canAim = requestedAim && !Simulation.Paused && !Simulation.InputLocked && !reload &&
                !controlled.State.IsSprinting && controlled.State.SprintRecoveryRemaining <= 0;
            bool aim = canAim && (!StreetCombat || !cycling);
            bool anchoredCycle = StreetCombat && cycling && canAim && cycleStartedAimed;
            float sightBlend = anchoredCycle || aim ? 1 : StreetCombat && cycling && canAim
                ? CycleEase(0.76f, 1, cycleProgress) : 0;
            Vector3 readyPosition = aim || anchoredCycle ? SightPosition : rifleRest;
            Quaternion readyRotation = aim || anchoredCycle ? SightRotation : Quaternion.identity;
            Vector3 readyMuzzle = view.transform.TransformPoint(readyPosition +
                readyRotation * RifleMuzzlePoint);
            float lowered = reload ? 1 : controlled.State.IsSprinting ? 0.7f :
                0.7f * controlled.State.SprintRecoveryRemaining / SoldierState.SprintRecoveryDuration;
            float recoil = (feedback == null ? 0 : feedback.Recoil) * (StreetCombat ? 0.55f : 1);
            void Pose(float aiming, float blocked, out Vector3 position, out Quaternion rotation)
            {
                position = Vector3.Lerp(rifleRest, SightPosition, aiming) +
                    new Vector3(0, -lowered * 0.18f - blocked * 0.12f, -recoil * 0.1f - blocked * 0.42f);
                rotation = Quaternion.Slerp(Quaternion.identity, SightRotation, aiming) *
                    Quaternion.Euler(lowered * 45 - recoil * 8 - blocked * 69, 0, -lowered * 20);
                if (DetailedCharacters && reload)
                {
                    position = Vector3.Lerp(
                        rifleRest + new Vector3(0, -blocked * 0.12f, -recoil * 0.1f - blocked * 0.42f),
                        rifleRest + new Vector3(StreetCombat ? -0.15f : -0.1f,
                            (StreetCombat ? 0.095f : 0.06f) - blocked * 0.12f,
                            (StreetCombat ? 0.06f : 0.1f) - blocked * 0.42f), reach);
                    rotation = Quaternion.Slerp(Quaternion.Euler(-recoil * 8 - blocked * 69, 0, 0),
                        StreetCombat ? Quaternion.Euler(-19 - blocked * 69, -32, -10) :
                            Quaternion.Euler(-12 - blocked * 69, -12, -25), reach);
                }
                else if (DetailedCharacters && cyclePose > 0)
                {
                    bool holdAnchor = anchoredCycle && blocked == 0;
                    Vector3 shift = holdAnchor ? new Vector3(0.036f, -0.051f, 0.016f) :
                        new Vector3(-0.063f, 0.043f, 0.12f) * (1 - aiming);
                    rotation *= Quaternion.Slerp(Quaternion.identity,
                        holdAnchor ? Quaternion.Euler(2, -4, -14) : Quaternion.Euler(4, -5, -9),
                        cyclePose * (holdAnchor ? 1 : 1 - aiming));
                    position += shift * cyclePose;
                }
            }
            Pose(sightBlend, 0, out Vector3 actionPosition, out Quaternion actionRotation);
            Vector3 actionMuzzle = view.transform.TransformPoint(actionPosition + actionRotation * RifleMuzzlePoint);
            MuzzleBlocked = BarrelBlocked(controlled, controlled.Eye, readyMuzzle) ||
                BarrelBlocked(controlled, controlled.Eye, actionMuzzle);
            isAiming = aim && !MuzzleBlocked;
            worldRifleAiming = (aim || anchoredCycle) && !MuzzleBlocked;
            if (MuzzleBlocked) sightBlend = 0;
            view.fieldOfView = Mathf.Lerp(72, 48, sightBlend) + (anchoredCycle && !MuzzleBlocked ? 4 * cyclePose : 0);
            if (viewmodelCamera != null)
            {
                viewmodelCamera.fieldOfView = StreetCombat ? Mathf.Lerp(62, 82, sightBlend) : 75;
                // Only the overlay moves; keep ADS travel on the sight line.
                viewmodelCamera.transform.localPosition = !StreetCombat || MuzzleBlocked ? Vector3.zero :
                    Vector3.forward * (0.17f * sightBlend - (anchoredCycle ? 0.04f * cyclePose : 0)) +
                    new Vector3(0.035f, -0.008f, 0.065f) * reach;
            }

            Pose(sightBlend, MuzzleBlocked ? 1 : 0, out actionPosition, out actionRotation);
            viewRifle.SetLocalPositionAndRotation(actionPosition, actionRotation);
            if (viewArms != null)
            {
                viewArms.transform.localPosition = Vector3.Lerp(new Vector3(0, -1.58f, -0.52f),
                    new Vector3(0, -1.5f, -0.4f), reach);
                float afterCycle = StreetCombat && !Simulation.InputLocked && controlled.State.Health > 0 &&
                    !controlled.State.IsSprinting && controlled.State.SprintRecoveryRemaining <= 0
                    ? (float)(Simulation.Elapsed - firstPersonCycleEndsAt) : float.PositiveInfinity;
                viewArms.RefreshFirstPersonPose(controlled.State.Weapon, afterCycle);
            }
        }

        private static float CycleEase(float start, float end, float progress) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, progress));

        public WeaponResult? TryFireControlled()
        {
            if (!IsReady || Simulation.Paused || Simulation.InputLocked) return null;
            AimRifle(requestedAim);
            if (MuzzleBlocked) return null;
            WeaponResult? result = Simulation.FireControlled();
            if (result != WeaponResult.Accepted) return result;

            if (StreetCombat)
            {
                cycleStartedAimed = isAiming;
                firstPersonCycleEndsAt = Simulation.Elapsed + WeaponState.CycleDuration;
            }
            Vector3 point = view.transform.position + view.transform.forward * RifleShotRange;
            if (RaycastShot(view.transform.position, view.transform.forward, out RaycastHit aim)) point = aim.point;
            Vector3 muzzle = PlayerMuzzle;
            ResolveShot(controlled, muzzle, (point - muzzle).normalized);
            return result;
        }

        internal bool RaycastShot(Vector3 origin, Vector3 direction, out RaycastHit hit) =>
            Physics.Raycast(origin, direction, out hit, RifleShotRange, ~0, QueryTriggerInteraction.Ignore);

        public bool IsMuzzleObstructed(SoldierActor shooter)
        {
            if (shooter == null) throw new ArgumentNullException(nameof(shooter));
            return BarrelBlocked(shooter, shooter.Eye, shooter.Muzzle);
        }

        private bool BarrelBlocked(SoldierActor shooter, Vector3 start, Vector3 muzzle)
        {
            if (BarrelOverlapsObstacle(shooter, start) || BarrelOverlapsObstacle(shooter, muzzle)) return true;
            Vector3 barrel = muzzle - start;
            int count = Physics.SphereCastNonAlloc(start, 0.025f, barrel.normalized,
                barrelHits, barrel.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (barrelHits[i].collider.GetComponentInParent<SoldierActor>() != shooter) return true;
            return count == barrelHits.Length;
        }

        private bool BarrelOverlapsObstacle(SoldierActor shooter, Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point, 0.025f, barrelOverlaps, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (barrelOverlaps[i].GetComponentInParent<SoldierActor>() != shooter) return true;
            return count == barrelOverlaps.Length;
        }
    }
}
