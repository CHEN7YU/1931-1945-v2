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

        GUILayout.BeginArea(new Rect(12f, 12f, 620f, 155f), GUI.skin.box);
        GUILayout.Label("持枪移动小样", titleStyle);
        GUILayout.Label("W / ↑ 前进；S / ↓ 后退；按住 Shift 跑步", hintStyle);
        GUILayout.Label("A / D 或 ← / → 转向；松开停止；先点击游戏画面", hintStyle);
        Vector3 position = playback.subject.position;
        GUILayout.Label("状态：" + MovementLabel(playback.CurrentMovement) +
            (Application.isFocused ? "" : "（未聚焦）") +
            "；位置 X " + position.x.ToString("F2") + " / Z " + position.z.ToString("F2") +
            "；朝向 " + playback.subject.eulerAngles.y.ToString("F0") + "°", hintStyle);
        GUILayout.Label("Esc 退出独立程序", hintStyle);
        GUILayout.EndArea();
    }

    private static string MovementLabel(MotionPilotMovement movement)
    {
        switch (movement)
        {
            case MotionPilotMovement.Idle: return "待机";
            case MotionPilotMovement.ForwardWalk: return "前走";
            case MotionPilotMovement.ForwardRun: return "前跑";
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
