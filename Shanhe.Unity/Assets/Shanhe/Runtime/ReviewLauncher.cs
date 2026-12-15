using System;
using System.Collections;
using System.IO;
using Shanhe.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Shanhe.Prototype
{
    public enum ReviewMode { Sandbox, Defense, Rifleman, Street, StreetCombat, Skirmish, NanjingRoute }

    public sealed class ReviewLauncher : MonoBehaviour
    {
        public const string MenuScene = "ShanheReview";
        public const string SquadScene = "SquadPrototype";
        public const string RiflemanScene = "WarehouseSoldierStudy";
        public const string StreetScene = "WarehouseStreet";
        public const string NanjingScene = "NanjingRoute";
        private Camera menuCamera;
        private AudioListener menuListener;
        private Font font;
        private GUIStyle heading;
        private GUIStyle label;
        private GUIStyle button;
        private GUIStyle navigation;
        private GUIStyle slider;
        private int draftLook, draftAim;
        private Vector2Int windowedSize;
        private ReviewMode requestedMode;

        public static ReviewLauncher Instance { get; private set; }
        public bool IsLoading { get; private set; }
        public bool InMenu => SceneManager.GetActiveScene().name == MenuScene;
        public string Error { get; private set; }
        public ControlSettingsStore Controls { get; private set; }
        public bool ControlsOpen { get; private set; }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Controls = new ControlSettingsStore(Path.Combine(Application.persistentDataPath, "control-settings.json"));
            font = Resources.Load<Font>("Fonts/NotoSerifCJKtc-Regular");
            if (font == null) throw new InvalidOperationException("The bundled OFL review-menu font is missing.");
            var cameraObject = new GameObject("Offline review menu camera");
            cameraObject.transform.SetParent(transform, false);
            menuCamera = cameraObject.AddComponent<Camera>();
            menuCamera.cullingMask = 0;
            menuCamera.clearFlags = CameraClearFlags.SolidColor;
            menuCamera.backgroundColor = new Color(0.055f, 0.065f, 0.075f);
            menuListener = cameraObject.AddComponent<AudioListener>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            Application.targetFrameRate = 60;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            menuCamera.enabled = menuListener.enabled = scene.name == MenuScene;
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            PrototypeBootstrap world = FindFirstObjectByType<PrototypeBootstrap>();
            if (world != null)
            {
                world.ConfigureControls(Controls);
                if (requestedMode == ReviewMode.StreetCombat || requestedMode == ReviewMode.Skirmish)
                    world.ConfigureStreetCombat();
                else if (requestedMode == ReviewMode.Sandbox || requestedMode == ReviewMode.Defense)
                    world.ConfigureDetailedCharacters();
            }
        }

        private void Update()
        {
            if (InMenu && ControlsOpen && Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame) CloseControls();
            if (!InMenu && !IsLoading && Keyboard.current != null &&
                Keyboard.current.f1Key.wasPressedThisFrame) ReturnToMenu();
        }

        public bool Open(ReviewMode mode)
        {
            if (!Enum.IsDefined(typeof(ReviewMode), mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            if (IsLoading) return false;
            requestedMode = mode;
            string scene = mode == ReviewMode.Rifleman ? RiflemanScene :
                mode == ReviewMode.Street ? StreetScene : mode == ReviewMode.NanjingRoute ? NanjingScene : SquadScene;
            return BeginLoad(scene, mode == ReviewMode.Defense || mode == ReviewMode.StreetCombat ||
                mode == ReviewMode.Skirmish);
        }

        public bool ReturnToMenu() => BeginLoad(MenuScene, false);

        private bool BeginLoad(string scene, bool defense)
        {
            if (IsLoading) return false;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Error = "Scene is missing from this build: " + scene;
                Debug.LogError(Error);
                return false;
            }
            Error = null;
            CloseControls();
            IsLoading = true;
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            StartCoroutine(Load(scene, defense));
            return true;
        }

        private IEnumerator Load(string scene, bool defense)
        {
            yield return null;
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            if (defense)
            {
                PrototypeBootstrap world = FindFirstObjectByType<PrototypeBootstrap>();
                if (world == null || !world.IsReady)
                {
                    Error = "The squad scene could not initialize: " +
                        (world == null ? "missing bootstrap" : world.FatalError);
                    Debug.LogError(Error);
                }
                else if (requestedMode == ReviewMode.Skirmish) world.StartSkirmish();
                else world.StartDefense();
            }
            else if (scene == NanjingScene && FindFirstObjectByType<NanjingRouteStudy>()?.IsReady != true)
            {
                Error = "The Nanjing route scene could not initialize.";
                Debug.LogError(Error);
            }
            IsLoading = false;
        }

        private void OnGUI()
        {
            if (Instance != this) return;
            EnsureStyles();
            int previousDepth = GUI.depth;
            Matrix4x4 previousMatrix = GUI.matrix;
            bool previousEnabled = GUI.enabled;
            GUI.depth = -1000;
            if (InMenu || IsLoading)
            {
                float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
                GUI.matrix = Matrix4x4.TRS(
                    new Vector3((Screen.width - 1280 * scale) * 0.5f, (Screen.height - 720 * scale) * 0.5f),
                    Quaternion.identity, Vector3.one * scale);
                GUI.Label(new Rect(76, 44, 1128, 76), "山河 1931–1945", heading);
                GUI.Label(new Rect(80, 120, 1100, 35), "离线可玩切片 / OFFLINE REVIEW", label);
                if (IsLoading) GUI.Label(new Rect(80, 245, 1100, 100), "正在载入，请稍候……", heading);
                else
                {
                    if (ControlsOpen) DrawControls(new Rect(100, 192, 920, 360));
                    else
                    {
                        DrawEntry(154, "三对三街区对战（雏形）", ReviewMode.Skirmish,
                            "玩家与两名 AI 队友对战三名 AI 敌人；射击、下蹲、冲刺和手雷。\n全员淘汰获胜，180 秒未分胜负为平局；离线，无联机。");
                        DrawEntry(215, "精细人物街区实战（预览）", ReviewMode.StreetCombat,
                            "双方步枪兵、走跑、蹲卧与举枪接入真实街景防守、弹药、伤害和接管。\n含第一人称双手与装填预演；敌军为复用样板，军装细节与倒地动作待补。");
                        DrawEntry(276, "小队沙盘", ReviewMode.Sandbox,
                            "三人小队：移动、跟随守点、枪口遮挡、阵亡接管。\n使用现有骨骼人物和第一人称手臂；服装与动作仍是原型。");
                        DrawEntry(337, "仓库防守演练", ReviewMode.Defense,
                            "12 秒准备、三波进攻、守住仓库据点。\n独立训练规则，不冒充完整四行仓库历史关卡。");
                        DrawEntry(398, "1937 国军步枪兵", ReviewMode.Rifleman,
                            "已制作的军装、钢盔、面部与持枪细节；可切换走、跑和检查镜头。\n这是独立人物展示；沙盘与防守复用该角色，尚非最终美术。");
                        DrawEntry(459, "仓库街景", ReviewMode.Street,
                            "街道、商铺、仓库入口及室内；可步行或切换参考机位。\n环境展示，不含战斗任务。");
                        DrawEntry(520, "南京 1937 · 上新河撤离", ReviewMode.NanjingRoute,
                            "掩护 60 名百姓过雨花桥，再守中华门与上新河，两段各 180 秒。\n可走水西门撤到渡口并乘船离岸；此版尚未实装百姓渡江与完整船队。");
                    }
                    GUI.Label(new Rect(80, 585, 1110, 53),
                        "F1 返回本菜单，会结束当前演练。旧独立版本仍保留。\n本版不是完整战役，也不包含 Steam SDK、联机或发行手续。", label);
                    if (!ControlsOpen && GUI.Button(new Rect(80, 645, 260, 42), "操作设置（灵敏度）", button))
                        OpenControls();
                    DrawDisplayModeButton(new Rect(360, 645, 200, 42));
                    if (Controls.Error != null && !ControlsOpen)
                        GUI.Label(new Rect(80, 612, 1110, 30), Controls.Error, navigation);
                    if (!Application.isEditor && GUI.Button(new Rect(1000, 645, 200, 42), "退出程序", button))
                        Application.Quit();
                }
            }
            else
            {
                float scale = Mathf.Clamp(Screen.height / 900f, 1, 1.8f);
                GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
                if (GUI.Button(new Rect(Screen.width / scale - 216, Screen.height / scale - 142, 200, 32),
                    "F1 返回主菜单", navigation)) ReturnToMenu();
            }
            if (Error != null)
                GUI.Label(new Rect(80, 635, 900, 75), Error, label);
            GUI.matrix = previousMatrix;
            GUI.depth = previousDepth;
            GUI.enabled = previousEnabled;
        }

        private void DrawEntry(float y, string title, ReviewMode mode, string description)
        {
            if (GUI.Button(new Rect(80, y, 300, 58), title, button)) Open(mode);
            GUI.Label(new Rect(410, y + 3, 780, 60), description, label);
        }

        public void OpenControls()
        {
            draftLook = Controls.Current.LookPercent;
            draftAim = Controls.Current.AimPercent;
            ControlsOpen = true;
        }

        public void CloseControls() => ControlsOpen = false;

        public void DrawDisplayModeButton(Rect area)
        {
            EnsureStyles();
            if (!GUI.Button(area, Screen.fullScreen ? "退出全屏" : "全屏", navigation)) return;
            if (Screen.fullScreen)
            {
                if (windowedSize.x > 0 && windowedSize.y > 0)
                    Screen.SetResolution(windowedSize.x, windowedSize.y, FullScreenMode.Windowed);
                else Screen.fullScreenMode = FullScreenMode.Windowed;
            }
            else
            {
                windowedSize = new Vector2Int(Screen.width, Screen.height);
                Resolution desktop = Screen.currentResolution;
                Screen.SetResolution(desktop.width, desktop.height, FullScreenMode.FullScreenWindow);
            }
        }

        public void DrawControls(Rect area)
        {
            EnsureStyles();
            Color previous = GUI.color;
            GUI.color = new Color(0.04f, 0.05f, 0.06f, 1);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
            GUILayout.BeginArea(area, GUI.skin.box);
            GUILayout.Label("操作设置 / 独立灵敏度", label);
            GUILayout.Label($"普通视角：{draftLook}%", label);
            draftLook = SensitivitySlider(draftLook);
            GUILayout.Label($"举枪瞄准：{draftAim}%（不与普通倍率相乘）", label);
            draftAim = SensitivitySlider(draftAim);
            GUILayout.Label("范围 25%–300%，每档 5%。仅保存灵敏度，不保存战局。", label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("应用并保存", navigation, GUILayout.Height(34)))
                Controls.Apply(new LookPreferences(draftLook, draftAim));
            if (GUILayout.Button("恢复灵敏度默认值", navigation, GUILayout.Height(34)))
            {
                draftLook = draftAim = 100;
                Controls.Apply(LookPreferences.Default);
            }
            GUILayout.EndHorizontal();
            if (Controls.Error != null) GUILayout.Label(Controls.Error, label);
            else GUILayout.Label("镜头步态、声音和画质设置尚未包含。", label);
            if (GUILayout.Button("返回 / Esc", navigation, GUILayout.Height(34))) CloseControls();
            GUILayout.EndArea();
        }

        private int SensitivitySlider(int value)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.6f, 0.65f, 0.7f);
            float selected = GUILayout.HorizontalSlider(value, LookPreferences.MinimumPercent,
                LookPreferences.MaximumPercent, slider, GUI.skin.horizontalSliderThumb, GUILayout.Height(24));
            GUI.backgroundColor = previous;
            return Mathf.RoundToInt(selected / LookPreferences.StepPercent) * LookPreferences.StepPercent;
        }

        private void EnsureStyles()
        {
            if (heading != null) return;
            heading = new GUIStyle(GUI.skin.label) { font = font, fontSize = 42, fontStyle = FontStyle.Bold };
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 18, wordWrap = true };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 22 };
            navigation = new GUIStyle(button) { fontSize = 16 };
            slider = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 4 };
            slider.normal.background = slider.hover.background = slider.active.background =
                slider.focused.background = Texture2D.whiteTexture;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
