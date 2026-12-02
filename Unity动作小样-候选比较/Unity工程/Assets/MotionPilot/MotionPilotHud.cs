using UnityEngine;

public sealed class MotionPilotHud : MonoBehaviour
{
    public MotionPilotPlayback playback;

    private GUIStyle titleStyle;
    private GUIStyle hintStyle;
    private Font hudFont;

    private void OnGUI()
    {
        if (playback == null || playback.subject == null) return;

        if (titleStyle == null)
        {
            hudFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 16);
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                font = hudFont,
                normal = { textColor = Color.white }
            };
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                font = hudFont,
                normal = { textColor = Color.white }
            };
        }

        GUILayout.BeginArea(new Rect(12f, 12f, 720f, 440f), GUI.skin.box);
        GUILayout.Label("持枪移动小样", titleStyle);
        GUILayout.Label("当前转向：" + CandidateLabel(playback.TurnCandidate) +
            "；按 1 / 2 切换候选（切换后回到起点）", hintStyle);
        GUILayout.Label("W / ↑ 前进；S / ↓ 后退；Ctrl + W 跑步；Shift + W 冲刺", hintStyle);
        GUILayout.Label("静止时按 3 切换步行/跑步方案：" +
            (playback.ContinuousLocomotion ?
                playback.PhaseAlignedLocomotion ? "速度驱动（跑步相位对齐实验）" : "速度驱动全身混合" :
                "原离散动作切换") +
            "；当前速度 " + playback.CurrentSpeed.ToString("F1") + " m/s", hintStyle);
        GUILayout.Label("静止时按 4：切换跑步相位对齐候选（Blend Tree）", hintStyle);
        GUILayout.Label("A / D 或 ← / → 转向；松开停止；先点击游戏画面", hintStyle);
        GUILayout.Label("按住鼠标右键举枪瞄准；瞄准时左键单发；R 装填", hintStyle);
        GUILayout.Label("停步并放下步枪后按 G：左手投掷动作（无手雷道具）", hintStyle);
        GUILayout.Label("停步并放下步枪后按 K：随机播放单膝瞄准射击与起身（原版 / 快速版）", hintStyle);
        if (playback.kneelAction != null && playback.kneelAction.SelectedVariant >= 0)
            GUILayout.Label("最近单膝变体：" +
                (playback.kneelAction.SelectedVariant == 0 ? "原版" : "快速实验版") +
                (playback.kneelAction.IsActive ? "（动作中）" : ""), hintStyle);
        Vector3 position = playback.subject.position;
        GUILayout.Label("状态：" + MovementLabel(playback.CurrentMovement) +
            (Application.isFocused ? "" : "（未聚焦）") +
            "；位置 X " + position.x.ToString("F2") + " / Z " + position.z.ToString("F2"), hintStyle);
        GUILayout.Label("步枪动作：" + playback.CombatStatus, hintStyle);
        if (!string.IsNullOrEmpty(playback.CombatFeedback))
            GUILayout.Label(playback.CombatFeedback, hintStyle);
        GUILayout.Label("此为动画测试：无弹药、命中判定或第一人称瞄具。", hintStyle);
        GUILayout.Label("脚本回放仅用于自动检查，不代表人工实玩；A/D 转向是实验键位。", hintStyle);
        GUILayout.Label("Esc 退出独立程序", hintStyle);
        GUILayout.EndArea();
    }

    private static string CandidateLabel(MotionPilotTurnCandidate candidate)
    {
        switch (candidate)
        {
            case MotionPilotTurnCandidate.FixedRate: return "1 原地固定转速";
            case MotionPilotTurnCandidate.Hybrid: return "2 混合转向动画";
            default: throw new System.ArgumentOutOfRangeException(nameof(candidate));
        }
    }

    internal static string MovementLabel(MotionPilotMovement movement)
    {
        switch (movement)
        {
            case MotionPilotMovement.Idle: return "待机";
            case MotionPilotMovement.ForwardWalk: return "前走";
            case MotionPilotMovement.ForwardRun: return "前跑";
            case MotionPilotMovement.ForwardSprint: return "冲刺";
            case MotionPilotMovement.BackwardWalk: return "后走";
            case MotionPilotMovement.BackwardRun: return "后跑";
            case MotionPilotMovement.TurnLeft: return "原地左转";
            case MotionPilotMovement.TurnRight: return "原地右转";
            default: throw new System.ArgumentOutOfRangeException(nameof(movement));
        }
    }

    private void OnDestroy()
    {
        if (hudFont != null) Destroy(hudFont);
    }
}
