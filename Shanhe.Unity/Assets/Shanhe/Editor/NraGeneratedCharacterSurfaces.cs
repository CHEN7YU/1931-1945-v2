using System;
using UnityEditor;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class NraGeneratedCharacterSurfaces
    {
        private const string Generated = "Assets/Art/Characters/NraStudy/";
        private const string CottonAlbedo = Generated + "AOAI cotton twill albedo.png";
        private const string CottonNormal = Generated + "AOAI cotton twill normal.png";
        private const string LeatherAlbedo = Generated + "AOAI worn leather albedo.png";
        private const string LeatherNormal = Generated + "AOAI worn leather normal.png";

        [MenuItem("Shanhe/Apply AI character surface maps")]
        public static void ApplyGeneratedSurfaces()
        {
            foreach (string path in new[] { CottonAlbedo, CottonNormal, LeatherAlbedo, LeatherNormal })
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            Texture2D cottonAlbedo = LoadTexture(CottonAlbedo, false);
            Texture2D cottonNormal = LoadTexture(CottonNormal, true);
            Texture2D leatherAlbedo = LoadTexture(LeatherAlbedo, false);
            Texture2D leatherNormal = LoadTexture(LeatherNormal, true);

            ConfigureMaterial(Generated + "1937 cotton tunic.mat", cottonAlbedo, cottonNormal,
                new Vector2(3, 3), 0.32f, 0.2f);
            ConfigureMaterial(Generated + "Opposing khaki cotton.mat", cottonAlbedo, cottonNormal,
                new Vector2(3, 3), 0.32f, 0.2f);
            ConfigureMaterial(Generated + "Brown leather equipment.mat", leatherAlbedo, leatherNormal,
                new Vector2(2, 2), 0.24f, null);
            ConfigureMaterial(Generated + "Cartridge pouch leather.mat", leatherAlbedo, leatherNormal,
                new Vector2(2, 2), 0.24f, null);
            ConfigureMaterial(Generated + "Opposing brown footwear.mat", leatherAlbedo, leatherNormal,
                new Vector2(2, 2), 0.24f, null);

            AssetDatabase.SaveAssets();
            Debug.Log("Applied AOAI cotton and leather surface maps to the prepared character materials.");
        }

        private static Texture2D LoadTexture(string path, bool normalMap)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing generated character texture: " + path);

            TextureImporterType type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool sRgb = !normalMap;
            bool changed = importer.textureType != type || importer.sRGBTexture != sRgb ||
                importer.wrapMode != TextureWrapMode.Repeat || importer.filterMode != FilterMode.Trilinear ||
                importer.anisoLevel != 8 || !importer.mipmapEnabled || importer.maxTextureSize != 1024;
            if (changed)
            {
                importer.textureType = type;
                importer.sRGBTexture = sRgb;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) throw new InvalidOperationException("Could not import generated character texture: " + path);
            return texture;
        }

        private static void ConfigureMaterial(string path, Texture2D albedo, Texture2D normal,
            Vector2 tiling, float bumpScale, float? smoothness)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) throw new InvalidOperationException("Missing character material: " + path);

            material.SetTexture("_BaseMap", albedo);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTexture("_BumpMap", normal);
            material.SetTextureScale("_BumpMap", tiling);
            material.SetFloat("_BumpScale", bumpScale);
            if (smoothness.HasValue) material.SetFloat("_Smoothness", smoothness.Value);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
        }
    }
}
