using System;
using System.Collections.Generic;
using System.Linq;
using Shanhe.Prototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class NraPalmStreetHeatReview
    {
        private const string Root = "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/Motel";
        private const string SourceModelPath = Root + "/Models/Character_v2/SK_Motel_Character_01.fbx";
        private const string OriginalControllerPath = "Assets/Art/Characters/NraStudy/Rifleman.controller";
        internal const string CandidateControllerPath =
            "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/Rifleman_PalmStreetHeatReview.controller";
        internal const string FullBodyCandidateControllerPath =
            "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/Rifleman_PalmStreetHeatFullBodyReview.controller";
        internal const string SharedAvatarCandidateControllerPath =
            "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/Rifleman_PalmStreetHeatSharedAvatarReview.controller";
        private const string CandidateUpperBodyTreeName = "Palm Street Heat upper-body locomotion review";
        private const string CandidateFullBodyTreeName = "Palm Street Heat full-body locomotion review";

        private static readonly (string path, string name, bool loop)[] CandidateClips =
        {
            ("Animations/Character/A_Motel_Character_Idle_M4.fbx", "PalmStreet_Idle_M4", true),
            ("Animations/Character/A_Motel_Character_Aim_M4.fbx", "PalmStreet_Aim_M4", true),
            ("Animations/Character/A_Motel_Character_Walk_M4.fbx", "PalmStreet_Walk_M4", true),
            ("Animations/Character/A_Motel_Character_Walk_Aim_M4.fbx", "PalmStreet_Walk_Aim_M4", true),
            ("Animations/Character/A_Motel_Character_Run_M4.fbx", "PalmStreet_Run_M4", true)
        };

        [MenuItem("Shanhe/Prepare Palm Street Heat rifle review")]
        public static void PrepareCandidateAssets()
        {
            AssetDatabase.Refresh();
            PrepareSourceAvatar();
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var candidate in CandidateClips)
                clips.Add(candidate.name, PrepareClip(candidate.path, candidate.name, candidate.loop));
            PrepareController(CandidateControllerPath, clips["PalmStreet_Walk_M4"], clips["PalmStreet_Run_M4"], false);
            PrepareController(FullBodyCandidateControllerPath, clips["PalmStreet_Walk_M4"],
                clips["PalmStreet_Run_M4"], true);
            AssetDatabase.SaveAssets();
            Debug.Log("PALM STREET HEAT REVIEW: imported a Humanoid source rig and five rifle clips; " +
                "isolated controllers test upper-body and full-body walk/run replacement.");
        }

        public static void PrepareAndCapture()
        {
            PrepareCandidateAssets();
            NraSoldierReview.CapturePalmStreetHeatLocomotion();
        }

        [MenuItem("Shanhe/Prepare Palm Street Heat shared-avatar trial")]
        public static void PrepareSharedAvatarTrial()
        {
            AssetDatabase.Refresh();
            Avatar sourceAvatar = PrepareSourceAvatar();
            const string trialRoot = Root + "/SharedAvatarTrials";
            if (!AssetDatabase.IsValidFolder(trialRoot))
                AssetDatabase.CreateFolder(Root, "SharedAvatarTrials");
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var trial in new[] {
                (folder: "Walk", file: "A_Motel_Character_Walk_M4.fbx", clip: "PalmStreet_Walk_M4"),
                (folder: "Run", file: "A_Motel_Character_Run_M4.fbx", clip: "PalmStreet_Run_M4")
            })
            {
                string folder = trialRoot + "/" + trial.folder;
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(trialRoot, trial.folder);
                // The FBX filename becomes the model root expected above root.x by the source Avatar.
                string path = folder + "/root.fbx";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null &&
                    !AssetDatabase.CopyAsset(Root + "/Animations/Character/" + trial.file, path))
                    throw new InvalidOperationException("Could not copy the candidate clip into " + path);
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Transform bone = model == null ? null : model.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(item => item.name == "root.x");
                if (bone == null || bone.parent == null || bone.parent.name != "root")
                    throw new InvalidOperationException("The trial clip does not have root.x under root: " + path);

                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("Missing trial importer: " + path);
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = sourceAvatar;
                importer.importAnimation = true;
                ModelImporterClipAnimation[] settings = importer.clipAnimations;
                if (settings == null || settings.Length == 0) settings = importer.defaultClipAnimations;
                if (settings.Length != 1)
                    throw new InvalidOperationException("Expected one candidate take in " + path + ".");
                settings[0].name = trial.clip;
                settings[0].loopTime = true;
                settings[0].loopPose = true;
                settings[0].keepOriginalPositionY = false;
                settings[0].heightFromFeet = true;
                settings[0].lockRootHeightY = true;
                settings[0].heightOffset = 0;
                importer.clipAnimations = settings;
                importer.SaveAndReimport();

                importer = AssetImporter.GetAtPath(path) as ModelImporter;
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .FirstOrDefault(item => item.name == trial.clip);
                if (importer == null || importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther ||
                    importer.sourceAvatar != sourceAvatar || clip == null || !clip.humanMotion || !clip.isLooping)
                    throw new InvalidOperationException("The shared-avatar candidate did not import correctly: " + path);
                clips.Add(trial.clip, clip);
            }
            PrepareController(SharedAvatarCandidateControllerPath,
                clips["PalmStreet_Walk_M4"], clips["PalmStreet_Run_M4"], true);
            AssetDatabase.SaveAssets();
            Debug.Log("PALM SHARED AVATAR TRIAL: prepared an isolated forward-only comparison; " +
                "the candidate has not passed gait or carry acceptance.");
        }

        private static Avatar PrepareSourceAvatar()
        {
            var importer = AssetImporter.GetAtPath(SourceModelPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Missing candidate source rig: " + SourceModelPath);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.SaveAndReimport();

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(SourceModelPath)
                .OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isHuman || !avatar.isValid)
                throw new InvalidOperationException("The candidate source rig did not produce a valid Humanoid Avatar.");
            return avatar;
        }

        private static AnimationClip PrepareClip(string relativePath, string name, bool loop)
        {
            string path = Root + "/" + relativePath;
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Missing candidate animation: " + path);
            if (!importer.importAnimation || importer.animationType != ModelImporterAnimationType.Human ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || importer.sourceAvatar != null)
            {
                importer.importAnimation = true;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.sourceAvatar = null;
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("The candidate animation importer did not reload: " + path);
            }
            ModelImporterClipAnimation[] settings = importer.clipAnimations;
            if (settings == null || settings.Length == 0)
                settings = importer.defaultClipAnimations;
            if (settings.Length != 1)
                throw new InvalidOperationException("Expected one animation take in " + path + ", found " + settings.Length + ".");
            settings[0].name = name;
            settings[0].loopTime = loop;
            settings[0].loopPose = loop;
            importer.clipAnimations = settings;
            importer.SaveAndReimport();

            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>().FirstOrDefault(item => !item.name.StartsWith("__preview__"));
            Avatar clipAvatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (clip == null || clipAvatar == null || !clipAvatar.isHuman || !clipAvatar.isValid ||
                !clip.humanMotion || clip.length <= 0 || (loop && !clip.isLooping))
                throw new InvalidOperationException("The candidate did not import as a looping Humanoid clip: " + path);
            Debug.Log($"PALM STREET CLIP: {clip.name}; length={clip.length:F3}s; " +
                $"loop={clip.isLooping}; rootCurves={clip.hasRootCurves}; avatar={clipAvatar.name}.");
            return clip;
        }

        private static void PrepareController(string controllerPath, AnimationClip walk, AnimationClip run,
            bool replaceFullBodyLocomotion)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) == null &&
                !AssetDatabase.CopyAsset(OriginalControllerPath, controllerPath))
                throw new InvalidOperationException("Could not create an isolated candidate Animator Controller.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) throw new InvalidOperationException("The candidate Animator Controller did not load.");

            AnimatorState locomotion = Array.Find(controller.layers[0].stateMachine.states,
                item => item.state.name == "Locomotion").state;
            if (locomotion == null) throw new InvalidOperationException("The candidate controller has no Locomotion state.");
            BlendTree fullBodyTree = null;
            if (replaceFullBodyLocomotion)
            {
                var baseSourceTree = locomotion.motion as BlendTree;
                if (baseSourceTree == null) throw new InvalidOperationException("The candidate base layer has no locomotion blend tree.");
                fullBodyTree = AssetDatabase.LoadAllAssetsAtPath(controllerPath)
                    .OfType<BlendTree>().FirstOrDefault(item => item.name == CandidateFullBodyTreeName);
                if (fullBodyTree == null)
                {
                    fullBodyTree = UnityEngine.Object.Instantiate(baseSourceTree);
                    fullBodyTree.name = CandidateFullBodyTreeName;
                    AssetDatabase.AddObjectToAsset(fullBodyTree, controller);
                }
                ReplaceWalkRun(fullBodyTree, walk, run);
                locomotion.motion = fullBodyTree;
                EditorUtility.SetDirty(fullBodyTree);
                EditorUtility.SetDirty(locomotion);
            }

            var layers = new List<AnimatorControllerLayer>(controller.layers);
            int layerIndex = layers.FindIndex(layer => layer.name == "Rifle upper body");
            if (layerIndex < 0) throw new InvalidOperationException("The candidate controller has no rifle upper-body layer.");
            AnimatorControllerLayer upper = layers[layerIndex];
            var sourceTree = upper.GetOverrideMotion(locomotion) as BlendTree;
            if (sourceTree == null) throw new InvalidOperationException("The candidate upper-body layer has no locomotion blend tree.");
            BlendTree upperTree = fullBodyTree;
            if (upperTree == null)
            {
                upperTree = AssetDatabase.LoadAllAssetsAtPath(controllerPath)
                    .OfType<BlendTree>().FirstOrDefault(item => item.name == CandidateUpperBodyTreeName);
                if (upperTree == null)
                {
                    upperTree = UnityEngine.Object.Instantiate(sourceTree);
                    upperTree.name = CandidateUpperBodyTreeName;
                    AssetDatabase.AddObjectToAsset(upperTree, controller);
                }
                ReplaceWalkRun(upperTree, walk, run);
            }
            upper.SetOverrideMotion(locomotion, upperTree);
            layers[layerIndex] = upper;
            if (replaceFullBodyLocomotion)
            {
                foreach (string name in new[] { "Free soldier legs", "Free soldier torso" })
                {
                    int index = layers.FindIndex(layer => layer.name == name);
                    if (index < 0 || layers[index].syncedLayerIndex != 0 ||
                        layers[index].blendingMode != AnimatorLayerBlendingMode.Override)
                        throw new InvalidOperationException("The full-body review requires a synced override layer: " + name);
                    AnimatorControllerLayer overlay = layers[index];
                    overlay.SetOverrideMotion(locomotion, fullBodyTree);
                    layers[index] = overlay;
                }
            }
            controller.layers = layers.ToArray();
            EditorUtility.SetDirty(upperTree);
            EditorUtility.SetDirty(controller);

            BlendTree appliedTree = controller.layers[layerIndex].GetOverrideMotion(locomotion) as BlendTree;
            ChildMotion[] appliedChildren = appliedTree == null ? Array.Empty<ChildMotion>() : appliedTree.children;
            int walkIndex = Array.FindIndex(appliedChildren, child => Mathf.Approximately(child.threshold, 1));
            int runIndex = Array.FindIndex(appliedChildren, child => Mathf.Approximately(child.threshold, 2));
            if (walkIndex < 0 || runIndex < 0 ||
                appliedChildren[walkIndex].motion != walk || appliedChildren[runIndex].motion != run)
                throw new InvalidOperationException("The candidate controller did not retain the imported Palm Street Heat walk/run clips.");
            if (replaceFullBodyLocomotion)
            {
                var appliedBaseTree = locomotion.motion as BlendTree;
                if (appliedBaseTree == null) throw new InvalidOperationException("The full-body locomotion tree was not retained.");
                ChildMotion[] baseChildren = appliedBaseTree.children;
                int baseWalk = Array.FindIndex(baseChildren, child => Mathf.Approximately(child.threshold, 1));
                int baseRun = Array.FindIndex(baseChildren, child => Mathf.Approximately(child.threshold, 2));
                if (baseWalk < 0 || baseRun < 0 ||
                    baseChildren[baseWalk].motion != walk || baseChildren[baseRun].motion != run)
                    throw new InvalidOperationException("The candidate base layer did not retain the full-body walk/run clips.");
                foreach (string name in new[] { "Rifle upper body", "Free soldier legs", "Free soldier torso" })
                {
                    int index = Array.FindIndex(controller.layers, layer => layer.name == name);
                    if (index < 0 || controller.layers[index].GetOverrideMotion(locomotion) != appliedBaseTree)
                        throw new InvalidOperationException("The full-body review layer did not retain the candidate tree: " + name);
                }
            }
        }

        private static void ReplaceWalkRun(BlendTree tree, AnimationClip walk, AnimationClip run)
        {
            ChildMotion[] children = tree.children;
            int walkIndex = Array.FindIndex(children, child => Mathf.Approximately(child.threshold, 1));
            int runIndex = Array.FindIndex(children, child => Mathf.Approximately(child.threshold, 2));
            if (walkIndex < 0 || runIndex < 0)
                throw new InvalidOperationException("The candidate locomotion blend tree is missing walk or run thresholds.");
            children[walkIndex].motion = walk;
            children[runIndex].motion = run;
            tree.children = children;
        }
    }
}
