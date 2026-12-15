using Shanhe.Core;
using UnityEngine;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class NanjingFirefight
    {
        private const float SupportRange = 76f;
        private const float MinimumMortarRange = 50f;
        private const float MaximumMortarRange = 250f;
        private static readonly Vector3[] MortarFeet =
            { Vector3.zero, Vector3.left * 0.6f, Vector3.right * 0.6f, Vector3.forward * 0.6f, Vector3.back * 0.6f };

        private sealed class Shell
        {
            internal Transform View;
            internal Vector3 Start, End;
            internal float Duration, Height, Radius, Elapsed;
            internal bool Friendly, Local;
        }

        public int ActiveSupportShells => shells.Count;
        internal bool IncomingSupport => shells.Exists(shell => !shell.Friendly &&
            (shell.End - player.transform.position).sqrMagnitude < 7f * 7f);

        private bool StepSupport(Encounter encounter, Combatant unit, float seconds)
        {
            if (!unit.Kit.HasSupport) return false;
            Vector3 position = unit.Actor.transform.position;
            Vector3 target = default;
            float best = SupportRange * SupportRange;
            bool found = false;
            if (unit.Kit.SupportRounds > 0)
            {
                foreach (Combatant other in encounter.Team)
                    if (other.Actor.Friendly != unit.Actor.Friendly && other.Actor.isActiveAndEnabled && other.Actor.State.IsAlive)
                        Consider(other.Actor.transform.position);
                if (!unit.Actor.Friendly && player.enabled) Consider(player.transform.position);
            }
            if (!found)
            {
                HideSupport(unit);
                return false;
            }
            unit.Actor.StopMoving();
            unit.Actor.StepEncounterPose(Vector3.zero, null, seconds);
            if (unit.SupportModel == null)
                unit.SupportModel = art.NanjingSupportModel(encounter.Root, unit.Kit.Role == NanjingRole.Mortarman);
            Vector3 direction = Vector3.ProjectOnPlane(target - position, Vector3.up).normalized;
            PlaceTube(unit.SupportModel, position + direction * 0.75f, target);
            unit.SupportSetup += seconds;
            if (unit.SupportSetup >= unit.Kit.SupportSetup && unit.Kit.UseSupportRound())
                AddShell(unit.SupportModel, target, unit.Kit, false);
            return true;

            void Consider(Vector3 point)
            {
                float distance = (point - position).sqrMagnitude;
                float minimum = unit.Kit.MinimumSupportDistance;
                if (distance < minimum * minimum || distance >= best) return;
                best = distance;
                target = point + Vector3.up * 0.08f;
                found = true;
            }
        }

        private static void HideSupport(Combatant unit)
        {
            unit.SupportSetup = 0;
            if (unit.SupportModel != null && unit.SupportModel.gameObject.activeSelf)
                unit.SupportModel.gameObject.SetActive(false);
        }

        private void UpdatePlayerMortar(bool moving, float seconds)
        {
            if (playerMortarPhase == MortarPhase.Carried) return;
            if (moving)
            {
                StowPlayerMortar();
                return;
            }
            PlaceTube(playerMortar, playerMortarAnchor, playerMortarAnchor + player.transform.forward);
            if (playerMortarPhase != MortarPhase.SettingUp) return;
            playerSetup -= seconds;
            if (playerSetup <= 0f) playerMortarPhase = MortarPhase.Ready;
        }

        private void StowPlayerMortar()
        {
            playerMortarPhase = MortarPhase.Carried;
            playerSetup = 0;
            if (playerMortar != null) playerMortar.gameObject.SetActive(false);
        }

        internal bool AdjustMortarRange(float mouseDelta)
        {
            if (!mortarSelected || playerMortarPhase != MortarPhase.Ready) return false;
            playerMortarRange = Mathf.Clamp(playerMortarRange - mouseDelta * 0.5f, MinimumMortarRange, MaximumMortarRange);
            return true;
        }

        private WeaponResult? FirePlayerMortar()
        {
            if (playerMortarPhase == MortarPhase.Carried)
            {
                if (walking || !TryMortarAnchor(out playerMortarAnchor))
                {
                    ShowEquipmentNotice("迫擊炮需停步，在平坦、無障礙的地面架設");
                    return null;
                }
                if (playerMortar == null) playerMortar = art.NanjingSupportModel(effects, true);
                playerMortarPhase = MortarPhase.SettingUp;
                playerSetup = playerKit.SupportSetup;
                UpdatePlayerMortar(false, 0);
                return null;
            }
            if (playerMortarPhase != MortarPhase.Ready) return null;
            Vector3 target = player.transform.position + player.transform.forward * playerMortarRange;
            if (target.x < -MaxX || target.x > -MinX || target.z < MinZ || target.z > MaxZ ||
                !Physics.Raycast(new Vector3(target.x, 70f, target.z), Vector3.down, out RaycastHit ground,
                    72f, World, QueryTriggerInteraction.Ignore))
            {
                ShowEquipmentNotice("目標超出可射擊區域");
                return null;
            }
            if (playerKit.SupportRounds == 0) return WeaponResult.Empty;
            if (!playerKit.UseSupportRound()) return WeaponResult.Reloading;
            PlaceTube(playerMortar, playerMortarAnchor, ground.point);
            AddShell(playerMortar, ground.point + ground.normal * 0.08f, playerKit, true);
            return WeaponResult.Accepted;
        }

        private bool TryMortarAnchor(out Vector3 anchor)
        {
            Vector3 feet = player.transform.position;
            anchor = feet + player.transform.forward * 0.85f;
            float supportY = feet.y;
            foreach (Vector3 offset in MortarFeet)
            {
                Vector3 probe = anchor + offset + Vector3.up * 0.12f;
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 0.26f, World, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < 0.94f || Mathf.Abs(hit.point.y - feet.y) > 0.1f ||
                    Physics.CheckSphere(hit.point + Vector3.up * 0.26f, 0.2f, World, QueryTriggerInteraction.Ignore)) return false;
                if (offset == Vector3.zero) supportY = hit.point.y;
            }
            anchor.y = supportY;
            return true;
        }

        private static void PlaceTube(Transform tube, Vector3 origin, Vector3 target)
        {
            Vector3 flat = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            tube.SetPositionAndRotation(origin, flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat) : Quaternion.identity);
            tube.gameObject.SetActive(true);
        }

        private void AddShell(Transform tube, Vector3 target, NanjingInfantry kit, bool local)
        {
            bool mortar = kit.Role == NanjingRole.Mortarman;
            Vector3 start = tube.TransformPoint(new Vector3(0, mortar ? 0.90f : 0.60f, 0.2f));
            Transform projectile = VisualOrb(mortar ? "Nanjing mortar shell" : "Nanjing discharger shell", start, 0.12f);
            var trail = projectile.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = traceMaterial;
            trail.time = 0.17f;
            trail.startWidth = 0.071f;
            trail.endWidth = 0.005f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shells.Add(new Shell
            {
                View = projectile, Start = start, End = target, Friendly = kit.Friendly, Local = local,
                Duration = mortar ? 2f : 1.65f, Height = mortar ? 11f : 7f, Radius = mortar ? 5.2f : 3.8f
            });
        }

        private void AdvanceShells(float seconds)
        {
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                Shell shell = shells[i];
                float end = Mathf.Min(shell.Duration, shell.Elapsed + seconds);
                bool landed = false;
                while (shell.Elapsed < end)
                {
                    shell.Elapsed = Mathf.Min(end, shell.Elapsed + 0.045f);
                    float t = shell.Elapsed / shell.Duration;
                    Vector3 next = Vector3.Lerp(shell.Start, shell.End, t) + Vector3.up * (4 * shell.Height * t * (1 - t));
                    if (Physics.Linecast(shell.View.position, next, out RaycastHit hit, World, QueryTriggerInteraction.Ignore))
                    {
                        shell.View.position = hit.point + hit.normal * 0.06f;
                        landed = true;
                        break;
                    }
                    shell.View.position = next;
                }
                if (!landed && shell.Elapsed < shell.Duration) continue;
                Impact(shell);
                Destroy(shell.View.gameObject);
                shells.RemoveAt(i);
            }
        }

        private void Impact(Shell shell)
        {
            Vector3 point = shell.View.position;
            art.NanjingSupportImpact(effects, point, shell.Radius);
            if ((point - player.transform.position).sqrMagnitude < 45f * 45f) feedback.Explosion();
            foreach (Collider collision in Physics.OverlapSphere(point, shell.Radius, ShotMask & ~World,
                QueryTriggerInteraction.Ignore))
            {
                Vector3 displacement = collision.bounds.center - point;
                float distance = displacement.magnitude;
                if (distance >= shell.Radius ||
                    Physics.Linecast(point, collision.bounds.center, World, QueryTriggerInteraction.Ignore)) continue;
                float intensity = 1 - distance / shell.Radius;
                if (collision == player && !shell.Friendly)
                    DamagePlayer(Mathf.CeilToInt(32 * intensity));
                else if (!shell.Friendly && collision.TryGetComponent(out NanjingCivilian civilian))
                    civilian.Damage(Mathf.CeilToInt(100 * intensity));
                else if (collision.GetComponentInParent<SoldierActor>() is SoldierActor victim && victim.Friendly != shell.Friendly)
                    DamageSoldier(victim, Mathf.CeilToInt(100 * intensity), displacement.normalized, shell.Local);
            }
        }

        private Transform VisualOrb(string label, Vector3 position, float size)
        {
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = label;
            ball.transform.SetParent(effects, false);
            ball.GetComponent<Collider>().enabled = false;
            ball.transform.position = position;
            ball.transform.localScale = Vector3.one * size;
            ball.GetComponent<Renderer>().sharedMaterial = traceMaterial;
            return ball.transform;
        }
    }
}
