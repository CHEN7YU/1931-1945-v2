using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MotionPilotKneelGroundingSetup
{
    public static void Install()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/MotionPilot/MotionPilot.unity", OpenSceneMode.Single);
            MotionPilotPlayback playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
            Configure(playback);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save the isolated pilot grounding.");
            Debug.Log("KNEEL GROUNDING SETUP: added to the existing isolated scene without rebuilding it.");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    public static void Configure(MotionPilotPlayback playback)
    {
        if (playback == null || playback.kneelAction == null || playback.subject == null ||
            playback.authorDemo == null || playback.authorDemo.animator == null)
            throw new InvalidOperationException("The isolated pilot is missing its kneel action.");
        Animator animator = playback.authorDemo.animator;
        SkinnedMeshRenderer[] skins = playback.subject.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Where(item => item.enabled && item.gameObject.activeInHierarchy).ToArray();
        Transform rig = animator.transform.Find("Rig");
        GameObject ground = GameObject.Find("Ground");
        if (skins.Length != 1 || rig == null || ground == null || ground.GetComponent<Collider>() == null)
            throw new InvalidOperationException("The isolated pilot body, Rig or floor is missing.");
        MotionPilotKneelGrounding grounding = animator.GetComponent<MotionPilotKneelGrounding>();
        if (grounding == null) grounding = animator.gameObject.AddComponent<MotionPilotKneelGrounding>();
        grounding.action = playback.kneelAction;
        grounding.body = skins[0];
        grounding.rig = rig;
        grounding.floor = ground.GetComponent<Collider>();
        EditorUtility.SetDirty(grounding);
    }
}
