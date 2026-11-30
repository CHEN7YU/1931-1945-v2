using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class TurnRootInspector
{
    public static void Inspect()
    {
        const string prefix =
            "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Turn/HumanM@Turn01_";
        foreach (string side in new[] { "Left", "Right" })
        foreach (string suffix in new[] { "", " [RM]" })
        {
            string path = prefix + side + suffix + ".fbx";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>().SingleOrDefault(item => !item.name.StartsWith("__preview__"));
            if (clip == null)
                throw new InvalidOperationException("Unable to load source clip: " + path);
            Debug.Log("TURN ROOT CLIP: " + clip.name + "; length=" + clip.length +
                "; averageAngularSpeedDeg=" + clip.averageAngularSpeed * Mathf.Rad2Deg +
                "; averageSpeed=" + clip.averageSpeed.ToString("F4") +
                "; human=" + clip.humanMotion + ".");
        }
    }
}
