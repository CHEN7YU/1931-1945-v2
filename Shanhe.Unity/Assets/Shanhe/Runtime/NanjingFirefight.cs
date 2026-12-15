using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;
using UnityEngine.AI;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class NanjingFirefight : MonoBehaviour
    {
        private const int World = 1;
        private const int ShotMask = World | (1 << 8);
        private const float PlayerRange = 90f;
        private const float SkirmishRange = 42f;
        private static readonly Vector3 Carry = new Vector3(0.20f, -0.25f, 0.46f);
        private static readonly Vector3 Sight = new Vector3(0, -0.04f, 0.46f);
        private static readonly Vector3 MachineGunSight = Sight + Vector3.right * PrototypeArt.NanjingMachineGunSightOffset;

        private sealed class Combatant
        {
            public SoldierActor Actor;
            public NanjingInfantry Kit;
            public NavMeshAgent Agent;
            public Vector3 Advance;
            public Collider Target;
            public float ReadyIn;
            public float SupportSetup;
            public Transform SupportModel;
            public int Shots;
        }

        private sealed class Encounter
        {
            public Transform Root;
            public NanjingStage? ActiveStage;
            public readonly List<Combatant> Team = new List<Combatant>();
        }

        private readonly List<Encounter> encounters = new List<Encounter>();
        private readonly List<Shell> shells = new List<Shell>();
        private CharacterController player;
        private Camera view;
        private PrototypeArt art;
        private PrototypeFeedback feedback;
        private Transform rifle;
        private NraRifleman arms;
        private ServiceRifleAction action;
        private Renderer[] originalGun;
        private Transform smg, machineGun, playerMortar;
        private NanjingInfantry playerKit;
        private bool mortarSelected;
        private bool walking;
        private enum MortarPhase { Carried, SettingUp, Ready }
        private MortarPhase playerMortarPhase;
        private Vector3 playerMortarAnchor;
        private float playerSetup, playerMortarRange;
        private Material olive, khaki, traceMaterial;
        private Transform effects;
        private bool playing;
        private bool blocked;
        private bool sprinting;
        private float clock;
        private float sightBlend;
        private float cycleEnds;

        public WeaponState Weapon => playerKit.Rifle;
        public NanjingRole PlayerRole => playerKit.Role;
        public bool Automatic => playerKit.Automatic;
        public int Loaded => mortarSelected ? playerKit.SupportRounds : playerKit.Loaded;
        public int Capacity => mortarSelected ? NanjingInfantry.SupportLoad : playerKit.Magazine;
        public string WeaponLabel => mortarSelected ? "迫擊炮" : playerKit.Automatic ? playerKit.Label : "步槍";
        public int Health { get; private set; }
        public NanjingStage CampaignStage { get; set; }
        public bool GateAssaultStarted { get; set; }
        public string Restriction => clock < equipmentNoticeUntil ? equipmentNotice :
            sprinting ? "奔跑中" :
            mortarSelected ? playerMortarPhase switch
            {
                MortarPhase.Carried => "停步後按左鍵架設　1 切回主武器",
                MortarPhase.SettingUp => "正在架設迫擊炮",
                _ => playerKit.SupportReadyIn > 0 ? "迫擊炮裝填中" :
                    $"距離 {Mathf.RoundToInt(playerMortarRange)}　滑鼠調整　左鍵發射"
            } :
            blocked ? "槍口受阻" : playerKit.Reloading ? "裝填中" :
            playerKit.Cycling && !playerKit.Automatic ? "拉栓中" : IsBraced ? "已架槍　B 解除" : "";
        internal bool ShowingHit => feedback.ShowingHit;
        internal bool ShowingDamage => feedback.ShowingDamage;

        internal void Initialize(PrototypeArt sceneArt, CharacterController walker, Camera camera)
        {
            art = sceneArt;
            player = walker;
            view = camera;
            feedback = gameObject.AddComponent<PrototypeFeedback>();
            feedback.Initialize(true);
            olive = art.Uniform("Nanjing friendly olive", new Color(0.56f, 0.72f, 0.56f));
            khaki = art.Uniform("Nanjing opposing khaki", new Color(0.94f, 0.78f, 0.55f));
            traceMaterial = art.Uniform("Nanjing rifle trace", new Color(1f, 0.76f, 0.44f));
            traceMaterial.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.18f) * 1.8f);
            rifle = art.CreateServiceRifle(view.transform, fullerViewmodel: true);
            action = rifle.GetComponent<ServiceRifleAction>();
            originalGun = GunRenderers(rifle);
            GameObject prefab = Resources.Load<GameObject>("Characters/NraFirstPersonArms");
            if (prefab == null) throw new InvalidOperationException("The first-person arms prefab is missing.");
            var model = Instantiate(prefab, rifle);
            model.transform.localPosition = new Vector3(0, -1.58f, -0.52f);
            arms = model.GetComponent<NraRifleman>();
            if (arms == null) throw new InvalidOperationException("The first-person prefab has no grip driver.");
            arms.Initialize(art);
            art.FitFirstPersonSleeves(arms.Animator);
            art.ShadeFirstPersonHands(arms.Animator);
            arms.BindFirstPersonRifle(rifle);
            foreach (Transform part in rifle.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = 9;
            smg = art.NanjingAutomaticModel(rifle, new NanjingInfantry(true, NanjingRole.Assault));
            machineGun = art.NanjingAutomaticModel(rifle, new NanjingInfantry(true, NanjingRole.MachineGunner));
            ResetFirefights();
            ResetOpeningCrowd();
        }

        internal void ResetFirefights(NanjingRole role = NanjingRole.Rifleman)
        {
            SetPlaying(false);
            foreach (Encounter encounter in encounters) HideAndDestroy(encounter.Root.gameObject);
            encounters.Clear();
            shells.Clear();
            if (effects != null) HideAndDestroy(effects.gameObject);
            effects = new GameObject("Nanjing shot effects").transform;
            effects.SetParent(transform, false);
            feedback.ResetEncounter();
            playerMortar = null;
            ConfigurePlayer(role);
            Health = 100;
            clock = sightBlend = 0;
            cycleEnds = float.NegativeInfinity;
            blocked = sprinting = false;

            ResetGateFormations();

            Encounter bridge = Area("Yuhua Bridge");
            Spawn(bridge, true, -25.9f, 68f, -26.8f, 59f);
            Spawn(bridge, true, -22.1f, 62f, -21.4f, 53f);
            Spawn(bridge, false, -21.5f, 37f, -21.5f, 42f);
            Spawn(bridge, false, -26.1f, 32f, -26.3f, 40f);

            Encounter market = Area("Xinjiekou");
            Spawn(market, true, -2.35f, -48f, -2.4f, -54f);
            Spawn(market, true, 2.45f, -54f, 2.65f, -59f);
            Spawn(market, false, -2.1f, -74.8f, -1.55f, -68.5f);
            Spawn(market, false, 2.6f, -69.2f, 2.55f, -64.8f);

            Encounter west = Area("Western avenue");
            Spawn(west, true, -99f, -72.8f, -104f, -76f);
            Spawn(west, false, -106.7f, -91.5f, -106.55f, -84f);
            Spawn(west, false, -103.35f, -96.4f, -103.4f, -90f);

            Encounter dock = Area("Shangxinhe Dock");
            dock.ActiveStage = NanjingStage.DockDefense;
            SpawnSection(dock, true, -179f, DockZ, -181f, DockZ);
            SpawnSection(dock, false, -163f, DockZ + 8f, -174f, DockZ + 2f);
            Physics.SyncTransforms();
        }

        internal void ConfigurePlayer(NanjingRole role)
        {
            playerKit = new NanjingInfantry(true, role);
            mortarSelected = false;
            IsBraced = false;
            braceBlend = braceSightOffset = equipmentNoticeUntil = 0f;
            playerMortarRange = 100f;
            StowPlayerMortar();
            UpdatePlayerModel();
        }

        public bool SelectPrimaryWeapon()
        {
            if (!playing || Health == 0 || !mortarSelected) return false;
            mortarSelected = false;
            StowPlayerMortar();
            UpdatePlayerModel();
            return true;
        }

        public bool SelectMortar()
        {
            if (!playing || Health == 0) return false;
            if (playerKit.Role != NanjingRole.Mortarman)
            {
                ShowEquipmentNotice("此士兵未配備迫擊炮");
                return false;
            }
            mortarSelected = true;
            IsBraced = false;
            UpdatePlayerModel();
            return true;
        }

        private void UpdatePlayerModel()
        {
            foreach (Renderer part in originalGun) part.forceRenderingOff = playerKit.Automatic;
            smg.gameObject.SetActive(playerKit.Role == NanjingRole.Assault);
            machineGun.gameObject.SetActive(playerKit.Role == NanjingRole.MachineGunner);
            rifle.gameObject.SetActive(playing && !mortarSelected);
        }

        public NanjingRole RoleOf(SoldierActor actor)
        {
            foreach (Encounter encounter in encounters)
                foreach (Combatant unit in encounter.Team)
                    if (unit.Actor == actor) return unit.Kit.Role;
            throw new ArgumentException("Soldier does not belong to a Nanjing encounter.", nameof(actor));
        }

        internal string AimedAlly => Physics.Raycast(view.transform.position, view.transform.forward,
            out RaycastHit hit, SkirmishRange, ShotMask, QueryTriggerInteraction.Ignore) &&
            hit.collider.GetComponentInParent<SoldierActor>() is SoldierActor actor && actor.Friendly
                ? encounters.Find(e => actor.transform.IsChildOf(e.Root))?.Team.Find(u => u.Actor == actor)?.Kit.Label : null;

        public int CountAt(bool friendly, Vector3 position, float radius, float heightTolerance = float.PositiveInfinity)
        {
            int count = 0;
            foreach (Encounter encounter in encounters)
                foreach (Combatant unit in encounter.Team)
                    if (unit.Actor.Friendly == friendly && unit.Actor.isActiveAndEnabled && unit.Actor.State.IsAlive &&
                        Mathf.Abs(unit.Actor.transform.position.y - position.y) < heightTolerance &&
                        WithinHorizontal(unit.Actor.transform.position, position, radius))
                        count++;
            return count;
        }

        private Encounter Area(string name)
        {
            var root = new GameObject("Firefight: " + name).transform;
            root.SetParent(transform, false);
            var encounter = new Encounter { Root = root };
            encounters.Add(encounter);
            return encounter;
        }

        private void Spawn(Encounter encounter, bool friendly, float x, float z, float advanceX, float advanceZ)
            => Spawn(encounter, friendly, Ground(x, z), Ground(advanceX, advanceZ), NanjingRole.Rifleman);

        private void SpawnSection(Encounter encounter, bool friendly, float x, float z, float advanceX, float advanceZ)
        {
            var start = Formation(Ground(x, z));
            var advance = Formation(Ground(advanceX, advanceZ));
            for (int i = 0; i < NanjingInfantry.SectionSize; i++)
                Spawn(encounter, friendly, start[i], advance[i], NanjingInfantry.RoleAt(friendly, i));
        }

        private static List<Vector3> Formation(Vector3 center)
            => FindFormation(center) ?? throw new InvalidOperationException($"Nanjing infantry section cannot fit near {center}.");

        private static List<Vector3> FindFormation(Vector3 center, Predicate<Vector3> allowed = null)
        {
            var positions = new List<Vector3>(NanjingInfantry.SectionSize);
            var path = new NavMeshPath();
            for (int ring = 0; ring <= 7; ring++)
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                        Vector3 candidate = center + new Vector3(x * 1.15f, 0, z * 1.15f);
                        if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.55f, NavMesh.AllAreas) ||
                            positions.Exists(p => (p - hit.position).sqrMagnitude < 0.95f * 0.95f)) continue;
                        if (allowed != null && !allowed(hit.position)) continue;
                        if (!NavMesh.CalculatePath(center, hit.position, NavMesh.AllAreas, path) ||
                            path.status != NavMeshPathStatus.PathComplete) continue;
                        positions.Add(hit.position);
                        if (positions.Count == NanjingInfantry.SectionSize) return positions;
                    }
            return null;
        }

        private static Vector3 Ground(float x, float z)
        {
            Vector3 point = FromSource(new Vector3(x, 0, z));
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 1.2f, NavMesh.AllAreas))
                throw new InvalidOperationException($"Nanjing encounter position is not walkable: {x}, {z}.");
            return hit.position;
        }

        private Combatant Spawn(Encounter encounter, bool friendly, Vector3 start, Vector3 advance, NanjingRole role,
            Transform group = null)
        {
            var actor = new GameObject(friendly ? "國軍步兵" : "日軍步兵").AddComponent<SoldierActor>();
            actor.transform.SetParent(group != null ? group : encounter.Root, false);
            actor.transform.SetPositionAndRotation(start, Quaternion.LookRotation(friendly ? Vector3.back : Vector3.forward));
            actor.Initialize($"{actor.name} · {encounter.Root.name} {encounter.Team.Count + 1}", friendly,
                friendly ? olive : khaki, art.Equipment, art);
            actor.EnableRefinedVisual();
            var kit = new NanjingInfantry(friendly, role, actor.State.Weapon);
            if (kit.Automatic)
            {
                Transform original = actor.RefinedVisual.Rifle;
                foreach (Renderer part in GunRenderers(original)) part.forceRenderingOff = true;
                art.NanjingAutomaticModel(original, kit);
            }
            var agent = actor.GetComponent<NavMeshAgent>();
            agent.speed = 1.65f;
            actor.StopMoving();
            var hitbox = actor.GetComponent<CapsuleCollider>();
            // Actors have hitboxes, but cannot physically block the player's evacuation route.
            Physics.IgnoreCollision(player, hitbox);
            var unit = new Combatant
            {
                Actor = actor, Kit = kit, Agent = agent, Advance = advance,
                ReadyIn = 1.1f + (group != null ? group.childCount - 1 : encounter.Team.Count) * 0.24f
            };
            encounter.Team.Add(unit);
            return unit;
        }

        private static Renderer[] GunRenderers(Transform gun) =>
            Array.FindAll(gun.GetComponentsInChildren<Renderer>(true),
                part => !(part is ParticleSystemRenderer) && part.name != "Rifle muzzle flash");

        internal void SetPlaying(bool active)
        {
            playing = active;
            foreach (NanjingCivilian civilian in civilians) civilian.SetPaused(!active);
            feedback.SetPaused(!active);
            rifle.gameObject.SetActive(active && !mortarSelected);
            if (active) return;
            view.fieldOfView = 65f;
            foreach (Encounter encounter in encounters)
                foreach (Combatant unit in encounter.Team)
                    unit.Actor.StopMoving();
        }

        internal void Step(float seconds)
        {
            if (!playing || Health == 0) return;
            clock += seconds;
            Weapon.Tick(seconds);
            playerKit.Tick(seconds);
            feedback.ObserveWeapon(Weapon, seconds);
            if (mortarSelected) UpdatePlayerMortar(walking, seconds);
            AdvanceShells(seconds);
            StepCivilians();
            StepGateFormations();
            StepGateWithdrawal(seconds);
            foreach (Encounter encounter in encounters)
            {
                if (!IsActive(encounter))
                {
                    foreach (Combatant unit in encounter.Team)
                    {
                        if (unit.Actor.NavigationReady && !unit.Agent.isStopped &&
                            !(encounter == gate && CampaignStage == NanjingStage.Withdrawal && !unit.Actor.Friendly))
                            unit.Actor.StopMoving();
                        HideSupport(unit);
                    }
                    continue;
                }
                foreach (Combatant unit in encounter.Team)
                {
                    StepCombatant(encounter, unit, seconds);
                    if (Health == 0) return;
                }
            }
        }

        private bool IsActive(Encounter encounter) => encounter.ActiveStage switch
        {
            NanjingStage.GateDefense => CampaignStage == NanjingStage.GateDefense && GateAssaultStarted,
            NanjingStage.DockDefense => CampaignStage == NanjingStage.DockDefense || CampaignStage == NanjingStage.Boarding,
            _ => CampaignStage == NanjingStage.GateDefense && GateAssaultStarted ||
                CampaignStage == NanjingStage.DockDefense || CampaignStage == NanjingStage.Boarding
        };

        private void StepCombatant(Encounter encounter, Combatant unit, float seconds)
        {
            SoldierActor actor = unit.Actor;
            if (!actor.State.IsAlive || !actor.NavigationReady)
            {
                HideSupport(unit);
                return;
            }
            actor.State.Tick(seconds);
            unit.Kit.Tick(seconds);
            if (StepSupport(encounter, unit, seconds)) return;
            Collider target = null;
            Vector3 point = default;
            float best = SkirmishRange * SkirmishRange;
            foreach (Combatant other in encounter.Team)
            {
                SoldierActor opponent = other.Actor;
                if (opponent.Friendly != actor.Friendly && opponent.isActiveAndEnabled && opponent.State.IsAlive)
                    Consider(opponent.GetComponent<CapsuleCollider>(), opponent.Eye, 1f);
            }
            if (!actor.Friendly)
            {
                if (player.enabled) Consider(player, player.bounds.center + Vector3.up * 0.28f, 1.35f);
                foreach (NanjingCivilian civilian in civilians)
                    if (civilian.Health > 0) Consider(civilian.Hitbox, civilian.Hitbox.bounds.center, 1.6f);
            }

            if (unit.Target != target)
            {
                unit.Target = target;
                unit.ReadyIn = Mathf.Max(unit.ReadyIn, target == player ? 1.4f : 0.68f);
            }
            Vector3 muzzle = actor.Muzzle;
            bool clear = target != null && !Physics.Linecast(actor.Eye, muzzle, World, QueryTriggerInteraction.Ignore) &&
                Sees(muzzle, point, target);
            if (clear)
            {
                actor.StopMoving();
                actor.StepEncounterPose(Vector3.zero, point, seconds);
                unit.ReadyIn -= seconds;
                if (unit.ReadyIn > 0 || !Sees(actor.Muzzle, point, target)) return;
                if (unit.Kit.Fire() != WeaponResult.Accepted)
                {
                    if (unit.Kit.Loaded == 0) unit.Kit.RequestReload();
                    return;
                }
                unit.ReadyIn = unit.Kit.Automatic ? (++unit.Shots % 3 == 0 ? 1.2f : 0.16f) :
                    target == player ? 2.35f : 1.55f;
                muzzle = actor.Muzzle;
                // Give the player time to react to the first report before taking damage.
                Vector3 aim = target == player && !unit.Kit.Automatic && unit.Shots++ % 2 == 0 ?
                    point + Vector3.up * 0.72f : point;
                feedback.Shot(actor.transform, false);
                ResolveShot(muzzle, (aim - muzzle).normalized, actor.Friendly, false, actor.WorldRifleAction,
                    SkirmishRange, unit.Kit.Automatic ? 12 : 27);
                return;
            }
            AdvanceCombatant(unit, seconds);

            void Consider(Collider candidate, Vector3 eye, float bias)
            {
                float distance = (eye - actor.Eye).sqrMagnitude * bias;
                if (distance >= best || !Sees(actor.Eye, eye, candidate)) return;
                best = distance;
                target = candidate;
                point = eye;
            }
        }

        private static void AdvanceCombatant(Combatant unit, float seconds)
        {
            SoldierActor actor = unit.Actor;
            if (unit.Agent.isStopped && (actor.transform.position - unit.Advance).sqrMagnitude > 0.36f)
            {
                unit.Agent.isStopped = false;
                if (!unit.Agent.SetDestination(unit.Advance))
                {
                    actor.StopMoving();
                    Debug.LogWarning($"Nanjing unit could not advance to {unit.Advance}: {actor.State.Name}.");
                }
            }
            actor.StepEncounterPose(unit.Agent.velocity, null, seconds);
        }

        private static bool Sees(Vector3 origin, Vector3 point, Collider target)
        {
            Vector3 delta = point - origin;
            return Physics.Raycast(origin, delta.normalized, out RaycastHit hit, delta.magnitude + 0.1f,
                ShotMask, QueryTriggerInteraction.Ignore) && hit.collider == target;
        }

        internal void PoseView(bool aim, bool running, float seconds, bool moving = false)
        {
            sprinting = running;
            walking = moving;
            if (mortarSelected)
            {
                view.fieldOfView = 65f;
                return;
            }
            Vector3 sight = playerKit.Role == NanjingRole.MachineGunner ? MachineGunSight : Sight;
            blocked = MuzzleBlocked(view.transform.TransformPoint((aim ? sight : Carry) + PrototypeArt.ServiceRifleMuzzle));
            bool ready = !running && !playerKit.Reloading && !blocked;
            sightBlend = Mathf.MoveTowards(sightBlend, aim && ready ? 1 : 0, seconds * 9f);
            float reload = !playerKit.Reloading ? 0f : playerKit.Automatic ?
                1f - playerKit.Reload / playerKit.ReloadSeconds : 1f - Weapon.ReloadRemaining / Weapon.ReloadDuration;
            float handling = playerKit.Reloading ? Mathf.SmoothStep(0f, 1f, Mathf.Min(reload / 0.20f, (1 - reload) / 0.15f)) : 0f;
            float dip = blocked ? 1f : running ? 0.65f : 0f;
            float recoil = feedback.Recoil * Mathf.Lerp(1f, playerKit.Role == NanjingRole.MachineGunner ? 0.2f : 0.3f, braceBlend);
            rifle.localPosition = Vector3.Lerp(Carry, sight, sightBlend) +
                new Vector3(-handling * 0.12f, handling * 0.07f - dip * 0.16f, -dip * 0.27f - recoil * 0.08f);
            rifle.localRotation = Quaternion.Euler(dip * 52f - handling * 14f - recoil * 6f, -handling * 25f, -handling * 14f);
            view.fieldOfView = Mathf.Lerp(65f, 48f, sightBlend);
            arms.RefreshFirstPersonPose(Weapon, clock - cycleEnds);
        }

        public WeaponResult? TryFire()
        {
            if (!playing || Health == 0 || sprinting) return null;
            if (mortarSelected) return FirePlayerMortar();
            Vector3 muzzle = rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle);
            if (blocked || MuzzleBlocked(muzzle)) return null;
            WeaponResult result = playerKit.Fire();
            if (result != WeaponResult.Accepted) return result;
            if (!playerKit.Automatic) cycleEnds = clock + WeaponState.CycleDuration;
            Vector3 eye = view.transform.position;
            Vector3 facing = view.transform.forward;
            float range = playerKit.Role == NanjingRole.Assault ? 50f : PlayerRange;
            bool aimedAtSurface = Physics.Raycast(eye, facing, out RaycastHit sight, range, ShotMask,
                QueryTriggerInteraction.Ignore);
            Vector3 point = aimedAtSurface ? sight.point : eye + facing * range;
            // At contact distance, the camera can see a collider closer than the viewmodel muzzle.
            Vector3 origin = aimedAtSurface && Vector3.Dot(point - muzzle, facing) <= 0f ? eye : muzzle;
            feedback.Shot(player.transform, true);
            ResolveShot(origin, (point - origin).normalized, true, true, action, range, playerKit.Automatic ? 36 : 100);
            return result;
        }

        public WeaponResult? TryReload() => playing && Health > 0 && !mortarSelected ? playerKit.RequestReload() : null;

        private bool MuzzleBlocked(Vector3 muzzle)
        {
            Vector3 delta = muzzle - view.transform.position;
            return Physics.CheckSphere(muzzle, 0.035f, World, QueryTriggerInteraction.Ignore) ||
                Physics.SphereCast(view.transform.position, 0.035f, delta.normalized, out _, delta.magnitude,
                    World, QueryTriggerInteraction.Ignore);
        }

        private void ResolveShot(Vector3 origin, Vector3 direction, bool friendly, bool local,
            ServiceRifleAction rifleAction, float range, int damage)
        {
            Vector3 end = origin + direction * range;
            if (Physics.Raycast(origin, direction, out RaycastHit hit, range, ShotMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                if (!friendly && hit.collider == player) DamagePlayer(damage == 27 ? 18 : 7);
                else if (!friendly && hit.collider.TryGetComponent(out NanjingCivilian civilian)) civilian.Damage(damage);
                else if (hit.collider.GetComponentInParent<SoldierActor>() is SoldierActor victim && victim.Friendly != friendly)
                    DamageSoldier(victim, damage, direction, local);
            }
            rifleAction.PlayMuzzleEffects();
            if (local || (end - origin).sqrMagnitude < 4f) return;
            var trace = new GameObject("Nanjing rifle shot").AddComponent<LineRenderer>();
            trace.transform.SetParent(effects, false);
            trace.sharedMaterial = traceMaterial;
            trace.startWidth = 0.011f;
            trace.endWidth = 0.003f;
            trace.positionCount = 2;
            Vector3 trailStart = Vector3.Lerp(origin, end, 0.26f);
            trace.SetPosition(0, trailStart);
            trace.SetPosition(1, Vector3.MoveTowards(trailStart, end, 2.6f));
            trace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(trace.gameObject, 0.07f);
        }

        private void HideAndDestroy(GameObject target)
        {
            target.SetActive(false);
            Destroy(target);
        }

        private void DamagePlayer(int damage)
        {
            Health = Mathf.Max(0, Health - damage);
            feedback.Damage();
        }

        private void DamageSoldier(SoldierActor victim, int damage, Vector3 direction, bool local)
        {
            if (!victim.TakeShotDamage(damage, direction)) return;
            if (local) feedback.Hit();
            if (!victim.State.IsAlive) victim.RefreshVisuals(false);
        }
    }
}
