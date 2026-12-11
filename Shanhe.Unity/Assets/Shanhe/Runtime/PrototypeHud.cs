using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        private const float CanvasWidth = 1280f;
        private const float CanvasHeight = 720f;

        private PrototypeBootstrap world;
        private GUIStyle label;
        private GUIStyle title;
        private GUIStyle small;
        private GUIStyle centeredTitle;
        private GUIStyle centeredLabel;
        private GUIStyle friendlyFeed;
        private GUIStyle enemyFeed;
        private GUIStyle button;
        private Font font;

        public void Initialize(PrototypeBootstrap prototype)
        {
            world = prototype;
            font = Resources.Load<Font>("Fonts/NotoSerifCJKtc-Regular");
            if (font == null)
                throw new System.InvalidOperationException("The bundled OFL combat font is missing.");
        }

        private void OnGUI()
        {
            if (world == null) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, wordWrap = true };
                button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 17 };
                title = new GUIStyle(label) { fontSize = 25, fontStyle = FontStyle.Bold };
                small = new GUIStyle(label) { fontSize = 14 };
                centeredTitle = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter };
                centeredLabel = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
                centeredTitle.normal.textColor = Color.white;
                centeredLabel.normal.textColor = Color.white;
                friendlyFeed = new GUIStyle(small) { wordWrap = false, clipping = TextClipping.Clip };
                enemyFeed = new GUIStyle(friendlyFeed);
                friendlyFeed.normal.textColor = new Color(0.7f, 0.9f, 0.7f);
                enemyFeed.normal.textColor = new Color(1, 0.76f, 0.58f);
            }
            if (world.Simulation == null)
            {
                if (world.FatalError != null)
                    GUI.Label(new Rect(20, 20, Screen.width - 40, 180),
                        "原型初始化失败：\n" + world.FatalError + "\n请查看 Unity 日志。", label);
                return;
            }
            Matrix4x4 previous = GUI.matrix;
            Rect viewport = GetCenteredViewport(Screen.width, Screen.height);
            float scale = viewport.width / CanvasWidth;
            GUI.matrix = Matrix4x4.TRS(viewport.position, Quaternion.identity,
                new Vector3(scale, scale, 1));
            if (world.Simulation.IsHandoffActive && world.FatalError == null)
            {
                DrawCasualtyTransition(viewport);
                GUI.matrix = previous;
                return;
            }
            if (world.ShowcaseView && world.FatalError == null)
            {
                GUI.Box(new Rect(12, 650, 1256, 58), "");
                GUI.Label(new Rect(28, 667, 600, 30),
                    $"实时引擎画面 / {world.ShowcaseCaption} | 墙地材质：Poly Haven CC0", small);
                if (GUI.Button(new Rect(654, 660, 190, 38), "下一机位", button)) world.NextShowcase();
                if (GUI.Button(new Rect(858, 660, 190, 38), "返回 / Esc", button)) world.EndShowcase();
                GUI.matrix = previous;
                return;
            }
            if (world.Controlled != null && world.Controlled.State.IsDying) DrawDying(viewport);
            GUI.Box(new Rect(12, 12, 450, 100), "");
            GUI.Label(new Rect(24, 17, 430, 42),
                world.Skirmish != null ? "山河 | 三对三街区对战" :
                world.StreetCombat ? "山河 | 精细街区实战预览" : "山河 | 仓库战斗切片", title);
            GUI.Label(new Rect(24, 61, 430, 38),
                $"命令：{world.OrderLabel} | 战斗：{(world.CombatEnabled ? "开启" : "关闭")} | {world.Simulation.Elapsed:F1}秒", label);
            GUI.Box(new Rect(922, 12, 346, 100), "");
            float statusY = 18;
            foreach (SoldierActor actor in world.Actors)
            {
                if (!actor.Friendly) continue;
                GUI.Label(new Rect(932, statusY, 326, 28),
                    $"{actor.State.Name}：{(actor.State.IsDying ? "濒死" : actor.State.IsAlive ? NavigationLabel(actor.NavigationStatus) : "阵亡")}", small);
                statusY += 28;
            }
            if (world.Mission != null) DrawMissionStatus();
            if (world.Skirmish != null) DrawSkirmishStatus();
            DrawMap();
            DrawKillFeed();
            float row = 572;
            foreach (SoldierState member in world.Simulation.Members)
            {
                GUI.Box(new Rect(12, row, 580, 38), "");
                string weapon = member.Weapon.IsReloading ? $"装填 {member.Weapon.ReloadRemaining:F1}秒" :
                    member.Weapon.IsCycling ? $"拉栓 {member.Weapon.CycleRemaining:F1}秒" : "就绪";
                string stance = member.Stance == Stance.Prone ? "卧倒" :
                    member.Stance == Stance.Crouching ? "蹲姿" : "站立";
                GUI.Label(new Rect(22, row + 5, 560, 30),
                    $"{(member.IsPlayerControlled ? ">" : " ")} {member.Name}  生命 {member.Health}  " +
                    $"弹药 {member.Weapon.Rounds}/5  {weapon}  {stance}", label);
                row += 42;
            }
            if (world.Controlled != null)
            {
                Rect status = world.StreetCombat ? new Rect(12, 480, 580, 34) : new Rect(744, 634, 290, 72);
                DrawColor(status, new Color(0.025f, 0.035f, 0.04f, 0.96f));
                GUI.Label(new Rect(status.x + 10, status.y + 5, status.width - 20, status.height - 10),
                    $"体力 {world.Controlled.State.Stamina:F0}%" + (world.StreetCombat ? " | " : "\n") +
                    $"弹药 {world.Controlled.State.Weapon.Rounds}/5" +
                    (world.Skirmish != null ? $" | 手雷 {world.Controlled.State.GrenadesRemaining} / G" :
                        world.StreetCombat ? " | Ctrl 蹲姿 / Z 卧姿" : ""), label);
            }
            if (world.Feedback != null && world.Feedback.ShowingHit)
                GUI.Label(new Rect(630, 345, 30, 30), "x", title);
            else if (world.IsAiming)
            {
                DrawColor(new Rect(637, 357, 6, 6), new Color(0, 0, 0, 0.85f));
                DrawColor(new Rect(639, 359, 2, 2), Color.white);
            }
            else if (!world.IsAiming)
                GUI.Label(new Rect(630, 345, 30, 30), "+", title);
            string restriction = world.ShotRestriction;
            if (!string.IsNullOrEmpty(restriction))
            {
                DrawColor(new Rect(470, 386, 340, 30), new Color(0.025f, 0.035f, 0.04f, 0.96f));
                GUI.Label(new Rect(478, 388, 324, 26), restriction, centeredLabel);
            }
            string doorHint = world.DoorInteractionHint;
            if (!string.IsNullOrEmpty(doorHint))
            {
                DrawColor(new Rect(510, 424, 260, 34), new Color(0.025f, 0.035f, 0.04f, 0.96f));
                GUI.Label(new Rect(518, 428, 244, 26), doorHint, centeredLabel);
            }
            string orderHint = world.ContextOrderHint;
            if (!string.IsNullOrEmpty(orderHint))
            {
                DrawColor(new Rect(510, 464, 260, 34), new Color(0.025f, 0.035f, 0.04f, 0.96f));
                GUI.Label(new Rect(518, 468, 244, 26), orderHint, centeredLabel);
            }
            if (world.Feedback != null && world.Feedback.ShowingDamage)
            {
                Rect screen = GetScreenRect(viewport, scale);
                DrawColor(new Rect(screen.x, screen.y, screen.width, 9), new Color(1, 0.1f, 0.05f, 0.8f));
                DrawColor(new Rect(screen.x, screen.yMax - 9, screen.width, 9), new Color(1, 0.1f, 0.05f, 0.8f));
                DrawColor(new Rect(screen.x, screen.y, 9, screen.height), new Color(1, 0.1f, 0.05f, 0.8f));
                DrawColor(new Rect(screen.xMax - 9, screen.y, 9, screen.height), new Color(1, 0.1f, 0.05f, 0.8f));
            }
            if (world.Feedback != null &&
                GUI.Button(new Rect(12, 526, 156, 32), world.Feedback.SoundEnabled ? "声音：开启" : "声音：关闭", button))
                world.Feedback.ToggleSound();
            string notification = world.Notification;
            if (!string.IsNullOrEmpty(notification))
            {
                float height = Mathf.Max(34, label.CalcHeight(new GUIContent(notification), 680) + 12);
                var area = new Rect(325, 114, 700, height);
                DrawColor(area, new Color(0.025f, 0.035f, 0.04f, 0.96f));
                GUI.Label(new Rect(area.x + 10, area.y + 6, 680, height - 12), notification, label);
            }
            if (world.Simulation.Paused || world.Simulation.Controlled == null || world.FatalError != null)
            {
                bool defenseFinished = world.Mission != null && world.Mission.Finished &&
                    !world.Simulation.IsCasualtyActive;
                bool skirmishFinished = world.Skirmish != null && world.Skirmish.Finished &&
                    !world.Simulation.IsCasualtyActive;
                bool finished = defenseFinished || skirmishFinished;
                var pauseArea = new Rect(295, 160, 690, 440);
                DrawColor(pauseArea, new Color(0.025f, 0.035f, 0.04f, 0.96f));
                GUI.Box(pauseArea, "");
                GUI.Label(new Rect(325, 180, 630, 40),
                    world.FatalError != null ? "原型运行错误" :
                    defenseFinished ? world.Mission.Phase == DefensePhase.Won ? "防守演练完成" : "防守失败" :
                    skirmishFinished ? world.Skirmish.Result == SkirmishResult.Victory ? "三对三获胜" :
                        world.Skirmish.Result == SkirmishResult.Defeat ? "三对三失败" : "三对三平局" :
                    world.Simulation.Controlled == null ? "小队全部阵亡" : "已暂停 / 操作说明", title);
                ReviewLauncher launcher = ReviewLauncher.Instance;
                if (launcher != null && !finished && world.FatalError == null)
                    launcher.DrawDisplayModeButton(new Rect(755, 184, 180, 32));
                if (launcher != null && launcher.ControlsOpen && !finished && world.FatalError == null)
                {
                    launcher.DrawControls(new Rect(325, 230, 630, 350));
                    GUI.matrix = previous;
                    return;
                }
                string results = defenseFinished ? world.MissionResult +
                    $"\n\n用时：{world.Mission.Elapsed:F1}秒 / 180秒" +
                    $"\n敌军伤亡：{world.EnemyCasualties} / 12" +
                    $"\n小队存活：{world.LivingFriends} / 3" +
                    "\n\n这是实验性防守演练，不是完整历史战役。" :
                    skirmishFinished ? $"用时：{world.Skirmish.Elapsed:F1}秒 / 180秒" +
                    $"\n敌军存活：{world.LivingEnemies} / 3" +
                    $"\n小队存活：{world.LivingFriends} / 3" +
                    "\n\n离线 AI 对战雏形，不包含联机。" : null;
                GUI.Label(new Rect(325, 230, 630, 210),
                    world.FatalError ?? results ?? "WASD 移动 | 鼠标观察 | 左键射击 | 右键瞄准\n" +
                    "R 装填 | Y 切换存活队员 | Shift 冲刺 | C 慢走\n" +
                    (world.StreetCombat ? "Ctrl 蹲姿 | Z 卧姿 | Esc 暂停\n敌军样板已接入；军装细节与倒地动作待补\n" :
                        "Ctrl 蹲姿 | Z 卧倒 | F 开关门 | Esc 暂停\n") +
                    "短按 X 守点/集火敌兵 | 按住 X 再松开：跟随\n" +
                    (world.Skirmish != null ? "G 投手雷（可伤自己和队友）| F5 重新开始\n\n" :
                        world.Mission == null ? "T 切换战斗（初始关闭）| F5 重新开始\n\n" :
                        "守住蓝色仓库圈 | 三波进攻 | F5 新演练\n\n") +
                    (world.StreetCombat ? "Esc 暂停 | 免费复用人物与动作的整合预览" :
                        "F2 场景展示 | 本地免费素材与合成音效"), label);
                if (!finished && world.FatalError == null && world.Simulation.Controlled != null &&
                    GUI.Button(new Rect(325, 455, 290, 42), "继续 / 捕获鼠标", button))
                    world.SetPause(false);
                if (GUI.Button(new Rect(645, 455, 290, 42),
                    skirmishFinished ? "再来一局" : defenseFinished ? "新防守演练" : "重新开始", button))
                    world.Restart();
                if (world.FatalError == null && world.Mission == null && world.Skirmish == null &&
                    GUI.Button(new Rect(325, 540, 610, 42), "开始防守演练（新小队 / 战斗开启）", button))
                    world.StartDefense();
                if (world.Mission != null || world.Skirmish != null)
                {
                    if (GUI.Button(new Rect(325, 540, 610, 42), "返回三对三沙盘", button))
                        world.ReturnToSandbox();
                }
                if (!world.StreetCombat && world.FatalError == null &&
                    GUI.Button(new Rect(325, 505, launcher == null ? 610 : 295, 28), "场景展示 / F2", button))
                    world.StartShowcase();
                if (launcher != null && !finished && world.FatalError == null &&
                    GUI.Button(new Rect(640, 505, 295, 28), "操作设置（灵敏度）", button))
                    launcher.OpenControls();
            }
            GUI.matrix = previous;
        }

        private void DrawDying(Rect viewport)
        {
            SoldierState soldier = world.Controlled.State;
            float scale = viewport.width / CanvasWidth;
            Rect screen = GetScreenRect(viewport, scale);
            Vector2 center = new Vector2(CanvasWidth, CanvasHeight) * 0.5f;
            DrawColor(screen,
                new Color(0.18f, 0.012f, 0.008f, soldier.DyingProgress * 0.65f));
            DrawColor(new Rect(center.x - 250, center.y - 160, 500, 50),
                new Color(0.025f, 0.018f, 0.016f, 0.92f));
            GUI.Label(new Rect(center.x - 400, center.y - 170, 800, 70),
                $"致命伤 / {soldier.DyingRemaining:F1}秒", centeredTitle);
            DrawColor(new Rect(center.x - 350, center.y + 75, 700, 64),
                new Color(0.025f, 0.018f, 0.016f, 0.92f));
            GUI.Label(new Rect(center.x - 400, center.y + 66, 800, 80),
                (soldier.LastShotAvailable ? "仍可观察、瞄准；武器就绪时可打出最后一枪。" : "最后一枪已射出") +
                "\n已禁止移动、装填和切换队员。", centeredLabel);
        }

        private void DrawCasualtyTransition(Rect viewport)
        {
            SquadSimulation squad = world.Simulation;
            float scale = viewport.width / CanvasWidth;
            Rect screen = GetScreenRect(viewport, scale);
            Vector2 center = new Vector2(CanvasWidth, CanvasHeight) * 0.5f;
            float fade = Mathf.Clamp01(squad.HandoffElapsed / SquadSimulation.AutomaticSelectionTime);
            Color shade = squad.IsRepeatedCasualty ? Color.black :
                Color.Lerp(new Color(0.18f, 0.012f, 0.008f), Color.black, fade);
            shade.a = squad.HandoffOpacity;
            DrawColor(screen, shade);
            if (squad.HandoffElapsed >= SquadSimulation.AutomaticSelectionTime)
            {
                Color previous = GUI.color;
                GUI.color = new Color(1, 1, 1, squad.HandoffOpacity);
                GUI.Label(new Rect(center.x - 400, center.y - 120, 800, 95),
                    "阵亡\n" + squad.LastCasualty.Name, centeredTitle);
                GUI.Label(new Rect(center.x - 400, center.y - 10, 800, 100),
                    "训练原型，尚未分配历史人物生卒资料。\n\n" +
                    (squad.Controlled == null ? "小队已无存活队员。" :
                        "正在接管 " + squad.Controlled.Name + "。"),
                    centeredLabel);
                GUI.color = previous;
            }
            if (squad.Paused)
            {
                GUI.Label(new Rect(center.x - 180, CanvasHeight - 160, 500, 35),
                    "已暂停，接管倒计时已冻结。", label);
                if (GUI.Button(new Rect(center.x - 170, CanvasHeight - 110, 340, 42), "继续接管 / 捕获鼠标", button))
                    world.SetPause(false);
            }
        }

        private static Rect GetCenteredViewport(int screenWidth, int screenHeight)
        {
            float scale = Mathf.Min(screenWidth / CanvasWidth, screenHeight / CanvasHeight);
            float width = CanvasWidth * scale;
            float height = CanvasHeight * scale;
            return new Rect((screenWidth - width) * 0.5f, (screenHeight - height) * 0.5f, width, height);
        }

        private static Rect GetScreenRect(Rect viewport, float scale)
        {
            return new Rect(-viewport.x / scale, -viewport.y / scale,
                Screen.width / scale, Screen.height / scale);
        }

        private void DrawMissionStatus()
        {
            DefenseMission mission = world.Mission;
            GUI.Box(new Rect(478, 12, 432, 100), "");
            GUI.Label(new Rect(490, 17, 408, 30), "仓库防守演练", label);
            string phase = mission.Phase == DefensePhase.Preparing ? $"准备 {mission.PhaseRemaining:F0}秒" :
                mission.Phase == DefensePhase.Regrouping ? $"下波还有 {mission.PhaseRemaining:F0}秒" :
                mission.Finished ? mission.Phase == DefensePhase.Won ? "防守成功" : "防守失败" :
                $"第 {mission.CurrentWave}/3 波 | 敌军 {world.LivingEnemies}人";
            GUI.Label(new Rect(490, 47, 408, 30),
                $"{phase} | 剩余 {Mathf.Max(0, DefenseMission.TimeLimit - (float)mission.Elapsed):F0}秒", label);
            GUI.Label(new Rect(490, 77, 408, 30),
                $"据点失守进度：{mission.Capture:F0}%{(world.ObjectiveContested ? "  争夺中" : "")}", label);
            Color previous = GUI.color;
            GUI.color = world.ObjectiveContested ? Color.yellow : new Color(1, 0.35f, 0.2f);
            GUI.DrawTexture(new Rect(490, 108, 408 * mission.Capture / 100, 4), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void DrawSkirmishStatus()
        {
            GUI.Box(new Rect(478, 12, 432, 100), "");
            GUI.Label(new Rect(490, 17, 408, 30), "三对三 / 消灭敌方", label);
            GUI.Label(new Rect(490, 47, 408, 30),
                $"我方 {world.LivingFriends}/3  |  敌方 {world.LivingEnemies}/3", label);
            GUI.Label(new Rect(490, 77, 408, 30),
                $"剩余 {Mathf.Max(0, SkirmishRound.TimeLimit - (float)world.Skirmish.Elapsed):F0} 秒", label);
        }

        private void DrawKillFeed()
        {
            float y = 124;
            foreach (KillFeedEntry entry in world.KillFeed.Entries)
            {
                DrawColor(new Rect(12, y, 270, 26), new Color(0.025f, 0.035f, 0.04f, 0.96f));
                GUI.Label(new Rect(20, y + 3, 104, 22), entry.Attacker,
                    entry.AttackerFriendly ? friendlyFeed : enemyFeed);
                if (entry.Explosive) GUI.Label(new Rect(132, y + 3, 28, 22), "雷", small);
                else
                {
                    DrawColor(new Rect(130, y + 10, 30, 2), new Color(0.78f, 0.8f, 0.8f));
                    DrawColor(new Rect(129, y + 12, 16, 3), new Color(0.62f, 0.43f, 0.25f));
                    DrawColor(new Rect(125, y + 13, 6, 6), new Color(0.62f, 0.43f, 0.25f));
                    DrawColor(new Rect(143, y + 15, 5, 3), new Color(0.78f, 0.8f, 0.8f));
                }
                GUI.Label(new Rect(170, y + 3, 104, 22), entry.Victim,
                    entry.VictimFriendly ? friendlyFeed : enemyFeed);
                y += 30;
            }
        }

        private void DrawMap()
        {
            GUI.Box(new Rect(1048, 126, 220, 380), "");
            GUI.Label(new Rect(1060, 130, 196, 24), "调试地图（显示所有单位）", small);
            DrawColor(new Rect(1060, 158, 192, 288), new Color(0.08f, 0.1f, 0.1f));
            if (world.StreetCombat)
            {
                MapBox(new Vector3(0, 0, 11), new Vector3(0.4f, 0, 20), Color.gray);
                MapBox(new Vector3(12, 0, 11), new Vector3(0.4f, 0, 20), Color.gray);
                MapBox(new Vector3(6, 0, 21), new Vector3(12, 0, 0.4f), Color.gray);
                MapBox(new Vector3(1.5f, 0, 1), new Vector3(3, 0, 0.4f), Color.gray);
                MapBox(new Vector3(9.75f, 0, 1), new Vector3(4.5f, 0, 0.4f), Color.gray);
            }
            else
            {
            MapBox(new Vector3(-8, 0, 16), new Vector3(6, 0, 8), new Color(0.3f, 0.33f, 0.33f));
            MapBox(new Vector3(-8, 0, 8.3f), new Vector3(2.4f, 0, 7.2f), Color.gray);
            MapBox(new Vector3(-5, 0, 3), new Vector3(6, 0, 0.7f), Color.gray);
            MapBox(new Vector3(5, 0, 3), new Vector3(6, 0, 0.7f), Color.gray);
            MapBox(new Vector3(-3.1f, 0, 10), new Vector3(6.6f, 0, 0.4f), Color.gray);
            MapBox(new Vector3(6.8f, 0, 10), new Vector3(8.4f, 0, 0.4f), Color.gray);
            }
            if (world.Mission != null)
            {
                Vector2 depot = MapPoint(world.MissionPoint);
                for (int i = 0; i < 32; i++)
                {
                    float angle = i * Mathf.PI * 2 / 32;
                    DrawColor(new Rect(depot.x + Mathf.Cos(angle) * 24 - 1,
                        depot.y + Mathf.Sin(angle) * 24 - 1, 2, 2), Color.cyan);
                }
            }
            foreach (SoldierActor actor in world.Actors)
            {
                if (!actor.State.IsAlive) continue;
                Vector2 point = MapPoint(actor.transform.position);
                Color color = actor == world.Controlled ? Color.white : actor.Friendly ? Color.green : new Color(1, 0.3f, 0.2f);
                DrawColor(new Rect(point.x - 3, point.y - 3, 6, 6), color);
                if (actor == world.Controlled)
                {
                    Vector3 direction = actor.transform.forward;
                    DrawColor(new Rect(point.x + direction.x * 8 - 1, point.y - direction.z * 8 - 1, 3, 3), Color.white);
                }
            }
            GUI.Label(new Rect(1060, 450, 200, 48), "白：玩家 | 绿：队员\n红：敌军 | 蓝：据点", small);
        }

        private static string NavigationLabel(string status)
        {
            switch (status)
            {
                case "PLAYER": return "玩家控制";
                case "IDLE": return "待命";
                case "AIMING": return "停步瞄准";
                case "ENGAGING": return "交战";
                case "CHECKING LAST SEEN": return "复查目击点";
                case "NO REACHABLE SLOT": return "目标位置不可达";
                case "GUARDING": return "警戒";
                case "HOLDING": return "守点";
                case "PATH BLOCKED": return "路线受阻";
                case "WAITING FOR PATH": return "等待路线";
                case "WAITING FOR DOOR": return "等待门口";
                case "OPENING DOOR": return "开门等待";
                case "YIELDING AT DOOR": return "后退让门";
                case "DOOR BLOCKED": return "门口受阻";
                case "WAITING / REPATH": return "等待 / 重新寻路";
                case "CATCHING UP": return "冲刺归队";
                case "FOLLOWING": return "跟随";
                case "MOVING TO HOLD": return "前往守点";
                case "BRAKING TO TURN": return "减速转向";
                case "TURNING TO ROUTE": return "停步转向";
                default: return status;
            }
        }

        private static Vector2 MapPoint(Vector3 position) =>
            new Vector2(1060 + (position.x + 16) * 6, 158 + (28 - position.z) * 6);

        private static void MapBox(Vector3 center, Vector3 size, Color color)
        {
            Vector2 point = MapPoint(center + new Vector3(-size.x * 0.5f, 0, size.z * 0.5f));
            DrawColor(new Rect(point.x, point.y, size.x * 6, Mathf.Max(2, size.z * 6)), color);
        }

        private static void DrawColor(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
