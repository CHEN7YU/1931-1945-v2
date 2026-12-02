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
    private const string MaleIdlePath = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Idles/";
    private const string MaleRifleCombatPath = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Combat/Rifle/";
    private const string CmuKneelPath = "Assets/MotionPilot/ExternalAnimations/CMU-023/23_03.fbx";
    private const string CmuAgileKneelPath =
        "Assets/MotionPilot/ExternalAnimations/CMU-144/144_11-lunge-excerpt.fbx";
    private const string CombatLayerName = "Motion Pilot Combat";
    private const string LocomotionSpeedParameter = "MotionPilotSpeed";
    private const string KneelSpeedParameter = "MotionPilotKneelSpeed";
    private const string AimParameter = "MotionPilotAim";
    private const string FireParameter = "MotionPilotFire";
    private const string ReloadParameter = "MotionPilotReload";
    private const string GrenadeParameter = "MotionPilotGrenade";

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
        WritePilotReadme(Path.Combine(output, "README.txt"));
        Debug.Log("MOTION PILOT: entering Play Mode for the author's source animations.");
        EditorApplication.isPlaying = true;
    }

    private static void AddSprintState(AnimatorStateMachine machine)
    {
        const string clipPath = "Assets/MotionPilot/ExternalAnimations/KinemIQ-CC0/Run_sprint.fbx";
        const string clipName = "Run_sprint";
        ModelImporter importer = AssetImporter.GetAtPath(clipPath) as ModelImporter;
        if (importer == null)
            throw new InvalidOperationException("The CC0 sprint animation asset could not be imported: " + clipPath);
        bool needsReimport = false;
        if (importer.animationType != ModelImporterAnimationType.Human ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            needsReimport = true;
        }
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips.Length == 0)
            clips = importer.defaultClipAnimations;
        ModelImporterClipAnimation sprintClip = clips.SingleOrDefault(item => item.name == clipName);
        if (sprintClip == null)
            throw new InvalidOperationException("Could not configure the CC0 sprint animation clip: " + clipName);
        if (!sprintClip.loopTime)
        {
            sprintClip.loopTime = true;
            importer.clipAnimations = clips;
            needsReimport = true;
        }
        if (needsReimport)
            importer.SaveAndReimport();
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(clipPath).OfType<Avatar>()
            .SingleOrDefault(item => item.isHuman && item.isValid);
        if (avatar == null)
            throw new InvalidOperationException("The CC0 sprint animation has no valid Humanoid avatar.");
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(clipPath).OfType<AnimationClip>()
            .SingleOrDefault(item => item.name == clipName);
        if (clip == null || !clip.isLooping)
            throw new InvalidOperationException("Could not load the looping CC0 sprint animation clip: " + clipName);

        AnimatorState source = machine.states.Select(item => item.state).Single(state => state.name == "Run");
        AnimatorState sprint = machine.states.Select(item => item.state)
            .SingleOrDefault(state => state.name == "Sprint");
        if (sprint == null) sprint = machine.AddState("Sprint");
        sprint.motion = clip;
        sprint.speed = 1f;
        sprint.cycleOffset = 0f;
        sprint.iKOnFeet = source.iKOnFeet;
        sprint.writeDefaultValues = true;
        EditorUtility.SetDirty(sprint);
        EditorUtility.SetDirty(machine);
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
        BuildStandalone(true);
    }

    public static void BuildSavedSceneStandalone()
    {
        BuildStandalone(false);
    }

    private static void BuildStandalone(bool rebuildScene)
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

        if (rebuildScene) BuildPlayableScene();
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = playerPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("The standalone pilot build failed: " + report.summary.result);
        WritePilotReadme(Path.Combine(directory, "README.txt"));
        Debug.Log("MOTION PILOT: built standalone player at " + playerPath);
        EditorApplication.Exit(0);
    }

    private static void WritePilotReadme(string path)
    {
        File.WriteAllText(path,
            "Playable Unity scene: Assets/MotionPilot/MotionPilot.unity\n" +
            "W or Up: walk forward. S or Down: walk backward. Hold Ctrl + W to run; hold Shift + W to sprint.\n" +
            "A/D or Left/Right: turn. Press 1 for fixed-rate in-place turning; 2 for hybrid turning.\n" +
            "Hold the right mouse button to aim; left-click once while aiming to play one shot; press R to reload.\n" +
            "Stand still with the rifle lowered and press G to play the left-handed grenade throw animation.\n" +
            "Stand still with the rifle lowered and press K to randomly play one single-knee aim/fire/rise variation; the selected variation stays fixed for that action.\n" +
            "Kneel grounding is limited to this pilot's static flat floor and original character. It offsets only the visual Rig, not cameras or character colliders; it is not terrain or collision handling.\n" +
            "The hybrid candidate uses its labeled corrected root-motion turn clips. Both candidates use the same test controls.\n" +
            "This pilot tests animation only: it has no grenade prop, ammunition, projectile, hit detection, muzzle effect or first-person sight.\n" +
            "The sprint uses a separate CC0 animation; scripted movement is set to 6 m/s for this pilot.\n" +
            "Press 3 while stationary to compare the original discrete walk/run switching with the experimental speed-driven full-body Blend Tree. The experimental blend uses the existing idle, walk and run clips; sprint and turns remain unchanged.\n" +
            "Press 4 while stationary to toggle the experimental 0.1-cycle run phase offset in the speed-driven Blend Tree. It is not proof of sole contact or reduced sliding.\n" +
            "The Unity editor recorder supplies scripted test input for its capture.\n" +
            "All footage is deterministic script-driven render evidence, not a human play session.\n");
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
        animator.applyRootMotion = false;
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
        player.AddComponent<MotionPilotHud>().playback = playback;
        animator.gameObject.AddComponent<MotionPilotTurnRootMotion>().playback = playback;
        MotionPilotRecorder recorder = player.AddComponent<MotionPilotRecorder>();
        recorder.playback = playback;
        recorder.authorDemo = authorDemo;
        recorder.animator = animator;
        recorder.rifle = rifle;
        recorder.frontCamera = front;
        recorder.sideCamera = side;
        MotionPilotKneelAction kneelAction = player.AddComponent<MotionPilotKneelAction>();
        kneelAction.playback = playback;
        kneelAction.animator = animator;
        kneelAction.originalClip = LoadKneelClip(CmuKneelPath, "Scene");
        kneelAction.agileClip = LoadSingleHumanoidClip(CmuAgileKneelPath);
        playback.kneelAction = kneelAction;
        MotionPilotKneelGroundingSetup.Configure(playback);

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
        AddBackwardState(layer.stateMachine, "Walk", "WalkBackward", "Walk/HumanM@Walk01_Backward.fbx",
            "HumanM@Walk01_Backward");
        AddBackwardState(layer.stateMachine, "Run", "RunBackward", "Run/HumanM@Run01_Backward.fbx",
            "HumanM@Run01_Backward");
        AddTurnState(layer.stateMachine, "FixedTurnLeft", "Left", false);
        AddTurnState(layer.stateMachine, "FixedTurnRight", "Right", false);
        AddTurnState(layer.stateMachine, "TurnLeft", "Left", true);
        AddTurnState(layer.stateMachine, "TurnRight", "Right", true);
        AddSprintState(layer.stateMachine);
        AddContinuousLocomotionState(controller, layer.stateMachine, "LocomotionBlend", 0f);
        AddContinuousLocomotionState(controller, layer.stateMachine, "LocomotionBlendAligned", 0.1f);
        AddRifleCombatLayer(controller);
        AddKneelActionStates(controller, layer.stateMachine);
        EditorUtility.SetDirty(layer.stateMachine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static void AddKneelActionStates(AnimatorController controller, AnimatorStateMachine machine)
    {
        EnsureParameter(controller, KneelSpeedParameter, AnimatorControllerParameterType.Float);
        ConfigureKneelActionState(machine, "MotionPilotKneelOriginal",
            LoadKneelClip(CmuKneelPath, "Scene"));
        ConfigureKneelActionState(machine, "MotionPilotKneelAgile",
            LoadSingleHumanoidClip(CmuAgileKneelPath));
    }

    private static void ConfigureKneelActionState(
        AnimatorStateMachine machine, string stateName, AnimationClip clip)
    {
        AnimatorState state = machine.states.Select(item => item.state)
            .SingleOrDefault(item => item.name == stateName);
        if (state == null) state = machine.AddState(stateName);
        state.motion = clip;
        state.speed = 1f;
        state.speedParameterActive = true;
        state.speedParameter = KneelSpeedParameter;
        state.iKOnFeet = false;
        state.writeDefaultValues = true;
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(machine);
    }

    private static AnimationClip LoadKneelClip(string path, string clipName)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == clipName);
        if (clip == null || !clip.humanMotion || clip.isLooping)
            throw new InvalidOperationException("Could not load the non-looping Humanoid kneel clip: " + path);
        return clip;
    }

    private static AnimationClip LoadSingleHumanoidClip(string path)
    {
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .Where(item => item.humanMotion && !item.name.StartsWith("__preview__", StringComparison.Ordinal))
            .ToArray();
        if (clips.Length != 1 || clips[0].isLooping)
            throw new InvalidOperationException(
                "Expected one non-looping Humanoid animation in the agile kneel asset: " + path);
        return clips[0];
    }

    private static void AddContinuousLocomotionState(
        AnimatorController controller, AnimatorStateMachine machine, string stateName, float runCycleOffset)
    {
        const string idleClipName = "HumanM@Idle01-MilitaryIdle01";
        const string walkClipName = "HumanM@Walk01_Forward";
        const string runClipName = "HumanM@Run01_Forward";
        EnsureParameter(controller, LocomotionSpeedParameter, AnimatorControllerParameterType.Float);

        AnimationClip idleClip = AssetDatabase.LoadAllAssetsAtPath(
                MaleIdlePath + idleClipName + ".fbx")
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == idleClipName);
        AnimationClip walkClip = AssetDatabase.LoadAllAssetsAtPath(
                MaleMovementPath + "Walk/" + walkClipName + ".fbx")
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == walkClipName);
        AnimationClip runClip = AssetDatabase.LoadAllAssetsAtPath(
                MaleMovementPath + "Run/" + runClipName + ".fbx")
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == runClipName);
        if (idleClip == null || walkClip == null || runClip == null)
            throw new InvalidOperationException("Could not load the source idle, walk and run clips for the blend pilot.");

        AnimatorState walkState = machine.states.Select(item => item.state).Single(state => state.name == "Walk");
        AnimatorState state = machine.states.Select(item => item.state)
            .SingleOrDefault(item => item.name == stateName);
        if (state == null) state = machine.AddState(stateName);
        BlendTree tree = state.motion as BlendTree;
        if (tree == null)
        {
            tree = new BlendTree { name = stateName };
            AssetDatabase.AddObjectToAsset(tree, controller);
        }
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = LocomotionSpeedParameter;
        tree.useAutomaticThresholds = false;
        tree.children = new[]
        {
            new ChildMotion { motion = idleClip, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = walkClip, threshold = 2f, timeScale = 1f },
            new ChildMotion { motion = runClip, threshold = 4f, timeScale = 1f, cycleOffset = runCycleOffset }
        };
        state.motion = tree;
        state.speed = 1f;
        state.iKOnFeet = walkState.iKOnFeet;
        state.writeDefaultValues = walkState.writeDefaultValues;
        EditorUtility.SetDirty(tree);
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
    }

    private static void AddRifleCombatLayer(AnimatorController controller)
    {
        AnimatorControllerLayer existing = controller.layers.SingleOrDefault(layer => layer.name == CombatLayerName);
        if (existing != null)
        {
            AddGrenadeState(controller, existing.stateMachine);
            return;
        }

        AnimatorControllerLayer sourceLayer = controller.layers
            .SingleOrDefault(layer => layer.name == "Shoots Upper Body");
        if (sourceLayer == null || sourceLayer.avatarMask == null)
            throw new InvalidOperationException("The author's upper-body combat mask could not be found.");

        EnsureParameter(controller, AimParameter, AnimatorControllerParameterType.Bool);
        EnsureParameter(controller, FireParameter, AnimatorControllerParameterType.Trigger);
        EnsureParameter(controller, ReloadParameter, AnimatorControllerParameterType.Trigger);

        AnimationClip aimClip = LoadRifleCombatClip("HumanM@Rifle_Aim01.fbx", "HumanM@Rifle_Aim01");
        AnimationClip shootClip = LoadRifleCombatClip(
            "HumanM@Rifle_Aim01_Shoot01.fbx", "HumanM@Rifle_Aim01_Shoot01");
        AnimationClip reloadClip = LoadRifleCombatClip(
            "HumanM@Rifle_Reload01.fbx", "HumanM@Rifle_Reload01");

        AnimatorStateMachine machine = new AnimatorStateMachine { name = CombatLayerName };
        AssetDatabase.AddObjectToAsset(machine, controller);
        AnimatorState lowered = machine.AddState("Lowered");
        AnimatorState aiming = machine.AddState("Aiming");
        AnimatorState shooting = machine.AddState("Shooting");
        AnimatorState reloading = machine.AddState("Reloading");
        machine.defaultState = lowered;

        ConfigureCombatState(aiming, aimClip);
        ConfigureCombatState(shooting, shootClip);
        ConfigureCombatState(reloading, reloadClip);

        AddParameterTransition(lowered, aiming, AimParameter, AnimatorConditionMode.If, 0.1f);
        AddParameterTransition(aiming, lowered, AimParameter, AnimatorConditionMode.IfNot, 0.12f);
        AddParameterTransition(aiming, shooting, FireParameter, AnimatorConditionMode.If, 0.05f);
        AddParameterTransition(aiming, reloading, ReloadParameter, AnimatorConditionMode.If, 0.05f);
        AddParameterTransition(lowered, reloading, ReloadParameter, AnimatorConditionMode.If, 0.05f);
        AddExitTransition(shooting, aiming, 0.92f, 0.08f);
        AddExitTransition(reloading, aiming, 0.96f, 0.08f);
        AddGrenadeState(controller, machine);

        var combatLayer = new AnimatorControllerLayer
        {
            name = CombatLayerName,
            stateMachine = machine,
            avatarMask = sourceLayer.avatarMask,
            defaultWeight = 1f,
            blendingMode = AnimatorLayerBlendingMode.Override,
            iKPass = true,
            syncedLayerIndex = -1,
            syncedLayerAffectsTiming = false
        };
        var layers = controller.layers.ToList();
        layers.Add(combatLayer);
        controller.layers = layers.ToArray();
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
    }

    private static void AddGrenadeState(AnimatorController controller, AnimatorStateMachine machine)
    {
        EnsureParameter(controller, GrenadeParameter, AnimatorControllerParameterType.Trigger);
        if (machine.states.Any(item => item.state.name == "ThrowGrenade"))
            return;

        const string clipName = "HumanM@ThrowGrenade01_L";
        const string path = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Combat/Grenade/HumanM@ThrowGrenade01_L.fbx";
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == clipName);
        if (clip == null)
            throw new InvalidOperationException("Could not load the author's grenade animation: " + clipName);
        AnimatorState lowered = machine.states.Select(item => item.state).Single(state => state.name == "Lowered");
        AnimatorState throwing = machine.AddState("ThrowGrenade");
        ConfigureCombatState(throwing, clip);
        AddParameterTransition(lowered, throwing, GrenadeParameter, AnimatorConditionMode.If, 0.05f);
        AddExitTransition(throwing, lowered, 0.96f, 0.08f);
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
    }

    private static void EnsureParameter(
        AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        AnimatorControllerParameter existing = controller.parameters
            .SingleOrDefault(parameter => parameter.name == name);
        if (existing != null)
        {
            if (existing.type != type)
                throw new InvalidOperationException("Animator parameter has an unexpected type: " + name);
            return;
        }
        controller.AddParameter(name, type);
    }

    private static AnimationClip LoadRifleCombatClip(string fileName, string clipName)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(MaleRifleCombatPath + fileName)
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == clipName);
        if (clip == null)
            throw new InvalidOperationException("Could not load the author's rifle combat animation: " + clipName);
        return clip;
    }

    private static void ConfigureCombatState(AnimatorState state, AnimationClip clip)
    {
        state.motion = clip;
        state.iKOnFeet = false;
        state.writeDefaultValues = true;
        EditorUtility.SetDirty(state);
    }

    private static void AddParameterTransition(
        AnimatorState source, AnimatorState destination, string parameter,
        AnimatorConditionMode mode, float duration)
    {
        AnimatorStateTransition transition = source.AddTransition(destination);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = duration;
        transition.canTransitionToSelf = false;
        transition.AddCondition(mode, 0f, parameter);
        EditorUtility.SetDirty(transition);
    }

    private static void AddExitTransition(
        AnimatorState source, AnimatorState destination, float exitTime, float duration)
    {
        AnimatorStateTransition transition = source.AddTransition(destination);
        transition.hasExitTime = true;
        transition.exitTime = exitTime;
        transition.hasFixedDuration = true;
        transition.duration = duration;
        transition.canTransitionToSelf = false;
        EditorUtility.SetDirty(transition);
    }

    private static void AddTurnState(AnimatorStateMachine machine, string stateName, string side, bool hybrid)
    {
        AnimatorState source = machine.states.Select(item => item.state).Single(state => state.name == "Walk");
        AnimatorState state = machine.states.Select(item => item.state)
            .SingleOrDefault(item => item.name == stateName);
        if (state == null) state = machine.AddState(stateName);
        string clipName = "HumanM@Turn01_" + side;
        AnimationClip clip = hybrid ? ProxyTurnClipBuilder.GetOrCreate(side) :
            AssetDatabase.LoadAllAssetsAtPath(MaleMovementPath + "Turn/" + clipName + ".fbx")
                .OfType<AnimationClip>().SingleOrDefault(item => item.name == clipName);
        if (clip == null)
            throw new InvalidOperationException("Could not load turn animation: " + clipName);
        state.motion = clip;
        state.speed = source.speed;
        state.cycleOffset = source.cycleOffset;
        state.iKOnFeet = source.iKOnFeet;
        state.writeDefaultValues = source.writeDefaultValues;
        EditorUtility.SetDirty(state);
    }

    private static void AddBackwardState(AnimatorStateMachine machine, string sourceName, string newName,
        string relativeClipPath, string clipName)
    {
        AnimatorState source = machine.states.Select(item => item.state).Single(state => state.name == sourceName);
        AnimatorState state = machine.states.Select(item => item.state).SingleOrDefault(item => item.name == newName);
        if (state == null) state = machine.AddState(newName);
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(MaleMovementPath + relativeClipPath)
            .OfType<AnimationClip>().SingleOrDefault(item => item.name == clipName);
        if (clip == null)
            throw new InvalidOperationException("Could not load the author's backward animation: " + clipName);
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
        camera.fieldOfView = 36f;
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
