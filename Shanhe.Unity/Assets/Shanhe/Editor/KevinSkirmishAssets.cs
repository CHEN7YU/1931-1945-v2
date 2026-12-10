using System;
using System.Linq;
using Shanhe.Prototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class KevinSkirmishAssets
    {
        private const string SourcePrefabGuid = "5da815bbe65eb0443baddd0106ef40b8";
        private const string SourceFolder = "Assets/Kevin Iglesias";
        private const string GeneratedFolder = SourceFolder + "/Shanhe Generated";
        private const string ResourcesFolder = SourceFolder + "/Resources";
        private const string ControllerPath = GeneratedFolder + "/KevinSkirmish.controller";
        private const string PrefabPath = ResourcesFolder + "/KevinSkirmishPilot.prefab";
        private const string AppearancePath = "Assets/Resources/Characters/NraRifleman AOAI projection.prefab";

        [MenuItem("Shanhe/Prepare Kevin 3v3 rig")]
        public static void Prepare()
        {
            GameObject original = SourcePrefab();
            GameObject appearance = AssetDatabase.LoadAssetAtPath<GameObject>(AppearancePath);
            Animator originalAnimator = original.GetComponentInChildren<Animator>(true);
            AnimatorController sourceController = originalAnimator != null ?
                originalAnimator.runtimeAnimatorController as AnimatorController : null;
            if (appearance == null || originalAnimator == null || !originalAnimator.isHuman || sourceController == null)
                throw new InvalidOperationException("The Kevin source rig, author controller, or AOAI projection is missing.");

            bool controllerExists = AssetDatabase.LoadMainAssetAtPath(ControllerPath) != null;
            bool prefabExists = AssetDatabase.LoadMainAssetAtPath(PrefabPath) != null;
            if (controllerExists || prefabExists)
            {
                if (!controllerExists || !prefabExists)
                    throw new InvalidOperationException("The local Kevin rig is incomplete; refusing to overwrite its files.");
                ValidatePrepared();
                return;
            }

            EnsureFolder(SourceFolder, "Shanhe Generated");
            EnsureFolder(SourceFolder, "Resources");
            bool copiedController = false, savedPrefab = false, completed = false;
            GameObject instance = null;
            try
            {
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(sourceController), ControllerPath))
                    throw new InvalidOperationException("Could not copy the author controller into the local generated folder.");
                copiedController = true;
                AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                ConfigureController(controller);
                instance = (GameObject)PrefabUtility.InstantiatePrefab(original);
                Animator animator = instance.GetComponentInChildren<Animator>(true);
                Behaviour demo = instance.GetComponentsInChildren<MonoBehaviour>(true)
                    .FirstOrDefault(component => component != null &&
                        component.GetType().FullName == "KevinIglesias.HumanSoldierController");
                Transform rifle = instance.GetComponentsInChildren<Transform>(true)
                    .SingleOrDefault(item => item.name == "HumanM_Rifle");
                if (animator == null || demo == null || rifle == null)
                    throw new InvalidOperationException("The original Kevin rig is missing its controller script or rifle.");
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                AoaiRigTransfer transfer = instance.AddComponent<AoaiRigTransfer>();
                transfer.sourcePrefab = appearance;
                transfer.targetAnimator = animator;
                transfer.rifle = rifle;
                if (PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath) == null)
                    throw new InvalidOperationException("Could not save the local Kevin 3v3 prefab.");
                savedPrefab = true;
                AssetDatabase.SaveAssets();
                ValidatePrepared();
                completed = true;
                Debug.Log("The local Kevin 3v3 rig is ready.");
            }
            finally
            {
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
                if (!completed)
                {
                    if (savedPrefab && !AssetDatabase.DeleteAsset(PrefabPath))
                        Debug.LogError("Could not remove the incomplete generated prefab: " + PrefabPath);
                    if (copiedController && !AssetDatabase.DeleteAsset(ControllerPath))
                        Debug.LogError("Could not remove the incomplete generated controller: " + ControllerPath);
                }
            }
        }

        public static void ValidatePrepared()
        {
            GameObject original = SourcePrefab();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject appearance = AssetDatabase.LoadAssetAtPath<GameObject>(AppearancePath);
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Animator animator = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
            Animator sourceAnimator = original.GetComponentInChildren<Animator>(true);
            AoaiRigTransfer transfer = prefab != null ? prefab.GetComponent<AoaiRigTransfer>() : null;
            if (animator == null || sourceAnimator == null || animator.avatar != sourceAnimator.avatar ||
                animator.runtimeAnimatorController != controller || transfer == null ||
                transfer.sourcePrefab != appearance || appearance == null ||
                transfer.targetAnimator != animator || transfer.rifle == null)
                throw new InvalidOperationException("The local Kevin 3v3 rig is missing or invalid. Select Shanhe > Prepare Kevin 3v3 rig.");
            ValidateController(controller);
        }

        private static GameObject SourcePrefab()
        {
            string path = AssetDatabase.GUIDToAssetPath(SourcePrefabGuid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                throw new InvalidOperationException("The author's local Kevin soldier package is missing. See the 3v3 setup in README.md.");
            return prefab;
        }

        private static void ConfigureController(AnimatorController controller)
        {
            AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                "Assets/Art/Characters/NraStudy/Rifleman.controller");
            if (controller == null || existing == null)
                throw new InvalidOperationException("The Kevin or existing rifleman animator controller is missing.");
            BlendTree crouch = State(existing, existing.layers[0].name, "CombatCrouch").motion as BlendTree;
            Motion crawl = State(existing, existing.layers[0].name, "CombatProne").motion;
            if (crouch == null || crouch.children.Length != 2 || crawl == null)
                throw new InvalidOperationException("The existing crouch and crawl animations are incomplete.");
            State(controller, "Movement", "Crouch").motion = crouch.children[0].motion;
            State(controller, "Movement", "Crouch Walk").motion = crouch.children[1].motion;
            State(controller, "Movement", "StrafeL").motion = Clip("Walk01_Left");
            State(controller, "Movement", "StrafeR").motion = Clip("Walk01_Right");
            AnimatorStateMachine movement = Layer(controller, "Movement").stateMachine;
            movement.AddState("WalkBackward").motion = Clip("Walk01_Backward");
            movement.AddState("RunBackward").motion = Clip("Run01_Backward");
            AnimatorState proneIdle = State(controller, "Prone", "Prone Rifle Idle");
            proneIdle.motion = crawl;
            proneIdle.speed = 0;
            State(controller, "Prone", "Rifle Crawling").motion = crawl;
            EditorUtility.SetDirty(controller);
            ValidateController(controller);
        }

        private static void ValidateController(AnimatorController controller)
        {
            if (controller == null) throw new InvalidOperationException("The local Kevin animator controller is missing.");
            foreach (string state in new[] { "Walk", "Run", "WalkBackward", "RunBackward", "StrafeL", "StrafeR", "Crouch", "Crouch Walk" })
                if (State(controller, "Movement", state).motion == null)
                    throw new InvalidOperationException("The local Kevin animation clip is missing: Movement." + state);
            foreach (string state in new[] { "Prone Rifle Idle", "Rifle Crawling" })
                if (State(controller, "Prone", state).motion == null)
                    throw new InvalidOperationException("The local Kevin animation clip is missing: Prone." + state);
            if (State(controller, "Weapon Hold Arms", "Rifle").motion == null)
                throw new InvalidOperationException("The local Kevin rifle-hold animation clip is missing.");
        }

        private static AnimatorControllerLayer Layer(AnimatorController controller, string name)
        {
            AnimatorControllerLayer layer = controller.layers.SingleOrDefault(item => item.name == name);
            if (layer == null) throw new InvalidOperationException("The Kevin animator layer is missing: " + name);
            return layer;
        }

        private static AnimatorState State(AnimatorController controller, string layer, string name)
        {
            AnimatorState state = Layer(controller, layer).stateMachine.states.Select(item => item.state)
                .SingleOrDefault(item => item.name == name);
            if (state == null) throw new InvalidOperationException("The Kevin animator state is missing: " + layer + "." + name);
            return state;
        }

        private static AnimationClip Clip(string name)
        {
            string clipName = "HumanM@" + name;
            string path = "Assets/Art/Animations/KevinSoldierFree/" + clipName + ".fbx";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .SingleOrDefault(item => item.name == clipName);
            if (clip == null) throw new InvalidOperationException("The local Kevin animation clip is missing: " + path);
            if (!clip.humanMotion) throw new InvalidOperationException("The Kevin animation must be humanoid: " + clipName);
            return clip;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent))
                throw new InvalidOperationException("The author's local Kevin folder is missing: " + parent);
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
