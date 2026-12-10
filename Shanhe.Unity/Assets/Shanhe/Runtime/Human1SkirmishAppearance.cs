using System;
using UnityEngine;

namespace Shanhe.Prototype
{
    public static class Human1SkirmishAppearance
    {
        public const string CommandLineSwitch = "-shanheHuman1SkirmishAppearance";
        public const string ResourcePath = "Characters/Human1Trial/Human1Uniform";
        public const string EditorPreferenceKey = "Shanhe.Human1SkirmishAppearance.Enabled";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static bool warningLogged;

        public static bool Enabled
        {
            get
            {
                foreach (string argument in Environment.GetCommandLineArgs())
                    if (string.Equals(argument, CommandLineSwitch, StringComparison.OrdinalIgnoreCase))
                        return true;
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(EditorPreferenceKey, false);
#else
                return false;
#endif
            }
        }

        public static GameObject ResolveSourcePrefab(GameObject fallback)
        {
            if (!Enabled) return fallback;

            GameObject candidate = Resources.Load<GameObject>(ResourcePath);
            Animator animator = candidate != null ? candidate.GetComponent<Animator>() : null;
            SkinnedMeshRenderer[] skins = candidate != null ?
                candidate.GetComponentsInChildren<SkinnedMeshRenderer>(true) : Array.Empty<SkinnedMeshRenderer>();
            bool valid = animator != null && animator.avatar != null && animator.isHuman &&
                animator.avatar.isValid && animator.avatar.isHuman && skins.Length > 0;
            if (valid)
            {
                foreach (SkinnedMeshRenderer skin in skins)
                    if (!HasValidSkinData(skin))
                    {
                        valid = false;
                        break;
                    }
            }
            if (valid) return candidate;

            if (!warningLogged)
            {
                warningLogged = true;
                Debug.LogWarning(
                    $"Human1 3v3 trial was enabled, but Resources/{ResourcePath} is not a valid skinned Humanoid. " +
                    "Keeping the existing 3v3 appearance.");
            }
            return fallback;
        }

        internal static void ApplyUniform(Renderer[] renderers, int squadSlot)
        {
            Color cloth;
            switch (squadSlot)
            {
                case 1: cloth = new Color32(131, 109, 72, 255); break;
                case 2: cloth = new Color32(88, 112, 106, 255); break;
                default: return;
            }

            var properties = new MaterialPropertyBlock();
            foreach (Renderer renderer in renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null || !material.HasProperty(BaseColor)) continue;
                    Color color;
                    switch (material.name)
                    {
                        case "1937 cotton tunic": color = cloth; break;
                        case "Woven puttees":
                        case "Cotton seam thread": color = Color.Lerp(cloth, Color.black, 0.26f); break;
                        default: continue;
                    }
                    renderer.GetPropertyBlock(properties, i);
                    properties.SetColor(BaseColor, color);
                    renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        private static bool HasValidSkinData(SkinnedMeshRenderer skin)
        {
            Mesh mesh = skin.sharedMesh;
            Transform[] bones = skin.bones;
            if (mesh == null || !mesh.isReadable || bones.Length == 0 || bones.Length != mesh.bindposes.Length ||
                mesh.boneWeights.Length != mesh.vertexCount)
                return false;
            foreach (Transform bone in bones)
                if (bone == null) return false;
            foreach (BoneWeight weight in mesh.boneWeights)
                if (weight.boneIndex0 < 0 || weight.boneIndex1 < 0 ||
                    weight.boneIndex2 < 0 || weight.boneIndex3 < 0 ||
                    weight.boneIndex0 >= bones.Length || weight.boneIndex1 >= bones.Length ||
                    weight.boneIndex2 >= bones.Length || weight.boneIndex3 >= bones.Length)
                    return false;
            return true;
        }
    }
}
