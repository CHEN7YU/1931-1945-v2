using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ProxyTurnClipBuilder
{
    private const string Prefix =
        "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Turn/HumanM@Turn01_";
    private const string ProxyPath = "Rig/B-root/B-spineProxy";
    private static readonly string[] RotationProperties =
    {
        "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w"
    };

    public static AnimationClip GetOrCreate(string side)
    {
        if (side != "Left" && side != "Right")
            throw new ArgumentOutOfRangeException(nameof(side));

        AnimationClip root = LoadClip(side, " [RM]");
        AnimationClip inPlace = LoadClip(side, "");
        if (!root.humanMotion || !inPlace.humanMotion || Mathf.Abs(root.length - inPlace.length) > 0.0001f)
            throw new InvalidOperationException("The turn clips have incompatible humanoid timing.");

        string generatedPath = "Assets/MotionPilot/ProxyCorrectedTurn" + side + ".anim";
        AnimationClip generated = AssetDatabase.LoadAssetAtPath<AnimationClip>(generatedPath);
        if (generated == null)
        {
            generated = UnityEngine.Object.Instantiate(root);
            generated.name = "ProxyCorrectedTurn" + side;
            EditorCurveBinding[] sourceBindings = AnimationUtility.GetCurveBindings(inPlace);
            EditorCurveBinding[] rootBindings = AnimationUtility.GetCurveBindings(root);
            foreach (string property in RotationProperties)
            {
                EditorCurveBinding source = FindBinding(sourceBindings, property, inPlace.name);
                EditorCurveBinding destination = FindBinding(rootBindings, property, root.name);
                AnimationCurve curve = AnimationUtility.GetEditorCurve(inPlace, source);
                if (curve == null || curve.length == 0)
                    throw new InvalidOperationException("Missing source proxy rotation curve: " + property);
                AnimationUtility.SetEditorCurve(generated, destination, curve);
            }
            AssetDatabase.CreateAsset(generated, generatedPath);
            AssetDatabase.SaveAssets();
        }

        if (!generated.humanMotion || Mathf.Abs(generated.length - root.length) > 0.0001f ||
            Mathf.Abs(generated.averageAngularSpeed - root.averageAngularSpeed) > 0.0001f)
            throw new InvalidOperationException("The generated turn clip did not preserve source root motion.");
        foreach (string property in RotationProperties)
        {
            EditorCurveBinding source = FindBinding(AnimationUtility.GetCurveBindings(inPlace), property, inPlace.name);
            EditorCurveBinding target = FindBinding(AnimationUtility.GetCurveBindings(generated), property, generated.name);
            AnimationCurve expected = AnimationUtility.GetEditorCurve(inPlace, source);
            AnimationCurve actual = AnimationUtility.GetEditorCurve(generated, target);
            if (expected == null || actual == null)
                throw new InvalidOperationException("The generated proxy curve is missing: " + property);
            for (int i = 0; i <= 30; i++)
            {
                float time = root.length * i / 30f;
                if (Mathf.Abs(expected.Evaluate(time) - actual.Evaluate(time)) > 0.00001f)
                    throw new InvalidOperationException("The generated proxy curve differs: " + property);
            }
        }
        Debug.Log("PROXY TURN CLIP: " + generated.name + "; root angular speed=" +
            generated.averageAngularSpeed * Mathf.Rad2Deg + " degrees per second.");
        return generated;
    }

    private static AnimationClip LoadClip(string side, string suffix)
    {
        string clipName = "HumanM@Turn01_" + side + suffix;
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(Prefix + side + suffix + ".fbx")
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == clipName);
        if (clip == null)
            throw new InvalidOperationException("Could not load turn clip: " + clipName);
        return clip;
    }

    private static EditorCurveBinding FindBinding(EditorCurveBinding[] bindings, string property, string clipName)
    {
        EditorCurveBinding[] matches = bindings
            .Where(item => item.path == ProxyPath && item.propertyName == property).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException("Expected one proxy curve for " + clipName + ": " + property);
        return matches[0];
    }
}
