using System;
using System.Collections.Generic;
using Shanhe.Core;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeBootstrap : MonoBehaviour
    {
        [SerializeField] private Shader litShader;
        private readonly List<SoldierActor> actors = new List<SoldierActor>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<ShotTrace> traces = new List<ShotTrace>();
        private readonly List<SoldierActor> friends = new List<SoldierActor>();
        private readonly List<PrototypeDoor> doors = new List<PrototypeDoor>();
        private Camera view;
        private Camera viewmodelCamera;
        private Transform viewRifle;
        private NraRifleman viewArms;
        private SoldierActor controlled;
        private SoldierActor focusedEnemy;
        private bool requireNeutralInput = true;
        private Transform holdMarker;
        private string notification = "点击继续以捕获鼠标；沙盘中按 T 开启战斗。";
        private float notificationUntil = 8;
        private string fatalError;
        private float xPressedAt = -1;
        private Material tracerMaterial;
        private Material friendlyUniform;
        private Material enemyUniform;
        private Material equipment;
        private GameObject defenseMarker;
        private PrototypeFeedback feedback;
        private bool isAiming;
        private PrototypeArt art;
        private int showcaseIndex;
        private Vector3 rifleRest;

        public static readonly Vector3 DefensePoint = new Vector3(0, 0, -12);
        public bool StreetCombat { get; private set; }
        public bool DetailedCharacters { get; private set; }
        public Vector3 MissionPoint => StreetCombat ? new Vector3(5.25f, 0.12f, 3.8f) : DefensePoint;
        public const float DefenseRadius = 4;
        public SquadSimulation Simulation { get; private set; }
        public SquadNavigation Navigation { get; private set; }
        public DefenseMission Mission { get; private set; }
        public SkirmishRound Skirmish { get; private set; }
        public bool AdvancingAttackers => Mission != null || Skirmish != null;
        public bool ObjectiveContested { get; private set; }
        public PrototypeFeedback Feedback => feedback;
        public KillFeed KillFeed { get; } = new KillFeed();
        public bool ShowcaseView { get; private set; }
        public string ShowcaseCaption => showcaseIndex == 0 ? "庭院" : showcaseIndex == 1 ?
            "仓库立面" : showcaseIndex == 2 ? "沙袋细节" : showcaseIndex == 3 ? "砖墙细节" : "门口通行空间";
        public int LivingEnemies => CountLiving(false);
        public int LivingFriends => CountLiving(true);
        public int EnemyCasualties => actors.Count - friends.Count - LivingEnemies;
        public IReadOnlyList<SoldierActor> Actors => actors;
        public SoldierActor Controlled => controlled;
        public SoldierActor FocusTarget => focusedEnemy != null && focusedEnemy.State.IsAlive ? focusedEnemy : null;
        public bool CombatEnabled { get; private set; }
        public bool IsReady => Simulation != null && fatalError == null;
        public ControlSettingsStore Controls { get; private set; }
        public string DoorInteractionHint
        {
            get
            {
                PrototypeDoor door = LookedAtDoor();
                return door == null ? null : door.OpenRequested ? "[F] 关门" : "[F] 开门";
            }

        }

        public string ContextOrderHint
        {
            get
            {
                if (!CanIssueContextOrder || !TryGetContextHit(out RaycastHit hit)) return null;
                return ContextEnemy(hit) == null ? null : "[X] 集火敌兵";
            }
        }

        private bool CanIssueContextOrder => IsReady && controlled != null && !Simulation.Paused &&
            !Simulation.InputLocked && !controlled.State.IsDying && !ShowcaseView && view != null;

        private bool TryGetContextHit(out RaycastHit hit) =>
            Physics.Raycast(view.transform.position, view.transform.forward, out hit,
                65, ~0, QueryTriggerInteraction.Ignore);

        private SoldierActor ContextEnemy(RaycastHit hit)
        {
            SoldierActor target = hit.collider.GetComponentInParent<SoldierActor>();
            return target != null && actors.Contains(target) && !target.Friendly && target.State.IsAlive ? target : null;
        }

        public void ConfigureShader(Shader shader) => litShader = shader;
        public void ConfigureStreetCombat()
        {
            if (Simulation != null) throw new InvalidOperationException("Choose the battle environment before initialization.");
            StreetCombat = true;
            DetailedCharacters = true;
        }
        public void ConfigureDetailedCharacters()
        {
            if (Simulation != null) throw new InvalidOperationException("Choose character visuals before initialization.");
            DetailedCharacters = true;
        }
        public void ConfigureControls(ControlSettingsStore settings) =>
            Controls = settings ?? throw new ArgumentNullException(nameof(settings));

        private struct ShotTrace
        {
            public LineRenderer Line;
            public float Until;
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            gameObject.AddComponent<PrototypeHud>().Initialize(this);
        }

        private void Start() => BuildWorld();

        private void BuildWorld()
        {
            art = gameObject.AddComponent<PrototypeArt>();
            art.Initialize();
            Material ground = MakeMaterial("Ground", new Color(0.23f, 0.25f, 0.23f));
            Material concrete = MakeMaterial("Concrete", new Color(0.48f, 0.48f, 0.43f));
            Material cover = art.Timber;
            Material friendly = art.Uniform("Defender olive cloth", new Color(0.56f, 0.72f, 0.56f));
            Material enemy = art.Uniform("Attacker khaki cloth", new Color(0.94f, 0.78f, 0.55f));
            Material dark = art.Equipment;
            friendlyUniform = friendly;
            enemyUniform = enemy;
            equipment = dark;
            tracerMaterial = MakeMaterial("Tracer", new Color(1, 0.7f, 0.15f));
            GameObject geometry = new GameObject(StreetCombat ? "Street battle navigation geometry" : "Graybox - baked navigation geometry");
            geometry.transform.SetParent(transform);
            GameObject lintel = null, leftJamb = null, rightJamb = null;
            if (StreetCombat)
            {
                art.BuildStreet(geometry.transform);
            }
            else
            {
                Box(geometry.transform, "Ground", new Vector3(0, -0.25f, 4), new Vector3(32, 0.5f, 48), ground);
                Box(geometry.transform, "West boundary", new Vector3(-16, 2, 4), new Vector3(0.4f, 4, 48), concrete);
                Box(geometry.transform, "East boundary", new Vector3(16, 2, 4), new Vector3(0.4f, 4, 48), concrete);
                Box(geometry.transform, "South boundary", new Vector3(0, 2, -20), new Vector3(32, 4, 0.4f), concrete);
                Box(geometry.transform, "North boundary", new Vector3(0, 2, 28), new Vector3(32, 4, 0.4f), concrete);
                Box(geometry.transform, "Low cover left", new Vector3(-5, 0.6f, 3), new Vector3(6, 1.2f, 0.7f), cover);
                Box(geometry.transform, "Low cover right", new Vector3(5, 0.6f, 3), new Vector3(6, 1.2f, 0.7f), cover);
                Box(geometry.transform, "Wall west end", new Vector3(-10.4f, 1.6f, 10), new Vector3(1.2f, 3.2f, 0.4f), concrete);
                Box(geometry.transform, "Wall west", new Vector3(-3.1f, 1.6f, 10), new Vector3(6.6f, 3.2f, 0.4f), concrete);
                Box(geometry.transform, "Wall east", new Vector3(6.8f, 1.6f, 10), new Vector3(8.4f, 3.2f, 0.4f), concrete);
                lintel = Box(geometry.transform, "Door lintel", new Vector3(1.4f, 2.8f, 10),
                    new Vector3(2.4f, 0.8f, 0.4f), concrete);
                leftJamb = Box(geometry.transform, "Door left jamb", new Vector3(0.16f, 1.2f, 10),
                    new Vector3(0.08f, 2.4f, 0.44f), cover);
                rightJamb = Box(geometry.transform, "Door right jamb", new Vector3(2.64f, 1.2f, 10),
                    new Vector3(0.08f, 2.4f, 0.44f), cover);
                Box(geometry.transform, "Upper landing", new Vector3(-8, 2.9f, 16), new Vector3(6, 0.3f, 8), concrete);
                for (int step = 0; step < 15; step++)
                {
                    float height = (step + 1) * 0.2f;
                    Box(geometry.transform, "Stair " + step, new Vector3(-8, height * 0.5f, 5 + step * 0.45f),
                        new Vector3(2.4f, height, 0.46f), concrete);
                }
                Box(geometry.transform, "Landing link", new Vector3(-8, 2.9f, 11.6f), new Vector3(2.4f, 0.3f, 1.2f), concrete);
                Box(geometry.transform, "Enemy cover", new Vector3(6, 0.5f, 20), new Vector3(5, 1, 0.6f), cover);
                art.DressWorld(geometry.transform);
            }
            Physics.SyncTransforms();

            var surface = geometry.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.1f;
            surface.BuildNavMesh();
            if (surface.navMeshData == null)
                throw new InvalidOperationException("Battle NavMesh generation failed.");

            if (!StreetCombat)
            {
                var doorObject = new GameObject("Interactive door");
                doorObject.transform.SetParent(transform);
                doorObject.transform.position = new Vector3(0.3f, 0, 9.75f);
                var door = doorObject.AddComponent<PrototypeDoor>();
                door.Initialize(cover);
                lintel.transform.SetParent(doorObject.transform, true);
                leftJamb.transform.SetParent(doorObject.transform, true);
                rightJamb.transform.SetParent(doorObject.transform, true);
                doors.Add(door);
            }

            var lightObject = new GameObject("Sun");
            lightObject.transform.SetParent(transform);
            var sun = lightObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48, -30, 0);
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);

            DeploySquad();
            if (!StreetCombat)
            {
                Spawn("靶兵1", false, new Vector3(0, 0, 19), enemy, dark);
                Spawn("靶兵2", false, new Vector3(6, 0, 24), enemy, dark);
                Spawn("靶兵3", false, new Vector3(-6, 3.1f, 18), enemy, dark);
            }
            Simulation = new SquadSimulation(friends[0].State, friends[1].State, friends[2].State);
            Navigation = new SquadNavigation(friends);
            GameObject markerObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            markerObject.name = "Hold order marker";
            markerObject.transform.SetParent(transform);
            markerObject.GetComponent<Collider>().enabled = false;
            Destroy(markerObject.GetComponent<Collider>());
            markerObject.GetComponent<Renderer>().sharedMaterial = friendly;
            holdMarker = markerObject.transform;
            holdMarker.localScale = new Vector3(0.3f, 0.6f, 0.3f);
            markerObject.SetActive(false);
            CreateDefenseMarker();

            GameObject cameraObject = new GameObject("Player view");
            cameraObject.transform.SetParent(transform);
            view = cameraObject.AddComponent<Camera>();
            view.tag = "MainCamera";
            view.nearClipPlane = 0.06f;
            view.farClipPlane = 150;
            view.fieldOfView = 72;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.42f, 0.49f, 0.55f);
            cameraObject.AddComponent<AudioListener>();
            art.LightWorld(view, sun);
            if (StreetCombat) art.LightStreet(sun);
            feedback = gameObject.AddComponent<PrototypeFeedback>();
            feedback.Initialize(StreetCombat);
            foreach (PrototypeDoor interactiveDoor in doors) feedback.BindDoor(interactiveDoor);
            viewRifle = DetailedCharacters ? art.CreateServiceRifle(view.transform, fullerViewmodel: StreetCombat) :
                art.CreateRifle(view.transform, true);
            rifleRest = DetailedCharacters ? new Vector3(0.15f, -0.23f, 0.48f) :
                new Vector3(0.24f, -0.23f, 0.62f);
            viewRifle.localPosition = rifleRest;
            if (DetailedCharacters)
            {
                GameObject prefab = Resources.Load<GameObject>("Characters/NraFirstPersonArms");
                if (prefab == null) throw new InvalidOperationException("Prepare the reused first-person arms prefab.");
                GameObject model = Instantiate(prefab, viewRifle);
                model.transform.SetLocalPositionAndRotation(new Vector3(0, -1.58f, -0.52f), Quaternion.identity);
                viewArms = model.GetComponent<NraRifleman>();
                if (viewArms == null) throw new InvalidOperationException("The first-person arms have no humanoid grip driver.");
                viewArms.Initialize(art);
                if (StreetCombat)
                {
                    art.FitFirstPersonSleeves(viewArms.Animator);
                    art.ShadeFirstPersonHands(viewArms.Animator);
                }
                viewArms.BindFirstPersonRifle(viewRifle);
                foreach (Transform part in viewRifle.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = 9;
                viewmodelCamera = new GameObject("First person viewmodel camera").AddComponent<Camera>();
                viewmodelCamera.transform.SetParent(view.transform, false);
                viewmodelCamera.CopyFrom(view);
                viewmodelCamera.cullingMask = 1 << 9;
                viewmodelCamera.fieldOfView = StreetCombat ? 62 : 75;
                viewmodelCamera.nearClipPlane = 0.015f;
                viewmodelCamera.clearFlags = CameraClearFlags.Depth;
                viewmodelCamera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
                view.cullingMask &= ~(1 << 9);
                view.GetUniversalAdditionalCameraData().cameraStack.Add(viewmodelCamera);
            }
            SynchronizeControl();
            Physics.SyncTransforms();
            SetPause(true);
            notificationUntil = 20;
        }

        private void Update()
        {
            if (!IsReady) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (ReviewLauncher.Instance != null && ReviewLauncher.Instance.ControlsOpen)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame) ReviewLauncher.Instance.CloseControls();
                return;
            }
            if (keys == null || mouse == null)
            {
                SetPause(true);
                Report("需要连接键盘和鼠标。");
                return;
            }
            if (ShowcaseView)
            {
                if (keys.escapeKey.wasPressedThisFrame || keys.f2Key.wasPressedThisFrame) EndShowcase();
                return;
            }
            if (!StreetCombat && keys.f2Key.wasPressedThisFrame && !Simulation.IsCasualtyActive)
            { StartShowcase(); return; }
            if (keys.escapeKey.wasPressedThisFrame) SetPause(!Simulation.Paused);
            if (keys.f5Key.wasPressedThisFrame) { Restart(); return; }
            if (Simulation.Paused) return;
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                SetPause(true);
                return;
            }
            if (!Simulation.InputLocked && keys.yKey.wasPressedThisFrame) TryCycleControl();
            if (!Simulation.InputLocked && !controlled.State.IsDying && keys.tKey.wasPressedThisFrame)
            {
                if (AdvancingAttackers) Report("当前对战中战斗始终开启。");
                else
                {
                    CombatEnabled = !CombatEnabled;
                    Report(CombatEnabled ? "战斗已开启：双方均可射击。" : "战斗已关闭：敌兵仅作为被动靶标。");
                }
            }

            if (!Simulation.InputLocked)
                ReadPlayerInput(keys, mouse);
            else if (controlled != null) controlled.StopMoving();
            StepSimulation(Time.deltaTime);
        }

        public void StepSimulation(float seconds)
        {
            if (!IsReady || Simulation.Paused) return;
            foreach (SoldierActor actor in actors) actor.AdvanceFallenAge(seconds);
            for (int i = 0; i < friends.Count; i++)
            {
                Vector3 position = friends[i].transform.position;
                Simulation.SetMemberPosition(i, position.x, position.y, position.z);
            }
            Simulation.Tick(seconds);
            KillFeed.Advance(Simulation.Elapsed);
            SynchronizeControl();
            Navigation.Refresh((float)Simulation.Elapsed);
            for (int i = 0; i < actors.Count; i++)
            {
                SoldierActor actor = actors[i];
                if (!actor.Friendly) actor.State.Tick(seconds);
                actor.StepVisuals(seconds, actor == controlled && worldRifleAiming && !Simulation.InputLocked);
                if (actor != controlled && actor.State.IsAlive)
                {
                    SquadMoveOrder order = actor.Friendly && controlled != null ?
                        Navigation.GetOrder(actor) :
                        new SquadMoveOrder(AdvancingAttackers && !actor.Friendly ? MissionPoint : actor.transform.position,
                            actor.transform.forward, false, false);
                    actor.StepAi(this, order, seconds);
                }
                actor.RefreshVisuals(actor == controlled);
            }
            TrimExpiredFallenVisuals();
            StepGrenades(seconds);
            Simulation.Tick(0);
            SynchronizeControl();
            foreach (PrototypeDoor door in doors) door.Step(seconds);
            for (int i = traces.Count - 1; i >= 0; i--)
            {
                if (Time.time < traces[i].Until) continue;
                Destroy(traces[i].Line.gameObject);
                traces.RemoveAt(i);
            }
            if (Mission != null) StepMission(seconds);
            else if (Skirmish != null) StepSkirmish(seconds);
            else if (Simulation.Controlled == null && !Simulation.IsHandoffActive) SetPause(true);
        }

        private void TrimExpiredFallenVisuals()
        {
            int count = 0;
            foreach (SoldierActor actor in actors)
                if (actor.HasFallenVisual) count++;
            while (count > 120)
            {
                SoldierActor oldest = null;
                foreach (SoldierActor actor in actors)
                    if (actor.HasFallenVisual && actor.FallenAge >= SoldierActor.MinimumFallenLifetime &&
                        (oldest == null || actor.FallenAge > oldest.FallenAge))
                        oldest = actor;
                if (oldest == null) break;
                oldest.RemoveExpiredFallenVisual();
                count--;
            }
        }

        public bool WaitForDoor(SoldierActor actor, NavMeshAgent agent, NavMeshPath path,
            float seconds, out string status)
        {
            foreach (PrototypeDoor door in doors)
                if (door.WaitForPassage(actor, agent, path, seconds, out status)) return true;
            status = null;
            return false;
        }

        public void StartDefense()
        {
            if (!IsReady) throw new InvalidOperationException("The prototype must initialize before starting a defense drill.");
            ResetCombatEncounter();
            Mission = new DefenseMission();
            CombatEnabled = true;
            defenseMarker.SetActive(true);
            SynchronizeControl();
            Physics.SyncTransforms();
            SetPause(false);
            Report("防守演练：守住蓝色仓库圈。首波进攻将在 12 秒后开始。");
        }

        private void ResetCombatEncounter(bool skirmishAppearance = false)
        {
            SetPause(true);
            EndShowcase();
            ClearGrenades();
            controlled = null;
            foreach (SoldierActor actor in actors)
            {
                actor.gameObject.SetActive(false);
                Destroy(actor.gameObject);
            }
            actors.Clear();
            friends.Clear();
            feedback.ResetEncounter();
            KillFeed.Clear();
            foreach (ShotTrace trace in traces) Destroy(trace.Line.gameObject);
            traces.Clear();
            DeploySquad(skirmishAppearance);
            Simulation = new SquadSimulation(friends[0].State, friends[1].State, friends[2].State);
            Navigation = new SquadNavigation(friends);
            Mission = null;
            Skirmish = null;
            ObjectiveContested = false;
            focusedEnemy = null;
            holdMarker.gameObject.SetActive(false);
            defenseMarker.SetActive(false);
        }

        private void StepMission(float seconds)
        {
            int friendsInZone = 0;
            int enemiesInZone = 0;
            foreach (SoldierActor actor in actors)
            {
                if (!actor.State.IsAlive || Mathf.Abs(actor.transform.position.y - MissionPoint.y) > 1) continue;
                Vector3 offset = actor.transform.position - MissionPoint;
                offset.y = 0;
                if (offset.sqrMagnitude > DefenseRadius * DefenseRadius) continue;
                if (actor.Friendly) friendsInZone++;
                else enemiesInZone++;
            }
            ObjectiveContested = friendsInZone > 0 && enemiesInZone > 0;
            DefensePhase before = Mission.Phase;
            Mission.Tick(seconds, LivingFriends, LivingEnemies, friendsInZone, enemiesInZone);
            if (Mission.NeedsWave)
            {
                for (int i = 0; i < Mission.WaveSize; i++)
                {
                    Vector3 spawn = StreetCombat ? new Vector3(-6 + i * 0.8f, 0, 24 + i % 2 * 1.5f) :
                        new Vector3(-12 + 24f * i / (Mission.WaveSize - 1), 0, 25 - i % 2 * 1.5f);
                    Spawn($"敌军{Mission.CurrentWave}-{i + 1}", false,
                        spawn, enemyUniform, equipment);
                }
                Mission.ConfirmWaveSpawned();
                Physics.SyncTransforms();
                feedback.WaveSignal();
                Report($"第 {Mission.CurrentWave}/{DefenseMission.WaveCount} 波进攻：{Mission.WaveSize}名敌军正在接近。");
            }
            if (Mission.Finished && !Simulation.IsCasualtyActive)
            {
                SetPause(true);
                Report(Mission.Phase == DefensePhase.Won ? "防守演练完成。" : MissionResult);
            }
            else if (before == DefensePhase.Assault && Mission.Phase == DefensePhase.Regrouping)
                Report("本波已清除。还有 8 秒可装填并调整位置。");
        }

        private int CountLiving(bool friendly)
        {
            int count = 0;
            foreach (SoldierActor actor in actors)
                if (actor.Friendly == friendly && actor.State.IsAlive) count++;
            return count;
        }

        public string MissionResult => Mission == null ? "" :
            Mission.Phase == DefensePhase.Won ? "已挡住全部三波进攻，仓库守住了。" :
            Mission.Failure == DefenseFailure.SquadLost ? "三名小队成员已全部阵亡。" :
            Mission.Failure == DefenseFailure.PositionOverrun ? "敌军已占领无人防守的仓库据点。" :
            Mission.Failure == DefenseFailure.TimeExpired ? "未能在三分钟内清除全部进攻。" : "";

        private void CreateDefenseMarker()
        {
            defenseMarker = new GameObject("Defense drill depot boundary");
            defenseMarker.transform.SetParent(transform);
            defenseMarker.transform.position = MissionPoint + Vector3.up * 0.08f;
            var line = defenseMarker.AddComponent<LineRenderer>();
            line.sharedMaterial = MakeMaterial("Depot blue", new Color(0.15f, 0.7f, 1));
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 64;
            line.startWidth = line.endWidth = 0.09f;
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI * 2 / 64;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * DefenseRadius);
            }
            defenseMarker.SetActive(false);
        }

        private void LateUpdate()
        {
            if (ShowcaseView)
            {
                Vector3 position = showcaseIndex == 0 ? new Vector3(10, 2.1f, -14) :
                    showcaseIndex == 1 ? new Vector3(-11.6f, 1.75f, 21) :
                    showcaseIndex == 2 ? new Vector3(-3.2f, 1.12f, 0.8f) :
                    showcaseIndex == 3 ? new Vector3(5.2f, 1.62f, 8.2f) : new Vector3(1.35f, 1.8f, 6);
                Vector3 target = showcaseIndex == 0 ? new Vector3(-3, 4.2f, 18) :
                    showcaseIndex == 1 ? new Vector3(1, 5, 29) :
                    showcaseIndex == 2 ? new Vector3(-4.3f, 0.75f, 3) :
                    showcaseIndex == 3 ? new Vector3(6, 1.5f, 10) : new Vector3(1.35f, 1, 10);
                view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
                return;
            }
            if (view == null) return;
            if (controlled == null)
            {
                viewRifle.gameObject.SetActive(false);
                return;
            }
            view.transform.SetPositionAndRotation(controlled.Eye,
                controlled.transform.rotation * Quaternion.Euler(controlled.Pitch, 0, 0));
            feedback.Observe(controlled, Time.deltaTime);
            viewRifle.gameObject.SetActive(!Simulation.IsHandoffActive && controlled.State.IsAlive);
            RefreshRifleView();
        }

        public void StartShowcase()
        {
            if (StreetCombat)
            {
                Report("精细街区预览暂不支持固定机位，请使用第一人称观察。");
                return;
            }
            if (Simulation.IsCasualtyActive)
            {
                Report("请等待阵亡接管结束后再进入场景展示。");
                return;
            }
            SetPause(true);
            ShowcaseView = true;
            showcaseIndex = 0;
            view.fieldOfView = 60;
            viewRifle.gameObject.SetActive(false);
        }

        public void NextShowcase() => showcaseIndex = (showcaseIndex + 1) % 5;

        public void EndShowcase()
        {
            ShowcaseView = false;
            if (view != null) view.fieldOfView = 72;
            if (viewRifle != null) viewRifle.gameObject.SetActive(true);
        }

        private void ReadPlayerInput(Keyboard keys, Mouse mouse)
        {
            if (requireNeutralInput)
            {
                if (!keys.wKey.isPressed && !keys.sKey.isPressed && !keys.aKey.isPressed &&
                    !keys.dKey.isPressed && !keys.leftShiftKey.isPressed &&
                    !mouse.leftButton.isPressed && !mouse.rightButton.isPressed)
                    requireNeutralInput = false;
                controlled.StopMoving();
                return;
            }
            bool aimRequested = mouse.rightButton.isPressed;
            AimRifle(aimRequested);
            bool aiming = isAiming;
            Vector2 look = mouse.delta.ReadValue() * (Controls?.Current ?? LookPreferences.Default).DegreesPerPixel(aiming);
            controlled.transform.Rotate(0, look.x, 0);
            controlled.Pitch = Mathf.Clamp(controlled.Pitch - look.y, -80, 80);
            if (controlled.State.IsDying)
            {
                controlled.StopMoving();
                xPressedAt = -1;
                AimRifle(aimRequested);
                ReadFireInput(mouse);
                return;
            }
            if (keys.leftCtrlKey.wasPressedThisFrame)
                ChangeStance(controlled.State.Stance == Stance.Crouching ? Stance.Standing : Stance.Crouching);
            if (keys.zKey.wasPressedThisFrame)
                ChangeStance(controlled.State.Stance == Stance.Prone ? Stance.Standing : Stance.Prone);
            float forward = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
            float right = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
            var state = controlled.State;
            bool sprint = keys.leftShiftKey.isPressed && forward > 0 && !aimRequested && !keys.cKey.isPressed &&
                !state.Weapon.IsReloading && !state.Weapon.IsCycling && !state.Weapon.ReloadQueued &&
                !state.IsFatigued && state.Stamina > 0 && !mouse.leftButton.isPressed;
            if (sprint && state.Stance != Stance.Standing)
            {
                sprint = controlled.TrySetStance(Stance.Standing);
                if (!sprint) Report("上方空间不足，暂时无法站起冲刺");
            }
            float speed = state.Stance == Stance.Prone ? 0.55f : state.Stance == Stance.Crouching ? 1.35f :
                aiming ? 1.5f : keys.cKey.isPressed ? 1.75f : sprint ? 4.1f : 2.7f;
            if (forward < 0) speed *= 0.8f;
            bool slowWalking = keys.cKey.isPressed && !aiming && state.Stance == Stance.Standing;
            state.IsSprinting = sprint;
            controlled.MovePlayer(Vector3.ClampMagnitude(
                controlled.transform.forward * forward + controlled.transform.right * right, 1), speed, Time.deltaTime, slowWalking);
            // Move the eye before ray queries; LateUpdate alone would fire from last frame's camera.
            view.transform.SetPositionAndRotation(controlled.Eye,
                controlled.transform.rotation * Quaternion.Euler(controlled.Pitch, 0, 0));
            AimRifle(aimRequested);
            if (keys.rKey.wasPressedThisFrame)
            {
                WeaponResult? result = Simulation.ReloadControlled();
                Report(result == WeaponResult.Full ? "弹仓已满。" : "已请求装填。");
            }
            ReadFireInput(mouse);
            if (Skirmish != null && keys.gKey.wasPressedThisFrame) TryThrowGrenade();
            if (keys.xKey.wasPressedThisFrame) xPressedAt = Time.unscaledTime;
            if (keys.xKey.wasReleasedThisFrame && xPressedAt >= 0)
            {
                if (Time.unscaledTime - xPressedAt > 0.45f)
                {
                    OrderFollow();
                }
                else TryIssueContextOrder();
                xPressedAt = -1;
            }
            if (keys.fKey.wasPressedThisFrame)
            {
                PrototypeDoor door = LookedAtDoor();
                if (door != null)
                {
                    door.Toggle(controlled.transform.position);
                    Report(door.OpenRequested ? "已请求开门。" : "已请求关门。");
                }
                else Report("请在三米内看向门框或门扇。");
            }
        }

        private PrototypeDoor LookedAtDoor()
        {
            if (!IsReady || Simulation.Paused || Simulation.InputLocked ||
                controlled.State.IsDying || ShowcaseView || view == null) return null;
            return Physics.Raycast(view.transform.position, view.transform.forward,
                out RaycastHit hit, 3, ~0, QueryTriggerInteraction.Ignore) ?
                hit.collider.GetComponentInParent<PrototypeDoor>() : null;
        }

        private void ReadFireInput(Mouse mouse)
        {
            if (!mouse.leftButton.wasPressedThisFrame) return;
            WeaponResult? result = TryFireControlled();
            if (result != WeaponResult.Accepted && !MuzzleBlocked)
                Report(result.HasValue ? WeaponMessage(result.Value) :
                    !string.IsNullOrEmpty(ShotRestriction) ? ShotRestriction :
                    "当前无法开火：接管未结束，或最后一枪已用尽。");
        }

        private void ChangeStance(Stance stance)
        {
            if (!controlled.TrySetStance(stance)) Report("头顶空间不足，无法站起。");
        }

        private void SynchronizeControl()
        {
            SoldierActor next = Simulation.ControlledIndex < 0 ? null : friends[Simulation.ControlledIndex];
            if (next == controlled) return;
            if (controlled != null) controlled.SetControlled(false);
            controlled = next;
            if (controlled != null) controlled.SetControlled(true);
            if (feedback != null) feedback.ResetControl();
            Navigation.ChangeLeader(controlled);
            requireNeutralInput = true;
            isAiming = false;
            requestedAim = false;
            worldRifleAiming = false;
            cycleStartedAimed = false;
            firstPersonCycleEndsAt = double.NegativeInfinity;
            MuzzleBlocked = false;
            xPressedAt = -1;
            if (view != null) view.fieldOfView = 72;
            if (viewRifle != null) viewRifle.localPosition = rifleRest;
        }

        public bool TryCycleControl()
        {
            if (!Simulation.SelectNext()) return false;
            SynchronizeControl();
            return true;
        }

        public bool TryIssueContextOrder()
        {
            if (!IsReady) throw new InvalidOperationException("The prototype must initialize before issuing an order.");
            if (!CanIssueContextOrder)
            {
                Report("当前无法下达小队命令。");
                return false;
            }
            if (TryGetContextHit(out RaycastHit hit))
            {
                SoldierActor target = hit.collider.GetComponentInParent<SoldierActor>();
                if (target == null) return TryOrderHold(hit.point);
                if (ContextEnemy(hit) == null)
                {
                    Report("准星未指向有效敌兵，原命令保持不变。");
                    return false;
                }
                focusedEnemy = target;
                Report($"小队命令：集火敌兵（{target.State.Name}），仍需各自实际目视目标。");
                return true;
            }
            Vector3 fallback = view.transform.position + view.transform.forward * 45;
            if (!Physics.Raycast(fallback, Vector3.down, out RaycastHit ground,
                controlled.EyeHeight + 0.6f, 1, QueryTriggerInteraction.Ignore))
            {
                Report("标记位置无法通行：前方45米没有同层可到达的地面。");
                return false;
            }
            return TryOrderHold(ground.point);
        }

        public bool TryOrderHold(Vector3 point)
        {
            if (!Navigation.TryHold(point))
            {
                Report("标记位置无法通行：请瞄准目标楼层上可到达的地面。");
                return false;
            }
            focusedEnemy = null;
            holdMarker.position = Navigation.HoldPoint + Vector3.up * 0.6f;
            holdMarker.gameObject.SetActive(true);
            Report("小队命令：前往绿色标记并守住。");
            return true;
        }

        public void OrderFollow()
        {
            focusedEnemy = null;
            Navigation.Follow();
            holdMarker.gameObject.SetActive(false);
            Report("小队命令：跟随。");
        }

        public void ResolveShot(SoldierActor shooter, Vector3 origin, Vector3 direction)
        {
            feedback.Shot(shooter, controlled);
            bool playerShot = shooter == controlled;
            ServiceRifleAction worldAction = shooter.WorldRifleAction;
            bool showPlayerWorldShot = playerShot && shooter.WorldModelVisible && worldAction != null;
            ServiceRifleAction action = playerShot && !showPlayerWorldShot && viewRifle != null
                ? viewRifle.GetComponent<ServiceRifleAction>() : worldAction;
            Vector3 end = origin + direction * RifleShotRange;
            if (RaycastShot(origin, direction, out RaycastHit hit))
            {
                end = hit.point;
                SoldierActor victim = hit.collider.GetComponentInParent<SoldierActor>();
                if (victim != null && victim.Friendly != shooter.Friendly &&
                    victim.TakeShotDamage(AdvancingAttackers && !shooter.Friendly ? 35 : 100, direction))
                {
                    if (shooter == controlled) feedback.Hit();
                    if (victim == controlled) feedback.Damage();
                    if (victim.State.Health == 0)
                        KillFeed.Record(shooter.State.Name, victim.State.Name, shooter.Friendly, Simulation.Elapsed);
                    Report($"{shooter.State.Name} 命中 {victim.State.Name}。");
                }
            }
            GameObject trace = new GameObject("Shot");
            trace.transform.SetParent(transform);
            var line = trace.AddComponent<LineRenderer>();
            line.sharedMaterial = tracerMaterial;
            line.startWidth = 0.025f;
            line.endWidth = 0.01f;
            line.positionCount = 2;
            // The body and viewmodel have different muzzles but share the same impact.
            line.SetPosition(0, showPlayerWorldShot ? shooter.Muzzle : origin);
            line.SetPosition(1, end);
            traces.Add(new ShotTrace { Line = line, Until = Time.time + 0.08f });
            if (showPlayerWorldShot) shooter.RefinedVisual.PlayCombatRecoil();
            if (action != null) action.PlayMuzzleEffects(showPlayerWorldShot ? line : null);
        }

        public void SetPause(bool pause)
        {
            if (Simulation == null) return;
            if (!pause && (Mission != null && Mission.Finished || Skirmish != null && Skirmish.Finished) &&
                !Simulation.IsCasualtyActive) return;
            Simulation.SetPaused(pause);
            Time.timeScale = pause ? 0 : 1;
            Cursor.lockState = pause ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = pause;
            requireNeutralInput = true;
            xPressedAt = -1;
            requestedAim = false;
            isAiming = false;
            worldRifleAiming = false;
            cycleStartedAimed = false;
            if (pause && controlled != null && !controlled.State.Weapon.IsCycling)
                firstPersonCycleEndsAt = double.NegativeInfinity;
            if (view != null) view.fieldOfView = 72;
            foreach (SoldierActor actor in actors) actor.StopMoving();
            if (feedback != null) feedback.SetPaused(pause);
        }

        public void Restart()
        {
            if (Skirmish != null) { StartSkirmish(); return; }
            if (Mission != null) { StartDefense(); return; }
            ReturnToSandbox();
        }

        public void ReturnToSandbox()
        {
            if (StreetCombat && ReviewLauncher.Instance != null)
            {
                ReviewLauncher.Instance.Open(ReviewMode.Sandbox);
                return;
            }
            Time.timeScale = 1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void Report(string message)
        {
            notification = message;
            notificationUntil = Time.unscaledTime + 4;
        }

        public string Notification => Time.unscaledTime <= notificationUntil ? notification : "";
        public string FatalError => fatalError;
        public string Order => FocusTarget != null ? "FOCUS" : Navigation.Holding ? "HOLD" : "FOLLOW";
        public string OrderLabel => FocusTarget != null ? "集火敌兵" : Navigation.Holding ? "守点" : "跟随";

        private static string WeaponMessage(WeaponResult result)
        {
            switch (result)
            {
                case WeaponResult.Accepted: return "操作已接受。";
                case WeaponResult.Cycling: return "正在拉栓，请稍候。";
                case WeaponResult.Reloading: return "正在装填，请稍候。";
                case WeaponResult.Full: return "弹仓已满。";
                case WeaponResult.Empty: return "弹仓已空，请装填。";
                default: throw new ArgumentOutOfRangeException(nameof(result));
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SetPause(true);
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;
        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            fatalError = message;
            SetPause(true);
        }

        private void OnDestroy()
        {
            foreach (Material material in materials) if (material != null) Destroy(material);
        }

        private SoldierActor Spawn(string actorName, bool friendly, Vector3 position, Material uniform, Material dark,
            bool skirmishAppearance = false, int skirmishUniformSlot = 0)
        {
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1, NavMesh.AllAreas))
                throw new InvalidOperationException($"No NavMesh at spawn {actorName}: {position}.");
            GameObject actorObject = new GameObject(actorName);
            actorObject.transform.SetParent(transform);
            actorObject.transform.position = hit.position;
            var actor = actorObject.AddComponent<SoldierActor>();
            actor.Initialize(actorName, friendly, uniform, dark, art);
            if (DetailedCharacters) actor.EnableRefinedVisual(skirmishAppearance, skirmishUniformSlot);
            actor.SetNavigationPriority((friendly ? 30 : 60) + actors.Count);
            actors.Add(actor);
            return actor;
        }

        private void DeploySquad(bool skirmishAppearance = false)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 position = StreetCombat ? new Vector3(5.25f + i * 0.9f, 0.12f, 4 + i % 2 * 1.5f) :
                    i == 0 ? new Vector3(0, 0, -9) : new Vector3(i == 1 ? -2 : 2, 0, -11);
                SoldierActor actor = Spawn($"0{i + 1}号步枪兵", true, position, friendlyUniform, equipment,
                    skirmishAppearance, skirmishUniformSlot: i);
                if (StreetCombat) actor.transform.rotation = Quaternion.Euler(0, 180, 0);
                friends.Add(actor);
            }
        }

        private Material MakeMaterial(string materialName, Color color)
        {
            Shader shader = litShader != null ? litShader : Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader is missing. Run Shanhe > Prepare prototype.");
            var material = new Material(shader) { name = materialName };
            material.SetColor("_BaseColor", color);
            materials.Add(material);
            return material;
        }

        private static GameObject Box(Transform parent, string boxName, Vector3 center, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = boxName;
            box.transform.SetParent(parent);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }
    }
}
