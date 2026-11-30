using System;
using System.IO;
using System.Linq;
using KevinIglesias;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class MotionPilotBuilder
{
    private const string ScenePath = "Assets/MotionPilot/MotionPilot.unity";
    private const string PilotControllerPath = "Assets/MotionPilot/PilotLocomotion.controller";
    private const string MaleMovementPath = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/";

    public static void BuildAndCapture()
    {
        string output = Environment.GetEnvironmentVariable("MOTION_PILOT_OUTPUT");
        if (string.IsNullOrEmpty(output))
            throw new InvalidOperationException("Set MOTION_PILOT_OUTPUT to an empty output directory.");

        output = Path.GetFullPath(output);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new InvalidOperationException("The capture output directory must be empty: " + output);
        Directory.CreateDirectory(output);
        string frontDirectory = Path.Combine(output, "front");
        string sideDirectory = Path.Combine(output, "side");
        Directory.CreateDirectory(frontDirectory);
        Directory.CreateDirectory(sideDirectory);

        BuildPlayableScene();
        File.WriteAllText(Path.Combine(output, "README.txt"),
            "Playable Unity scene: Assets/MotionPilot/MotionPilot.unity\n" +
            "W or Up: walk forward. S or Down: walk backward. Hold Shift to run. Release to stop.\n" +
            "A/D or Left/Right: turn. The Unity editor recorder supplies test input for its capture.\n" +
            "All footage is deterministic script-driven render evidence, not a human play session.\n");
        Debug.Log("MOTION PILOT: entering Play Mode for the author's source animations.");
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Motion Pilot/Rebuild playable scene")]
    public static void RebuildPlayableScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildPlayableScene();
        Debug.Log("MOTION PILOT: rebuilt the playable pilot scene.");
    }

    public static void BuildStandalone()
    {
        string playerPath = Environment.GetEnvironmentVariable("MOTION_PILOT_PLAYER_OUTPUT");
        if (string.IsNullOrEmpty(playerPath))
            throw new InvalidOperationException("Set MOTION_PILOT_PLAYER_OUTPUT to a new .exe path.");
        playerPath = Path.GetFullPath(playerPath);
        if (!string.Equals(Path.GetExtension(playerPath), ".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The standalone output must be an .exe path.");
        string directory = Path.GetDirectoryName(playerPath);
        if (string.IsNullOrEmpty(directory))
            throw new InvalidOperationException("The standalone output directory is missing.");
        if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
            throw new InvalidOperationException("The standalone output directory must be empty: " + directory);
        Directory.CreateDirectory(directory);

        BuildPlayableScene();
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = playerPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("The standalone pilot build failed: " + report.summary.result);
        Debug.Log("MOTION PILOT: built standalone player at " + playerPath);
        EditorApplication.Exit(0);
    }

    private static void BuildPlayableScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MakeEnvironment();

        string[] candidates = AssetDatabase.FindAssets("SoldierRifleM t:Prefab");
        if (candidates.Length != 1)
            throw new InvalidOperationException("Expected exactly one original SoldierRifleM prefab.");
        string prefabPath = AssetDatabase.GUIDToAssetPath(candidates[0]);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            throw new InvalidOperationException("The original rifle-soldier prefab could not be loaded.");
        GameObject subject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        subject.name = "Original Kevin rifle soldier";

        Animator animator = subject.GetComponentInChildren<Animator>();
        HumanSoldierController authorDemo = subject.GetComponentInChildren<HumanSoldierController>();
        SpineProxy[] proxies = subject.GetComponentsInChildren<SpineProxy>(true);
        Transform rifle = subject.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t.name == "HumanM_Rifle");
        if (animator == null || animator.runtimeAnimatorController == null || animator.avatar == null ||
            !animator.avatar.isValid || !animator.avatar.isHuman || authorDemo == null || proxies.Length == 0 || rifle == null ||
            !rifle.gameObject.activeInHierarchy || rifle.GetComponentsInChildren<Renderer>().Length == 0)
            throw new InvalidOperationException("The author prefab, animator, spine proxy or rifle is incomplete.");
        animator.runtimeAnimatorController = GetPilotController(animator.runtimeAnimatorController);
        if (animator.transform != subject.transform)
            throw new InvalidOperationException("The root-turn experiment requires the Animator on the subject root.");
        animator.applyRootMotion = true;
        foreach (SkinnedMeshRenderer renderer in subject.GetComponentsInChildren<SkinnedMeshRenderer>())
            renderer.updateWhenOffscreen = true;
        Material previewMaterial = GetMannequinMaterial();
        int replacements = 0;
        foreach (Renderer renderer in subject.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || materials[i].name != "HumanAnimations_Dummy-Green") continue;
                materials[i] = previewMaterial;
                replacements++;
            }
            renderer.sharedMaterials = materials;
        }
        if (replacements == 0)
            throw new InvalidOperationException("The original mannequin material could not be found.");

        Camera front = MakeCamera("Follow view", new Rect(0f, 0f, 0.5f, 1f));
        Camera side = MakeCamera("Side", new Rect(0.5f, 0f, 0.5f, 1f));
        MotionPilotPlayback.PositionCamera(front, subject.transform, new Vector3(3f, 2f, -4f));
        MotionPilotPlayback.PositionCamera(side, subject.transform, new Vector3(-4.5f, 1.65f, 0f));
        GameObject player = new GameObject("Automatic motion pilot");
        MotionPilotPlayback playback = player.AddComponent<MotionPilotPlayback>();
        playback.authorDemo = authorDemo;
        playback.subject = subject.transform;
        playback.frontCamera = front;
        playback.sideCamera = side;
        animator.gameObject.AddComponent<MotionPilotTurnRootMotion>().playback = playback;
        player.AddComponent<MotionPilotHud>().playback = playback;
        MotionPilotRecorder recorder = player.AddComponent<MotionPilotRecorder>();
        recorder.playback = playback;
        recorder.authorDemo = authorDemo;
        recorder.animator = animator;
        recorder.rifle = rifle;
        recorder.frontCamera = front;
        recorder.sideCamera = side;

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save the pilot scene.");
        AssetDatabase.SaveAssets();
    }

    private static AnimatorController GetPilotController(RuntimeAnimatorController authorController)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PilotControllerPath);
        if (controller == null)
        {
            string sourcePath = AssetDatabase.GetAssetPath(authorController);
            if (string.IsNullOrEmpty(sourcePath) || !AssetDatabase.CopyAsset(sourcePath, PilotControllerPath))
                throw new InvalidOperationException("Could not duplicate the original animator controller.");
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PilotControllerPath);
        }
        if (controller == null)
            throw new InvalidOperationException("The pilot animator controller could not be loaded.");

        AnimatorControllerLayer layer = controller.layers.SingleOrDefault(item => item.name == "Movement");
        if (layer == null || layer.stateMachine == null)
            throw new InvalidOperationException("The pilot controller has no Movement layer.");
        AddLocomotionState(layer.stateMachine, "Walk", "WalkBackward", "Walk/HumanM@Walk01_Backward.fbx",
            "HumanM@Walk01_Backward");
        AddLocomotionState(layer.stateMachine, "Run", "RunBackward", "Run/HumanM@Run01_Backward.fbx",
            "HumanM@Run01_Backward");
        AddLocomotionState(layer.stateMachine, "Walk", "TurnLeft", "Turn/HumanM@Turn01_Left [RM].fbx",
            "HumanM@Turn01_Left [RM]", ProxyTurnClipBuilder.GetOrCreate("Left"));
        AddLocomotionState(layer.stateMachine, "Walk", "TurnRight", "Turn/HumanM@Turn01_Right [RM].fbx",
            "HumanM@Turn01_Right [RM]", ProxyTurnClipBuilder.GetOrCreate("Right"));
        EditorUtility.SetDirty(layer.stateMachine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static void AddLocomotionState(AnimatorStateMachine machine, string sourceName, string newName,
        string relativeClipPath, string clipName, AnimationClip overrideClip = null)
    {
        AnimatorState source = machine.states.Select(item => item.state).Single(state => state.name == sourceName);
        AnimatorState state = machine.states.Select(item => item.state).SingleOrDefault(item => item.name == newName);
        if (state == null) state = machine.AddState(newName);
        AnimationClip clip = overrideClip != null ? overrideClip :
            AssetDatabase.LoadAllAssetsAtPath(MaleMovementPath + relativeClipPath)
                .OfType<AnimationClip>().SingleOrDefault(item => item.name == clipName);
        if (clip == null)
            throw new InvalidOperationException("Could not load the author's movement animation: " + clipName);
        state.motion = clip;
        state.speed = source.speed;
        state.cycleOffset = source.cycleOffset;
        state.iKOnFeet = source.iKOnFeet;
        state.writeDefaultValues = source.writeDefaultValues;
        EditorUtility.SetDirty(state);
    }

    private static Camera MakeCamera(string name, Rect viewport)
    {
        Camera camera = new GameObject(name).AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.16f, 0.19f, 0.21f);
        camera.fieldOfView = 28f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 100f;
        camera.rect = viewport;
        return camera;
    }

    private static void MakeEnvironment()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.6f);
        Light light = new GameObject("Directional light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1f;
        light.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

        Material floorMaterial = GetMaterial("PilotFloor.mat", new Color(0.31f, 0.34f, 0.32f));
        Material gridMaterial = GetMaterial("PilotGrid.mat", new Color(0.48f, 0.51f, 0.48f));
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Ground";
        floor.transform.localScale = new Vector3(3f, 1f, 6f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;

        GameObject grid = new GameObject("Ground grid");
        for (int x = -10; x <= 10; x++)
            MakeGridLine(grid.transform, gridMaterial, new Vector3(x, 0.01f, 5f), new Vector3(0.015f, 0.01f, 45f));
        for (int z = -15; z <= 25; z++)
            MakeGridLine(grid.transform, gridMaterial, new Vector3(0f, 0.01f, z), new Vector3(20f, 0.01f, 0.015f));
    }

    private static void MakeGridLine(Transform parent, Material material, Vector3 position, Vector3 scale)
    {
        GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
        line.transform.SetParent(parent);
        line.transform.position = position;
        line.transform.localScale = scale;
        line.GetComponent<Renderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
    }

    private static Material GetMaterial(string fileName, Color color)
    {
        string path = Path.Combine("Assets", "MotionPilot", fileName).Replace('\\', '/');
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        Shader shader = Shader.Find("Standard");
        if (shader == null) throw new InvalidOperationException("The built-in Standard shader is unavailable.");
        material = new Material(shader) { color = color };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material GetMannequinMaterial()
    {
        string path = Path.Combine("Assets", "MotionPilot", "PilotMannequin.mat").Replace('\\', '/');
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        string[] candidates = AssetDatabase.FindAssets("HumanAnimations_Dummy-Green t:Material");
        if (candidates.Length != 1)
            throw new InvalidOperationException("The original mannequin palette material could not be found.");
        Material original = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(candidates[0]));
        if (original == null) throw new InvalidOperationException("Could not load the mannequin material.");
        material = new Material(original);
        material.mainTextureOffset = new Vector2(original.mainTextureOffset.x, 0.9375f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
