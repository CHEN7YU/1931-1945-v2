using System;
using System.IO;
using System.Linq;
using Shanhe.Prototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class PairedFirstPersonAssets
    {
        public const string SourcePath = "Assets/Art/FirstPerson/CranshAk74/scene.gltf";
        public const string PrefabPath = "Assets/Resources/Characters/PairedFirstPersonCandidate.prefab";

        [MenuItem("Shanhe/Prepare licensed paired first person candidate")]
        public static void Prepare()
        {
            PrepareSource(SourcePath, PrefabPath,
                new[] { "AK_Idle", "AK_Shot", "AK_Reload", "AK_Reload_full" }, "Head_Cam_014");
        }

        [MenuItem("Shanhe/Prepare licensed paired bolt action candidate")]
        public static void PrepareBoltCandidate()
        {
            PrepareSource("Assets/Art/FirstPerson/CranshBolt/vm-sniper.glb",
                "Assets/Resources/Characters/PairedBoltFirstPersonCandidate.prefab",
                new[] { "idle", "fire", "reload", "reload_empty" }, "Camera", true);
        }

        private static void PrepareSource(string sourcePath, string prefabPath, string[] names, string anchorName,
            bool normalizedViewOrigin = false)
        {
            string sourceDirectory = Path.GetDirectoryName(sourcePath).Replace('\\', '/');
            string textures = sourceDirectory + "/textures";
            foreach (string file in Directory.Exists(textures) ? Directory.GetFiles(textures, "*.png") : Array.Empty<string>())
            {
                var texture = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                texture.maxTextureSize = 4096;
                texture.sRGBTexture = file.EndsWith("_baseColor.png", StringComparison.Ordinal);
                texture.textureType = file.EndsWith("_normal.png", StringComparison.Ordinal) ?
                    TextureImporterType.NormalMap : TextureImporterType.Default;
                texture.SaveAndReimport();
            }
            AssetDatabase.ImportAsset(sourcePath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            var importer = new SerializedObject(AssetImporter.GetAtPath(sourcePath));
            SerializedProperty report = importer.FindProperty("reportItems");
            for (int i = 0; report != null && i < report.arraySize; i++)
            {
                SerializedProperty item = report.GetArrayElementAtIndex(i);
                LogType type = (LogType)item.FindPropertyRelative("type").intValue;
                SerializedProperty messages = item.FindPropertyRelative("messages");
                string text = string.Join("; ", Enumerable.Range(0, messages.arraySize)
                    .Select(index => messages.GetArrayElementAtIndex(index).stringValue));
                SerializedProperty code = item.FindPropertyRelative("code");
                text = code.enumDisplayNames[code.enumValueIndex] + "; " + text;
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    throw new InvalidOperationException("The original glTF import reported: " + text);
                Debug.Log("PAIRED IMPORT REPORT: " + type + "; " + text);
            }
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null) throw new InvalidOperationException("The licensed glTF must import before evaluation.");
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>().ToArray();
            foreach (string required in names)
                if (!clips.Any(clip => clip.name.EndsWith(required, StringComparison.Ordinal)))
                    throw new InvalidOperationException("The paired source is missing its authored " + required + " clip.");

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                root.name = "CC BY paired first person evaluation";
                foreach (Animation animation in root.GetComponentsInChildren<Animation>(true)) animation.enabled = false;
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                Animator[] animators = root.GetComponentsInChildren<Animator>(true);
                if (animators.Length > 1) throw new InvalidOperationException("The paired model requires one animation root.");
                Animator rig = animators.FirstOrDefault() ?? root.AddComponent<Animator>();
                string imported = sourceDirectory + "/Imported";
                Directory.CreateDirectory(imported);
                AssetDatabase.Refresh();
                string controllerPath = Path.ChangeExtension(prefabPath, ".controller");
                AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) ??
                    AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                AnimatorStateMachine machine = controller.layers[0].stateMachine;
                foreach (ChildAnimatorState state in machine.states) machine.RemoveState(state.state);
                var adapted = new AnimationClip[4];
                for (int index = 0; index < names.Length; index++)
                {
                    string stateName = ((PairedFirstPersonAction)index).ToString();
                    AnimationClip original = clips.First(clip => clip.name.EndsWith(names[index], StringComparison.Ordinal));
                    string path = imported + "/" + stateName + ".anim";
                    AnimationClip copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (copy == null)
                    {
                        copy = UnityEngine.Object.Instantiate(original);
                        AssetDatabase.CreateAsset(copy, path);
                    }
                    else EditorUtility.CopySerialized(original, copy);
                    copy.name = stateName;
                    var settings = AnimationUtility.GetAnimationClipSettings(copy);
                    settings.loopTime = index == 0;
                    AnimationUtility.SetAnimationClipSettings(copy, settings);
                    EditorUtility.SetDirty(copy);
                    adapted[index] = copy;
                    AnimatorState state = machine.AddState(stateName);
                    state.motion = copy;
                    if (index == 0) machine.defaultState = state;
                    Debug.Log("PAIRED BINDING: " + AnimationUtility.GetCurveBindings(copy).First().path);
                }
                Avatar avatar = AvatarBuilder.BuildGenericAvatar(rig.gameObject, "");
                if (!avatar.isValid) throw new InvalidOperationException("The original skeleton must form a valid generic rig.");
                string avatarPath = imported + "/PairedRig.avatar";
                Avatar storedAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath);
                if (storedAvatar == null) AssetDatabase.CreateAsset(avatar, avatarPath);
                else
                {
                    EditorUtility.CopySerialized(avatar, storedAvatar);
                    UnityEngine.Object.DestroyImmediate(avatar);
                    avatar = storedAvatar;
                    EditorUtility.SetDirty(avatar);
                }
                rig.avatar = avatar;
                rig.runtimeAnimatorController = controller;
                rig.applyRootMotion = false;
                rig.enabled = true;
                rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Transform anchor;
                if (normalizedViewOrigin)
                {
                    // The distributor reposed meshes around a glTF view origin, but retained the old scene camera.
                    anchor = new GameObject("Normalized glTF view origin").transform;
                    anchor.SetParent(root.transform, false);
                    anchor.localRotation = Quaternion.Euler(0, 180, 0);
                }
                else anchor = root.GetComponentsInChildren<Transform>(true).First(node => node.name == anchorName);
                var motion = root.AddComponent<PairedFirstPersonMotion>();
                motion.Configure(rig, anchor, adapted[0], adapted[1], adapted[2], adapted[3]);
                var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skins.Length == 0 || root.GetComponentsInChildren<Renderer>(true).Length < 2)
                    throw new InvalidOperationException("The source must contain skinned arms and visible weapon meshes.");
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    skin.updateWhenOffscreen = true;
                    if (normalizedViewOrigin && skin.sharedMesh.name == "arms_arms_0")
                    {
                        Material[] materials = skin.sharedMaterials;
                        for (int index = 0; index < materials.Length; index++)
                        {
                            Material original = materials[index];
                            if (!original.HasProperty("_Cull"))
                                throw new InvalidOperationException("The paired arm shader must support explicit face culling.");
                            string path = imported + "/ArmsSingleSided-" + index + ".mat";
                            Material adaptedMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
                            if (adaptedMaterial == null)
                            {
                                adaptedMaterial = UnityEngine.Object.Instantiate(original);
                                AssetDatabase.CreateAsset(adaptedMaterial, path);
                            }
                            else EditorUtility.CopySerialized(original, adaptedMaterial);
                            adaptedMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
                            adaptedMaterial.doubleSidedGI = false;
                            EditorUtility.SetDirty(adaptedMaterial);
                            materials[index] = adaptedMaterial;
                        }
                        skin.sharedMaterials = materials;
                    }
                    Debug.Log($"PAIRED SKIN: {skin.name}; vertices {skin.sharedMesh.vertexCount}; bones {skin.bones.Length}; " +
                        string.Join(", ", skin.sharedMaterials.Select(material => material.shader.name)));
                }
                motion.Sample(PairedFirstPersonAction.Idle, 0);
                foreach (AnimationClip clip in clips) Debug.Log($"PAIRED CLIP: {clip.name}; {clip.length:F4}s; legacy {clip.legacy}");
                foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                    if (node.name.Contains("Head_Cam") || node.name.Contains("Rif_") || node.name.Contains("BoneTwist"))
                        Debug.Log($"PAIRED NODE: {node.name}; position {node.position:F4}; forward {node.forward:F4}; up {node.up:F4}");
                if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath) == null)
                    throw new InvalidOperationException("Could not persist the paired candidate.");
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
