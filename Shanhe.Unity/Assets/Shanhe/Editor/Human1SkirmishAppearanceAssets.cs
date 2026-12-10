using System;
using System.Linq;
using Shanhe.Prototype;
using UnityEditor;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class Human1SkirmishAppearanceAssets
    {
        private const string MenuPath = "Shanhe/3v3/Use Human1 trial appearance";
        private const string ModelPath = "Assets/Resources/Characters/Human1Trial/Human1Uniform.fbx";

        [MenuItem(MenuPath)]
        public static void Toggle()
        {
            if (EditorPrefs.GetBool(Human1SkirmishAppearance.EditorPreferenceKey, false))
            {
                EditorPrefs.SetBool(Human1SkirmishAppearance.EditorPreferenceKey, false);
                Debug.Log("Human1 3v3 trial appearance disabled.");
                return;
            }

            try
            {
                ValidateHumanoidModel();
                EditorPrefs.SetBool(Human1SkirmishAppearance.EditorPreferenceKey, true);
                Debug.Log("Human1 3v3 trial appearance enabled. Start the 3v3 review to try it.");
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("Human1 3v3 trial",
                    "The trial appearance was not enabled.\n\n" + exception.Message, "OK");
                throw;
            }
        }

        [MenuItem(MenuPath, true)]
        private static bool UpdateToggle()
        {
            Menu.SetChecked(MenuPath, EditorPrefs.GetBool(Human1SkirmishAppearance.EditorPreferenceKey, false));
            return true;
        }

        public static void ValidateHumanoidModel()
        {
            ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
                throw new InvalidOperationException("The Human1 trial FBX is missing: " + ModelPath);

            bool changed = importer.animationType != ModelImporterAnimationType.Human ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || importer.importAnimation ||
                !importer.isReadable;
            if (changed)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) throw new InvalidOperationException("The Human1 model could not be loaded: " + ModelPath);
            HumanDescription description = importer.humanDescription;
            bool restPoseChanged = false;
            SkeletonBone[] restPose = description.skeleton;
            Transform[] transforms = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < restPose.Length; i++)
            {
                Transform joint = Array.Find(transforms, candidate => candidate.name == restPose[i].name);
                if (joint == null && i == 0) joint = model.transform;
                if (joint == null)
                    throw new InvalidOperationException("The Human1 Avatar references a missing rest joint: " + restPose[i].name);
                if (Vector3.Distance(restPose[i].position, joint.localPosition) < 0.00001f &&
                    Vector3.Distance(restPose[i].scale, joint.localScale) < 0.00001f) continue;
                Debug.Log($"Human1 rest pose: {joint.name}, scale {restPose[i].scale} -> {joint.localScale}, " +
                    $"position {restPose[i].position} -> {joint.localPosition}");
                restPose[i].position = joint.localPosition;
                restPose[i].scale = joint.localScale;
                restPoseChanged = true;
            }
            if (restPoseChanged)
            {
                description.skeleton = restPose;
                importer.humanDescription = description;
                importer.SaveAndReimport();
                model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            }
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>()
                .FirstOrDefault(candidate => candidate.isHuman && candidate.isValid);
            Animator animator = model != null ? model.GetComponent<Animator>() : null;
            SkinnedMeshRenderer[] skins = model != null ?
                model.GetComponentsInChildren<SkinnedMeshRenderer>(true) : Array.Empty<SkinnedMeshRenderer>();
            if (avatar == null || animator == null || animator.avatar != avatar ||
                !animator.isHuman || !avatar.isHuman || skins.Length == 0)
                throw new InvalidOperationException(
                    "Unity could not create a valid Humanoid Avatar with skinned meshes from the FBX. " +
                    "Check the Rig tab's bone mapping before enabling the trial.");

            foreach (SkinnedMeshRenderer skin in skins)
            {
                Transform[] bones = skin.bones;
                Mesh mesh = skin.sharedMesh;
                if (mesh == null || bones.Length == 0 || bones.Length != mesh.bindposes.Length ||
                    mesh.boneWeights.Length != mesh.vertexCount ||
                    bones.Any(bone => bone == null) ||
                    mesh.boneWeights.Any(weight => weight.boneIndex0 < 0 || weight.boneIndex1 < 0 ||
                        weight.boneIndex2 < 0 || weight.boneIndex3 < 0 ||
                        weight.boneIndex0 >= bones.Length || weight.boneIndex1 >= bones.Length ||
                        weight.boneIndex2 >= bones.Length || weight.boneIndex3 >= bones.Length))
                    throw new InvalidOperationException(
                        "The imported skin is missing matching bones or bind poses: " + skin.name);
            }
        }
    }
}
