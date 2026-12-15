using System;
using System.Collections.Generic;
using Shanhe.Core;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed class NanjingRouteStudy : MonoBehaviour
    {
        internal const float StandingEyeHeight = 1.65f;
        private List<PrototypeDoor> doors;
        private NavMeshData navigation;
        private NavMeshPath guidePath;
        private Vector3 guideOrigin;
        private int guidedStop = -1;
        private NanjingStage guidedStage;
        private Camera view;
        private Transform ferry;
        private Transform gangway;
        private float departure;
        private float elapsed;
        private bool paused = true;
        private bool started;
        private bool captureRequested;
        private bool firingHeld;
        private bool logFirstMovement;
        private bool overview;
        private float yaw = 180f;
        private float pitch;
        private float verticalSpeed;
        private Font font;
        private GUIStyle label;
        private GUIStyle button;

        public CharacterController Walker { get; private set; }
        public NanjingFirefight Firefight { get; private set; }
        public NanjingCampaign Campaign { get; private set; }
        public bool IsReady { get; private set; }
        public bool LostFooting { get; private set; }
        public int StopsReached { get; private set; }
        public bool RouteComplete => StopsReached == SurveyStops.Length;
        public bool HasManifest { get; private set; }
        public bool Departing { get; private set; }
        public bool Evacuated { get; private set; }

        private void Start()
        {
            font = Resources.Load<Font>("Fonts/NotoSerifCJKtc-Regular");
            if (font == null) throw new InvalidOperationException("The bundled Chinese review font is missing.");

            var art = gameObject.AddComponent<PrototypeArt>();
            art.Initialize();
            var geometry = new GameObject("Nanjing physical map");
            geometry.transform.SetParent(transform, false);
            var dynamicDoors = new GameObject("Nanjing dwelling doors");
            dynamicDoors.transform.SetParent(transform, false);
            doors = art.BuildNanjingRoute(geometry.transform, dynamicDoors.transform, out ferry, out gangway);
            Physics.SyncTransforms();
            var surface = geometry.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.18f;
            surface.BuildNavMesh();
            navigation = surface.navMeshData;
            if (navigation == null) throw new InvalidOperationException("Nanjing navigation could not be built.");
            guidePath = new NavMeshPath();

            var player = new GameObject("Nanjing route walker") { layer = 8 };
            player.transform.SetParent(transform, false);
            player.transform.SetPositionAndRotation(FromSource(SurveyStart), Quaternion.Euler(0, yaw, 0));
            Walker = player.AddComponent<CharacterController>();
            Walker.height = 1.76f;
            Walker.radius = 0.28f;
            Walker.center = Vector3.up * 0.88f;
            Walker.stepOffset = 0.29f;
            Walker.slopeLimit = 45f;
            Walker.skinWidth = 0.025f;

            var cameraObject = new GameObject("Nanjing player view") { tag = "MainCamera" };
            view = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            view.nearClipPlane = 0.06f;
            view.farClipPlane = 620f;
            view.fieldOfView = 65f;
            SetWalkerView();

            var sunObject = new GameObject("Nanjing daylight");
            sunObject.transform.SetParent(transform, false);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            art.LightNanjing(view, sun);
            Firefight = gameObject.AddComponent<NanjingFirefight>();
            Firefight.Initialize(art, Walker, view);
            Campaign = new NanjingCampaign();
            var sound = gameObject.AddComponent<NanjingAmbience>();
            sound.Initialize(Walker);
            IsReady = true;
            Pause();
        }

        private void Update()
        {
            if (!IsReady) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys != null && keys.f5Key.wasPressedThisFrame) { RestartWalk(); return; }
            if (Departing)
            {
                if (keys?.escapeKey.wasPressedThisFrame == true) { Pause(); return; }
                if (paused && keys?.enterKey.wasPressedThisFrame == true) ResumeWalk();
                AdvanceFerry(Time.deltaTime);
                return;
            }
            if (Evacuated || Campaign.Stage == NanjingStage.GateOverrun ||
                Campaign.Stage == NanjingStage.DockOverrun) return;
            if (keys != null && keys.mKey.wasPressedThisFrame && !LostFooting && Firefight.Health > 0)
            {
                if (overview) SetWalkerView();
                else ShowOverview();
                Pause();
                return;
            }
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                if (overview) SetWalkerView();
                Pause();
                return;
            }
            float forward = (keys?.wKey.isPressed == true ? 1f : 0f) - (keys?.sKey.isPressed == true ? 1f : 0f);
            float right = (keys?.dKey.isPressed == true ? 1f : 0f) - (keys?.aKey.isPressed == true ? 1f : 0f);
            if (paused)
            {
                if (!started && keys != null)
                {
                    if (keys.digit1Key.wasPressedThisFrame) SelectDeployment(NanjingRole.Rifleman);
                    if (keys.digit2Key.wasPressedThisFrame) SelectDeployment(NanjingRole.Assault);
                    if (keys.digit3Key.wasPressedThisFrame) SelectDeployment(NanjingRole.MachineGunner);
                    if (keys.digit4Key.wasPressedThisFrame) SelectDeployment(NanjingRole.Mortarman);
                }
                if (keys?.enterKey.wasPressedThisFrame == true ||
                    (!started && !overview && (forward != 0 || right != 0))) ResumeWalk();
                if (paused) return;
            }

            // Mouse capture affects looking and shooting, never walking.
            bool click = mouse?.leftButton.wasPressedThisFrame == true;
            bool capturing = captureRequested || (click && Cursor.lockState != CursorLockMode.Locked);
            captureRequested = false;
            if (capturing && mouse != null) Cursor.lockState = CursorLockMode.Locked;
            bool canUseMouse = !capturing && mouse != null && Cursor.lockState == CursorLockMode.Locked;
            firingHeld = canUseMouse && mouse.leftButton.isPressed && (click || firingHeld);
            Vector2 pixels = canUseMouse ? mouse.delta.ReadValue() : Vector2.zero;
            Vector2 look = pixels *
                (ReviewLauncher.Instance?.Controls.Current ?? LookPreferences.Default).DegreesPerPixel(false);
            if (keys?.digit1Key.wasPressedThisFrame == true) Firefight.SelectPrimaryWeapon();
            if (keys?.digit2Key.wasPressedThisFrame == true) Firefight.SelectMortar();
            bool moving = forward != 0f || right != 0f;
            if (keys?.bKey.wasPressedThisFrame == true) Firefight.ToggleBrace(moving, yaw, pitch);
            yaw = Mathf.Repeat(yaw + look.x, 360f);
            if (!Firefight.AdjustMortarRange(pixels.y)) pitch = Mathf.Clamp(pitch - look.y, -79f, 79f);
            Firefight.UpdateBrace(moving, Time.deltaTime, ref yaw, ref pitch);
            Walker.transform.rotation = Quaternion.Euler(0, yaw, 0);
            view.transform.localPosition = Vector3.up * (StandingEyeHeight + Firefight.ViewEyeOffset);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            elapsed += Time.deltaTime;
            if (keys?.fKey.wasPressedThisFrame == true && !TryDepart() && !TryCollectManifest() &&
                LookAtDoor() is PrototypeDoor door) door.Toggle(Walker.transform.position);
            if (Departing) return;
            foreach (PrototypeDoor interactive in doors) interactive.Step(Time.deltaTime);
            Vector3 direction = Walker.transform.forward * forward + Walker.transform.right * right;
            bool running = keys?.leftShiftKey.isPressed == true && direction.sqrMagnitude > 0;
            Vector3 before = Walker.transform.position;
            MoveWalker(direction.normalized * (running ? 1.6f : 1f), Time.deltaTime);
            if (logFirstMovement && direction.sqrMagnitude > 0 && Time.deltaTime > 0)
            {
                Vector3 delta = Walker.transform.position - before;
                Debug.Log($"Nanjing movement: WASD=({right}, {forward}), focused={Application.isFocused}, " +
                    $"cursor={Cursor.lockState}, horizontal displacement={new Vector2(delta.x, delta.z).magnitude:F3} m.");
                logFirstMovement = false;
            }
            Firefight.PoseView(canUseMouse && mouse.rightButton.isPressed, running, Time.deltaTime,
                direction.sqrMagnitude > 0);
            AdvanceCombat(Time.deltaTime);
            if (paused) return;
            if (firingHeld && (Firefight.Automatic || click)) Firefight.TryFire();
            if (keys?.rKey.wasPressedThisFrame == true) Firefight.TryReload();
            UpdateGuide();
        }

        public void AdvanceCombat(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!IsReady || paused || seconds == 0) return;
            Firefight.Step(seconds);
            if (Firefight.Health == 0) { Pause(); return; }
            AdvanceCampaign(seconds);
        }

        public void AdvanceCampaign(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!IsReady || paused || seconds == 0) return;
            if (Campaign.Stage == NanjingStage.Withdrawal && NearDock()) Campaign.ReachDock();
            Vector3 feet = Walker.transform.position;
            bool playerOnGround = Walker.enabled && Firefight.Health > 0 && !LostFooting;
            bool atGate = playerOnGround && Mathf.Abs(feet.y) < 2.5f && WithinHorizontal(feet, GateDefensePoint, 2.6f);
            bool atDock = playerOnGround && WithinHorizontal(feet, DockDefensePoint, 15f);
            Campaign.Advance(seconds,
                atGate || Firefight.CountAt(true, GateDefensePoint, 2.6f, 2.5f) > 0,
                Firefight.CountAt(false, GateDefensePoint, 2.6f, 2.5f) > 0,
                atDock || Firefight.CountAt(true, DockDefensePoint, 15f) > 0,
                Firefight.CountAt(false, DockDefensePoint, 15f) > 0,
                Firefight.OpeningCrowdResolved);
            Firefight.CampaignStage = Campaign.Stage;
            Firefight.GateAssaultStarted = Campaign.AssaultStarted;
            if (Campaign.Stage == NanjingStage.GateOverrun || Campaign.Stage == NanjingStage.DockOverrun) Pause();
        }

        public void MoveWalker(Vector3 direction, float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!IsReady || LostFooting || Departing || Evacuated || Firefight.Health == 0 || seconds == 0) return;
            direction.y = 0;
            float speed = Mathf.Min(direction.magnitude, 1.6f) * 2.8f;
            if (Walker.isGrounded && verticalSpeed < 0) verticalSpeed = -2f;
            verticalSpeed -= 17f * seconds;
            Walker.Move((direction.normalized * speed + Vector3.up * verticalSpeed) * seconds);
            Vector3 p = Walker.transform.position;
            if (p.y < -2.35f || p.x < -MaxX - 1 || p.z < MinZ - 1 || p.z > MaxZ + 1)
            {
                LostFooting = true;
                Pause();
                return;
            }

            if (RouteComplete) return;
            var stop = SurveyStops[StopsReached];
            Vector3 delta = p - FromSource(stop.position);
            if (Mathf.Abs(delta.y) < 1.15f && delta.x * delta.x + delta.z * delta.z < stop.radius * stop.radius)
                StopsReached++;
            if (Campaign.Stage == NanjingStage.Withdrawal && NearDock()) Campaign.ReachDock();
        }

        private bool NearDock() => Walker.enabled && Firefight.Health > 0 && !LostFooting &&
            DockApproachReached(Walker.transform.position);

        private bool At(Vector3 point, float radius)
        {
            Vector3 offset = Walker.transform.position - point;
            return Mathf.Abs(offset.y) < 0.9f && offset.x * offset.x + offset.z * offset.z < radius * radius;
        }

        public bool TryCollectManifest()
        {
            if (!IsReady || HasManifest || LostFooting || Departing || Evacuated || Firefight.Health == 0 ||
                !At(FromSource(ManifestDesk), 2.45f))
                return false;
            HasManifest = true;
            guidedStop = -1;
            return true;
        }

        public bool TryDepart()
        {
            if (!IsReady || paused || Departing || Evacuated || LostFooting || Firefight.Health == 0 ||
                Campaign.Stage != NanjingStage.Boarding ||
                !AtFerryControls()) return false;
            Departing = true;
            Walker.enabled = false;
            Walker.transform.SetParent(ferry, true);
            gangway.gameObject.SetActive(false);
            Firefight.SetPlaying(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return true;
        }

        public void AdvanceFerry(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!Departing || paused || seconds == 0) return;
            float next = Mathf.Min(6f, departure + seconds);
            if (next < 6f)
            {
                AdvanceCampaign(seconds);
                if (Campaign.Stage == NanjingStage.DockOverrun)
                {
                    Departing = false;
                    return;
                }
            }
            departure = next;
            float t = departure / 6f;
            ferry.SetPositionAndRotation(FromSource(FerryMooring + new Vector3(-30 * t * t,
                0.035f * Mathf.Sin(t * Mathf.PI * 4), 6 * t * t)), FromSource(Quaternion.Euler(0, t * 17f, 0)));
            if (departure < 6f) return;
            Departing = false;
            Evacuated = true;
            Campaign.Board();
            Pause();
        }

        public void ShowOverview()
        {
            if (!IsReady || LostFooting || Departing || Evacuated || Firefight.Health == 0) return;
            overview = true;
            view.transform.SetParent(transform, false);
            view.orthographic = true;
            view.orthographicSize = Mathf.Max(178f, 245f / view.aspect);
            view.transform.SetPositionAndRotation(FromSource(new Vector3(-10f, 260f, -10f)), Quaternion.Euler(90f, 180f, 0));
            RenderSettings.fog = false;
            Pause();
        }

        private void UpdateGuide()
        {
            if (LostFooting || Departing || Evacuated) return;
            Vector3 position = Walker.transform.position;
            if (guidedStop == StopsReached && guidedStage == Campaign.Stage &&
                (position - guideOrigin).sqrMagnitude < 0.75f * 0.75f) return;
            guidedStop = StopsReached;
            guidedStage = Campaign.Stage;
            guideOrigin = position;
            guidePath.ClearCorners();
            if (NavMesh.SamplePosition(position, out NavMeshHit origin, 0.9f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(Objective.position, out NavMeshHit target, 0.9f, NavMesh.AllAreas))
                NavMesh.CalculatePath(origin.position, target.position, NavMesh.AllAreas, guidePath);
        }

        private bool AtFerryControls()
        {
            Vector3 controls = FromSource(FerryDeck);
            return Walker.transform.position.x > controls.x - 0.43f && At(controls, 1.65f);
        }

        private (string label, Vector3 position) Objective => Campaign.Stage switch
        {
            NanjingStage.GateDefense => ("守住中華門第二道門", GateDefensePoint),
            NanjingStage.Withdrawal => ("撤往上新河渡口", FromSource(new Vector3(-179f, DockDeck, DockZ))),
            NanjingStage.DockDefense => ("守住上新河渡口", DockDefensePoint),
            _ => ("沿跳板登船", FromSource(FerryDeck))
        };

        private void SetWalkerView()
        {
            if (overview) RenderSettings.fog = true;
            overview = false;
            view.orthographic = false;
            view.transform.SetParent(Walker.transform, false);
            view.transform.localPosition = Vector3.up * StandingEyeHeight;
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        public void RestartWalk()
        {
            if (!IsReady) return;
            ResetWalker(FromSource(SurveyStart), 180f);
            ferry.SetPositionAndRotation(FromSource(FerryMooring), Quaternion.identity);
            gangway.gameObject.SetActive(true);
            Physics.SyncTransforms();
            StopsReached = 0;
            HasManifest = Departing = Evacuated = false;
            started = false;
            elapsed = departure = 0;
            Campaign = new NanjingCampaign();
            Firefight.ResetFirefights();
            Firefight.CampaignStage = Campaign.Stage;
            Firefight.GateAssaultStarted = false;
            Firefight.ResetOpeningCrowd();
        }

        public void Recover()
        {
            if (!IsReady || (!LostFooting && Firefight.Health > 0)) return;
            if (Campaign.Stage == NanjingStage.DockDefense || Campaign.Stage == NanjingStage.Boarding)
            {
                StopsReached = 10;
                ResetWalker(FromSource(new Vector3(-179, DockDeck, DockZ)), 90);
            }
            else if (StopsReached >= 5)
            {
                StopsReached = 5;
                ResetWalker(new Vector3(0, 0.03f, -29.2f), 180);
            }
            else
            {
                StopsReached = 0;
                ResetWalker(FromSource(SurveyStart), 180);
            }
            Firefight.ResetFirefights(Firefight.PlayerRole);
        }

        private void ResetWalker(Vector3 position, float face)
        {
            Walker.enabled = false;
            Walker.transform.SetParent(transform, true);
            yaw = face;
            pitch = verticalSpeed = 0f;
            Walker.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            Walker.enabled = true;
            guidedStop = -1;
            guidePath.ClearCorners();
            LostFooting = false;
            SetWalkerView();
            Pause();
        }

        private PrototypeDoor LookAtDoor()
        {
            if (!Physics.Raycast(view.transform.position, view.transform.forward, out RaycastHit hit, 3f,
                    ~0, QueryTriggerInteraction.Ignore)) return null;
            return hit.collider.GetComponentInParent<PrototypeDoor>();
        }

        public void ResumeWalk()
        {
            if (!IsReady || LostFooting || Evacuated || Firefight.Health == 0 ||
                Campaign.Stage == NanjingStage.GateOverrun || Campaign.Stage == NanjingStage.DockOverrun) return;
            if (Departing)
            {
                paused = false;
                return;
            }
            SetWalkerView();
            paused = false;
            started = true;
            captureRequested = true;
            logFirstMovement = true;
            Firefight.SetPlaying(true);
            Firefight.PoseView(false, false, 0);
            Debug.Log($"Nanjing controls active: focused={Application.isFocused}, " +
                $"keyboard={Keyboard.current != null}, mouse={Mouse.current != null}.");
        }

        public bool SelectDeployment(NanjingRole role)
        {
            if (!IsReady || started || !paused || Evacuated || LostFooting || Firefight.Health == 0 ||
                role != NanjingRole.Rifleman && role != NanjingRole.Assault &&
                role != NanjingRole.MachineGunner && role != NanjingRole.Mortarman) return false;
            if (Firefight.PlayerRole != role) Firefight.ChangePreviewDeployment(role);
            return true;
        }

        private void Pause()
        {
            paused = true;
            captureRequested = firingHeld = false;
            if (Firefight != null) Firefight.SetPlaying(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            if (!paused) Debug.Log("Nanjing controls paused: the game window lost focus.");
            Pause();
        }

        private void OnDestroy()
        {
            if (navigation != null) Destroy(navigation);
        }

        private void OnGUI()
        {
            if (!IsReady) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, wordWrap = true };
                button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 16 };
            }
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280f * scale) * 0.5f,
                (Screen.height - 720f * scale) * 0.5f), Quaternion.identity, Vector3.one * scale);
            if (overview)
            {
                UpdateGuide();
                if (guidePath.status == NavMeshPathStatus.PathComplete)
                {
                    Vector3[] corners = guidePath.corners;
                    for (int i = 1; i < corners.Length; i++)
                        DrawMapLeg(ToMap(corners[i - 1]), ToMap(corners[i]));
                }
                GUI.Box(new Rect(24, 21, 148, 32), GUIContent.none);
                GUI.Label(new Rect(34, 24, 132, 27), "↑ 北　左西右東", label);
                SourceMapLabel(BridgeX, BridgeZ, "雨花橋");
                SourceMapLabel(0, 18f, "中華門");
                SourceMapLabel(0, -58f, "新街口");
                SourceMapLabel(WestWallX, WestGateZ, "水西門");
                SourceMapLabel(WestWallX, BreachZ, "西牆破口");
                SourceMapLabel(-190f, DockZ, "上新河渡口");
                SourceMapLabel(ShoreX - 28f, -98f, "長江");
                MapLabel(Walker.transform.position, "● 所在位置");
                MapLabel(Objective.position, "◆ 目的地");
            }
            var panel = new Rect(24, paused ? 462 : 610, 756, paused ? 234 : 86);
            if (Event.current.type == EventType.Repaint)
            {
                DrawTint(panel, new Color(0.055f, 0.083f, 0.078f, 0.91f));
                DrawTint(new Rect(panel.x, panel.y, 3f, panel.height), new Color(0.76f, 0.64f, 0.39f, 1));
            }
            GUILayout.BeginArea(new Rect(panel.x + 12, panel.y + 6, panel.width - 24, panel.height - 11));
            GUILayout.Label(Evacuated ? "撤離完成" : "南京・一九三七　　中華門至上新河", label);
            GUILayout.Label(LostFooting ? "已離開可步行區域。" : Departing ? "渡船正在離岸……" :
                Evacuated ? $"已由中華門撤至上新河　｜　用時 {(int)elapsed / 60:00}:{(int)elapsed % 60:00}" :
                Campaign.Stage == NanjingStage.GateOverrun ? "中華門已失守。按 F5 重新開始。" :
                Campaign.Stage == NanjingStage.DockOverrun ? "上新河渡口已失守。按 F5 重新開始。" :
                Firefight.Health == 0 ? "你在交火中失去行動能力，可從上一個檢查點繼續。" :
                Campaign.Stage == NanjingStage.GateDefense && !Campaign.AssaultStarted ?
                    $"保護城門　｜　百姓過河 {Firefight.CiviliansAcrossRiver}/{NanjingFirefight.OpeningCivilianCount}　｜　最長等待 {Mathf.CeilToInt(Campaign.OpeningWait)} 秒" :
                Campaign.Stage == NanjingStage.GateDefense || Campaign.Stage == NanjingStage.DockDefense ?
                    $"{NextStopLabel()}　｜　堅守 {Mathf.CeilToInt(Campaign.Remaining)} 秒" +
                    (Campaign.CaptureProgress > 0 ? $"　｜　失守倒數 {Mathf.CeilToInt(NanjingCampaign.CaptureSeconds - Campaign.CaptureProgress)} 秒" : "") :
                Campaign.Stage == NanjingStage.Boarding && Campaign.CaptureProgress > 0 ?
                    $"沿跳板登船　｜　失守倒數 {Mathf.CeilToInt(NanjingCampaign.CaptureSeconds - Campaign.CaptureProgress)} 秒" :
                    NextStopLabel(), label);
            if (Departing && paused) GUILayout.Label("已暫停　按 Enter 繼續離岸", label);
            if (paused && !Departing)
            {
                GUILayout.Label("WASD 直接開局／移動　Shift 加速　左鍵射擊　右鍵瞄準　R 裝填", label);
                GUILayout.Label("Enter 開始／繼續　F 互動　M 地圖　Esc 暫停　F5 重來", label);
                if (!started && !LostFooting && Firefight.Health > 0)
                {
                    GUILayout.BeginHorizontal();
                    DeploymentButton(NanjingRole.Rifleman, "1 步槍");
                    DeploymentButton(NanjingRole.Assault, "2 花機關");
                    DeploymentButton(NanjingRole.MachineGunner, "3 ZB-26");
                    DeploymentButton(NanjingRole.Mortarman, "4 迫擊炮手");
                    GUILayout.EndHorizontal();
                    GUILayout.Label(Firefight.PlayerRole == NanjingRole.Mortarman ?
                        "2 取迫擊炮；左鍵架設、調距及發射；1 切回主武器。" : "B 依托掩體架槍；衝鋒槍與輕機槍可按住左鍵連射。", label);
                }
                GUILayout.BeginHorizontal();
                if (Evacuated)
                {
                    if (GUILayout.Button("重新開始", button, GUILayout.Width(150))) RestartWalk();
                }
                else if (Campaign.Stage == NanjingStage.GateOverrun || Campaign.Stage == NanjingStage.DockOverrun)
                {
                    if (GUILayout.Button("重新開始", button, GUILayout.Width(150))) RestartWalk();
                }
                else if (LostFooting || Firefight.Health == 0)
                {
                    if (GUILayout.Button("返回檢查點", button, GUILayout.Width(150))) Recover();
                }
                else
                {
                    if (GUILayout.Button(started ? "繼續" : "開始守衛", button, GUILayout.Width(150), GUILayout.Height(30))) ResumeWalk();
                    if (!overview && GUILayout.Button("看全圖", button, GUILayout.Width(135), GUILayout.Height(30))) ShowOverview();
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
            if (!paused && !Departing)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    if (Firefight.ShowingDamage)
                    {
                        var damage = new Color(0.52f, 0.13f, 0.075f, 0.30f);
                        DrawTint(new Rect(0, 0, 1280, 9), damage);
                        DrawTint(new Rect(0, 711, 1280, 9), damage);
                        DrawTint(new Rect(0, 9, 9, 702), damage);
                        DrawTint(new Rect(1271, 9, 9, 702), damage);
                    }
                    DrawTint(new Rect(883, 610, 373, 86), new Color(0.055f, 0.083f, 0.078f, 0.91f));
                }
                GUI.Label(new Rect(898, 619, 345, 26), Firefight.WeaponLabel +
                    (Firefight.PlayerRole == NanjingRole.Mortarman ? "　[1/2] 切換" : ""), label);
                GUI.Label(new Rect(898, 644, 345, 26),
                    $"生命 {Firefight.Health:00}　｜　彈藥 {Firefight.Loaded} / {Firefight.Capacity}", label);
                GUI.Label(new Rect(898, 669, 345, 26), Keyboard.current == null ? "未偵測到鍵盤" :
                    Firefight.IncomingSupport ? "炮彈接近　尋找掩護" :
                    Cursor.lockState != CursorLockMode.Locked ? "點畫面捕捉滑鼠；WASD 可移動" : Firefight.Restriction, label);
                GUI.Label(new Rect(634, 347, 20, 25), Firefight.ShowingHit ? "×" : "·", label);
                string action = Campaign.Stage == NanjingStage.Boarding && AtFerryControls() ? "[F] 登船撤離" :
                    !HasManifest && At(FromSource(ManifestDesk), 2.45f) ? "[F] 取撤離名冊（可選）" :
                    LookAtDoor() is PrototypeDoor door ? (door.OpenRequested ? "[F] 關門" : "[F] 開門") : null;
                if (action != null) GUI.Label(new Rect(571, 382, 240, 32), action, label);
                else if (Firefight.AimedAlly is string ally)
                {
                    Color previousContent = GUI.contentColor;
                    GUI.contentColor = new Color(0.61f, 0.85f, 0.60f);
                    GUI.Label(new Rect(615, 376, 265, 26), "友軍 · " + ally, label);
                    GUI.contentColor = previousContent;
                }
            }
            GUI.matrix = previous;

            void DeploymentButton(NanjingRole role, string caption)
            {
                if (GUILayout.Toggle(Firefight.PlayerRole == role, caption, button, GUILayout.Width(124),
                    GUILayout.Height(27))) SelectDeployment(role);
            }

            Vector2 ToMap(Vector3 world)
            {
                Vector3 p = view.WorldToScreenPoint(world);
                return new Vector2((p.x - (Screen.width - 1280f * scale) * 0.5f) / scale,
                    (Screen.height - p.y - (Screen.height - 720f * scale) * 0.5f) / scale);
            }

            void SourceMapLabel(float x, float z, string caption) => MapLabel(FromSource(new Vector3(x, 0, z)), caption);

            void MapLabel(Vector3 world, string caption)
            {
                Vector2 p = ToMap(world);
                GUI.Box(new Rect(p.x - 48f, p.y - 12f, 114f, 27f), GUIContent.none);
                GUI.Label(new Rect(p.x - 42f, p.y - 12f, 108f, 27f), caption, label);
            }

            void DrawMapLeg(Vector2 a, Vector2 b)
            {
                if (Event.current.type != EventType.Repaint) return;
                Matrix4x4 matrix = GUI.matrix;
                Vector2 step = b - a;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg, a);
                DrawTint(new Rect(a.x, a.y - 1.4f, step.magnitude + 0.5f, 2.8f), new Color(0.98f, 0.78f, 0.34f, 0.92f));
                GUI.matrix = matrix;
            }
        }

        private static void DrawTint(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private string NextStopLabel()
        {
            var next = Objective;
            Vector3 offset = next.position - Walker.transform.position;
            offset.y = 0;
            Vector3 bearing = offset;
            Vector3[] corners = guidePath.corners;
            if (guidedStop == StopsReached && guidedStage == Campaign.Stage &&
                guidePath.status == NavMeshPathStatus.PathComplete && corners.Length > 1)
            {
                bearing = corners[1] - Walker.transform.position;
                bearing.y = 0;
            }
            float angle = Vector3.SignedAngle(Walker.transform.forward, bearing, Vector3.up);
            string direction = Mathf.Abs(angle) < 23f ? "前方" : Mathf.Abs(angle) > 153f ? "後方" : angle < 0 ? "左側" : "右側";
            return $"{next.label}　｜　沿路往{direction} · {offset.magnitude:F0} 米";
        }
    }
}
