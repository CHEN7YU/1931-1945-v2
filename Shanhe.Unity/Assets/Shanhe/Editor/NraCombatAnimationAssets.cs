using System;
using System.Collections.Generic;
using System.Linq;
using Shanhe.Prototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class NraCombatAnimationAssets
    {
        private const string Directory = "Assets/Art/Animations/KayKit/";

        [MenuItem("Shanhe/Prepare reused combat animations")]
        public static void Prepare()
        {
            AssetDatabase.Refresh();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                "Assets/Art/Characters/NraStudy/Rifleman.controller");
            if (controller == null) throw new InvalidOperationException("Prepare the existing rifleman before its combat motions.");
            AddStates(controller);
            AssetDatabase.SaveAssets();
            NraFirstPersonAssets.Prepare();
        }

        [MenuItem("Shanhe/Prepare reused rifle locomotion")]
        public static void PrepareRifleLocomotion()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                "Assets/Art/Characters/NraStudy/Rifleman.controller");
            if (controller == null) throw new InvalidOperationException("Prepare the rifleman before its locomotion.");
            UseRifleJog(controller, ImportKaySet("Rig_Medium_MovementAdvanced")["Running_HoldingRifle"]);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Shanhe/Prepare free soldier leg locomotion")]
        public static void PrepareFreeSoldierLocomotion()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                "Assets/Art/Characters/NraStudy/Rifleman.controller");
            if (controller == null) throw new InvalidOperationException("Prepare the rifleman before its locomotion.");
            UseFreeSoldierLegs(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
        }

        public static void AddStates(AnimatorController controller)
        {
            Dictionary<string, AnimationClip> movement = ImportKaySet("Rig_Medium_MovementAdvanced");
            Dictionary<string, AnimationClip> general = ImportKaySet("Rig_Medium_General");
            Dictionary<string, AnimationClip> ranged = ImportKaySet("Rig_Medium_CombatRanged");
            string path = "Assets/Art/Characters/Rocketbox/Animations/m_crouch_idle.max.fbx";
            NraSoldierAssets.ConfigureModel(path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips.Length != 1) throw new InvalidOperationException("Expected one licensed crouch idle take.");
            clips[0].name = "CrouchIdle";
            ConfigureClip(clips[0], true);
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            AnimationClip crouch = null;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) crouch = clip;
            if (crouch == null || !crouch.humanMotion)
                throw new InvalidOperationException("The licensed crouch clip must be Humanoid.");
            AnimatorState previous = Array.Find(controller.layers[0].stateMachine.states,
                item => item.state.name == "CombatCrouch").state;
            BlendTree tree = previous != null ? previous.motion as BlendTree : null;
            if (tree == null)
            {
                tree = new BlendTree { name = "Reused crouch idle and walk" };
                AssetDatabase.AddObjectToAsset(tree, controller);
            }
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.children = Array.Empty<ChildMotion>();
            tree.AddChild(crouch, 0);
            tree.AddChild(movement["Crouching"], 0.9f);
            State(controller, "CombatCrouch", tree);
            State(controller, "CombatProne", movement["Crawling"]);
            State(controller, "CombatProneIdle", movement["Crawling"]).speed = 0;
            State(controller, "CombatDeath", general["Death_A"]);
            State(controller, "CombatHit", general["Hit_A"]);
            State(controller, "CombatReload", ranged["Ranged_2H_Reload"]);
            State(controller, "CombatRifleAim", ranged["Ranged_2H_Aiming"]);
            State(controller, "CombatRifleFire", ranged["Ranged_2H_Shoot"]);
            UseRifleJog(controller, movement["Running_HoldingRifle"]);
            UseFreeSoldierLegs(controller);
            EditorUtility.SetDirty(controller);
        }

        private static void UseFreeSoldierLegs(AnimatorController controller)
        {
            const string source = "Assets/Art/Animations/KevinSoldierFree/";
            AnimationClip Clip(string name)
            {
                string path = source + name + ".fbx";
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        if (!clip.humanMotion || !clip.isLooping)
                            throw new InvalidOperationException("The free soldier clip must be a looping Humanoid: " + path);
                        return clip;
                    }
                throw new InvalidOperationException("Obtain the free soldier animation from its author before preparing: " + path);
            }

            string[] directions = { "Forward", "ForwardRight", "Right", "BackwardRight",
                "Backward", "BackwardLeft", "Left", "ForwardLeft" };
            Vector2[] positions = {
                new Vector2(0, 1), new Vector2(1, 1).normalized, new Vector2(1, 0),
                new Vector2(1, -1).normalized, new Vector2(0, -1), new Vector2(-1, -1).normalized,
                new Vector2(-1, 0), new Vector2(-1, 1).normalized
            };
            AnimationClip[] walks = new AnimationClip[directions.Length];
            AnimationClip[] jogs = new AnimationClip[directions.Length];
            for (int i = 0; i < directions.Length; i++)
            {
                walks[i] = Clip("HumanM@Walk01_" + directions[i]);
                jogs[i] = Clip("HumanM@Run01_" + directions[i]);
            }
            AnimatorState locomotion = Array.Find(controller.layers[0].stateMachine.states,
                item => item.state.name == "Locomotion").state;
            if (locomotion == null || !(locomotion.motion is BlendTree sourceTree) ||
                sourceTree.blendType != BlendTreeType.Simple1D)
                throw new InvalidOperationException("Free soldier legs require the existing locomotion blend.");
            AnimationClip idle = Array.Find(sourceTree.children,
                child => Mathf.Approximately(child.threshold, 0)).motion as AnimationClip;
            if (idle == null) throw new InvalidOperationException("Free soldier legs require the existing idle clip.");

            const string maskPath = "Assets/Art/Characters/NraStudy/FreeSoldierDirectionalLegs.mask";
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null)
            {
                mask = new AvatarMask { name = "Free soldier directional legs and foot IK" };
                AssetDatabase.CreateAsset(mask, maskPath);
            }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(part,
                    part == AvatarMaskBodyPart.LeftLeg || part == AvatarMaskBodyPart.RightLeg ||
                    part == AvatarMaskBodyPart.LeftFootIK || part == AvatarMaskBodyPart.RightFootIK);
            }

            var layers = new List<AnimatorControllerLayer>(controller.layers);
            int index = layers.FindIndex(layer => layer.name == "Free soldier legs");
            AnimatorControllerLayer legs = index >= 0 ? layers[index] :
                new AnimatorControllerLayer { name = "Free soldier legs", stateMachine = controller.layers[0].stateMachine };
            BlendTree tree = legs.GetOverrideMotion(locomotion) as BlendTree ??
                AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(controller))
                    .OfType<BlendTree>().FirstOrDefault(candidate => candidate.name == "Free soldier directional locomotion");
            if (tree == null)
            {
                tree = new BlendTree { name = "Free soldier directional locomotion" };
                AssetDatabase.AddObjectToAsset(tree, controller);
            }
            tree.name = "Free soldier directional locomotion";
            tree.blendType = BlendTreeType.FreeformDirectional2D;
            tree.blendParameter = "LocomotionX";
            tree.blendParameterY = "LocomotionY";
            tree.useAutomaticThresholds = false;
            var directionalMotions = new List<ChildMotion>
            {
                new ChildMotion { motion = idle, position = Vector2.zero, threshold = 0, timeScale = 1 }
            };
            for (int i = 0; i < directions.Length; i++)
            {
                directionalMotions.Add(new ChildMotion
                {
                    motion = walks[i], position = positions[i], threshold = 1, timeScale = 0.75f
                });
                directionalMotions.Add(new ChildMotion
                {
                    motion = jogs[i], position = positions[i] * 2.1f, threshold = 2.1f, timeScale = 0.7875f
                });
            }
            tree.children = directionalMotions.ToArray();
            legs.stateMachine = controller.layers[0].stateMachine;
            legs.avatarMask = mask;
            legs.defaultWeight = 1;
            legs.blendingMode = AnimatorLayerBlendingMode.Override;
            legs.iKPass = true;
            legs.syncedLayerIndex = 0;
            legs.syncedLayerAffectsTiming = false;
            legs.SetOverrideMotion(locomotion, tree);
            if (index >= 0) layers[index] = legs;
            else layers.Add(legs);

            const string torsoMaskPath = "Assets/Art/Characters/NraStudy/FreeSoldierDirectionalTorso.mask";
            AvatarMask torsoMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(torsoMaskPath);
            if (torsoMask == null)
            {
                torsoMask = new AvatarMask { name = "Free soldier directional torso" };
                AssetDatabase.CreateAsset(torsoMask, torsoMaskPath);
            }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                torsoMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, (AvatarMaskBodyPart)i == AvatarMaskBodyPart.Body);
            int torsoIndex = layers.FindIndex(layer => layer.name == "Free soldier torso");
            AnimatorControllerLayer torso = torsoIndex >= 0 ? layers[torsoIndex] :
                new AnimatorControllerLayer { name = "Free soldier torso", stateMachine = controller.layers[0].stateMachine };
            torso.stateMachine = controller.layers[0].stateMachine;
            torso.avatarMask = torsoMask;
            torso.defaultWeight = 0;
            torso.blendingMode = AnimatorLayerBlendingMode.Override;
            torso.iKPass = true;
            torso.syncedLayerIndex = 0;
            torso.syncedLayerAffectsTiming = false;
            torso.SetOverrideMotion(locomotion, tree);
            if (torsoIndex >= 0) layers[torsoIndex] = torso;
            else layers.Add(torso);
            controller.layers = layers.ToArray();
            SetFloatParameter(controller, "LocomotionX");
            SetFloatParameter(controller, "LocomotionY");
            EditorUtility.SetDirty(mask);
            EditorUtility.SetDirty(torsoMask);
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(mask);
            AssetDatabase.SaveAssetIfDirty(torsoMask);
        }

        private static void SetFloatParameter(AnimatorController controller, string name)
        {
            AnimatorControllerParameter parameter = Array.Find(controller.parameters, item => item.name == name);
            if (parameter == null) controller.AddParameter(name, AnimatorControllerParameterType.Float);
            else if (parameter.type != AnimatorControllerParameterType.Float)
                throw new InvalidOperationException(name + " must be a float parameter.");
        }

        private static void UseRifleJog(AnimatorController controller, AnimationClip clip)
        {
            AnimatorState locomotion = Array.Find(controller.layers[0].stateMachine.states,
                item => item.state.name == "Locomotion").state;
            if (locomotion == null || !(locomotion.motion is BlendTree tree))
                throw new InvalidOperationException("Rifle locomotion requires the existing idle/walk/jog blend tree.");
            ChildMotion[] children = tree.children;
            int jog = Array.FindIndex(children, child => Mathf.Approximately(child.threshold, 2));
            if (jog < 0 || !clip.humanMotion)
                throw new InvalidOperationException("Rifle locomotion requires a Humanoid jog at the existing speed threshold.");
            AnimationClip originalJog = null;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(
                "Assets/Art/Characters/Rocketbox/Animations/m_run_neutral.max.fbx"))
                if (asset is AnimationClip motion && motion.name == "Jog") originalJog = motion;
            if (originalJog == null || !originalJog.humanMotion)
                throw new InvalidOperationException("Retain the existing verified Humanoid leg stride.");
            children[jog].motion = originalJog;
            tree.children = children;
            const string maskPath = "Assets/Art/Characters/NraStudy/RifleUpperBody.mask";
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null)
            {
                mask = new AvatarMask { name = "Rifle upper body without root or legs" };
                AssetDatabase.CreateAsset(mask, maskPath);
            }
            for (int part = 0; part < (int)AvatarMaskBodyPart.LastBodyPart; part++)
            {
                var body = (AvatarMaskBodyPart)part;
                mask.SetHumanoidBodyPartActive(body, body == AvatarMaskBodyPart.Body ||
                    body == AvatarMaskBodyPart.LeftArm ||
                    body == AvatarMaskBodyPart.RightArm || body == AvatarMaskBodyPart.LeftFingers ||
                    body == AvatarMaskBodyPart.RightFingers);
            }
            var layers = new List<AnimatorControllerLayer>(controller.layers);
            int layerIndex = layers.FindIndex(layer => layer.name == "Rifle upper body");
            AnimatorControllerLayer upper = layerIndex >= 0 ? layers[layerIndex] :
                new AnimatorControllerLayer { name = "Rifle upper body", stateMachine = controller.layers[0].stateMachine };
            BlendTree upperTree = upper.GetOverrideMotion(locomotion) as BlendTree;
            if (upperTree == null)
            {
                upperTree = new BlendTree { name = "Reused rifle upper-body locomotion" };
                AssetDatabase.AddObjectToAsset(upperTree, controller);
            }
            upperTree.blendParameter = tree.blendParameter;
            upperTree.useAutomaticThresholds = false;
            children[jog].motion = clip;
            upperTree.children = children;
            upper.avatarMask = mask;
            upper.defaultWeight = 1;
            upper.iKPass = true;
            upper.syncedLayerIndex = 0;
            upper.syncedLayerAffectsTiming = false;
            upper.SetOverrideMotion(locomotion, upperTree);
            if (layerIndex >= 0) layers[layerIndex] = upper;
            else layers.Add(upper);
            controller.layers = layers.ToArray();
            AnimatorControllerParameter phaseParameter = Array.Find(controller.parameters,
                parameter => parameter.name == NraRifleman.LocomotionPhaseParameter);
            if (phaseParameter == null)
                controller.AddParameter(NraRifleman.LocomotionPhaseParameter, AnimatorControllerParameterType.Float);
            else if (phaseParameter.type != AnimatorControllerParameterType.Float)
                throw new InvalidOperationException("The locomotion phase parameter must be a float.");
            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            {
                if (child.state.name != "Locomotion" && child.state.name != "CombatCrouch" &&
                    child.state.name != "CombatProne") continue;
                child.state.cycleOffsetParameter = NraRifleman.LocomotionPhaseParameter;
                child.state.cycleOffsetParameterActive = true;
                EditorUtility.SetDirty(child.state);
            }
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(upperTree);
            EditorUtility.SetDirty(mask);
            EditorUtility.SetDirty(controller);
            Debug.Log("REUSED RIFLE LOCOMOTION: " + clip.name +
                "; synchronized masked upper body; existing grounded leg stride and navigation retained.");
        }

        private static Dictionary<string, AnimationClip> ImportKaySet(string file)
        {
            string path = Directory + file + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Missing free KayKit source: " + path);
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            HumanDescription description = importer.humanDescription;
            var bones = new List<HumanBone>();
            void Bone(string human, string source) => bones.Add(new HumanBone
                { humanName = human, boneName = source, limit = new HumanLimit { useDefaultValues = true } });
            Bone("Hips", "hips");
            Bone("Spine", "spine");
            Bone("Chest", "chest");
            Bone("Head", "head");
            foreach (string side in new[] { "Left", "Right" })
            {
                string suffix = side == "Left" ? ".l" : ".r";
                Bone(side + "UpperArm", "upperarm" + suffix);
                Bone(side + "LowerArm", "lowerarm" + suffix);
                Bone(side + "Hand", "hand" + suffix);
                Bone(side + "UpperLeg", "upperleg" + suffix);
                Bone(side + "LowerLeg", "lowerleg" + suffix);
                Bone(side + "Foot", "foot" + suffix);
                Bone(side + "Toes", "toes" + suffix);
            }
            description.human = bones.ToArray();
            importer.humanDescription = description;
            ModelImporterClipAnimation[] settings = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in settings)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                bool loop = clip.name == "Crouching" || clip.name == "Crawling" ||
                    clip.name == "Running_HoldingRifle" || clip.name == "Ranged_2H_Aiming";
                ConfigureClip(clip, loop);
            }
            importer.clipAnimations = settings;
            importer.SaveAndReimport();
            var result = new Dictionary<string, AnimationClip>();
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(asset is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
                if (!clip.humanMotion) throw new InvalidOperationException("Free action is not Humanoid: " + path + "/" + clip.name);
                result.Add(clip.name, clip);
            }
            if (result.Count == 0) throw new InvalidOperationException("No reusable animation clips imported: " + path);
            Debug.Log($"REUSED COMBAT: {file}, {result.Count} Humanoid clips.");
            return result;
        }

        private static void ConfigureClip(ModelImporterClipAnimation clip, bool loop)
        {
            clip.loopTime = loop;
            clip.loopPose = loop;
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
            clip.lockRootPositionXZ = true;
            clip.lockRootHeightY = true;
            clip.heightFromFeet = true;
        }

        private static AnimatorState State(AnimatorController controller, string name, Motion motion)
        {
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = Array.Find(machine.states, item => item.state.name == name).state;
            if (state == null) state = machine.AddState(name);
            state.motion = motion;
            state.iKOnFeet = true;
            EditorUtility.SetDirty(state);
            return state;
        }
    }
}
