using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Shanhe.Editor
{
    public static partial class NraSoldierAssets
    {
        private static void ApplyStudyPortrait(GameObject root, SkinnedMeshRenderer head)
        {
            var neck = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                r => r.name == "Neck skin under collar");
            if (neck == null)
                throw new InvalidOperationException("Missing neck on " + root.name);

            Material original = head.sharedMaterial;
            var albedo = original.GetTexture("_BaseMap") as Texture2D;
            if (albedo == null)
                throw new InvalidOperationException("Missing Rocketbox head albedo on " + root.name);
            Material portrait = StudyMaterial("Nra study portrait skin", original);
            portrait.SetTexture("_BaseMap", BakePortraitAlbedo(albedo));
            portrait.SetFloat("_Smoothness", 1f);
            portrait.SetFloat("_SmoothnessTextureChannel", 1f);
            portrait.SetFloat("_BumpScale", 0.72f);
            portrait.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(portrait);

            head.sharedMesh = Store(BuildPortraitHead(head), "Nra study portrait head");
            head.sharedMaterial = portrait;
            UnityEngine.Object.DestroyImmediate(neck.gameObject);
        }

        private static Texture2D BakePortraitAlbedo(Texture2D source)
        {
            string sourcePath = AssetDatabase.GetAssetPath(source);
            var importer = AssetImporter.GetAtPath(sourcePath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("Cannot read portrait atlas: " + sourcePath);
            bool wasReadable = importer.isReadable;
            int width = source.width, height = source.height;
            Color32[] pixels;
            try
            {
                if (!wasReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }
                pixels = AssetDatabase.LoadAssetAtPath<Texture2D>(sourcePath).GetPixels32();
            }
            finally
            {
                if (!wasReadable)
                {
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                }
            }

            var graded = new Color32[pixels.Length];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                float u = (x + 0.5f) / width, v = (y + 0.5f) / height;
                Color32 original = pixels[i];
                float eye = Region(u, v, 0.263f, 0.067f, 0.073f, 0.071f);
                if (eye > 0)
                {
                    // Lift the two baked catchlights out of the iris; URP supplies the moving glint.
                    float reflection = Mathf.Max(Region(u, v, 0.254f, 0.072f, 0.0067f, 0.008f),
                        Region(u, v, 0.271f, 0.069f, 0.0058f, 0.0058f));
                    int reflectedRow = Mathf.Clamp(Mathf.FloorToInt((0.134f - v) * height), 0, height - 1);
                    Color32 iris = pixels[reflectedRow * width + x];
                    float r = Mathf.Lerp(original.r, iris.r, reflection);
                    float g = Mathf.Lerp(original.g, iris.g, reflection);
                    float b = Mathf.Lerp(original.b, iris.b, reflection);
                    float eyeTone = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                    graded[i] = new Color32(Channel(Mathf.Lerp(r, eyeTone * 0.83f, eye * 0.58f)),
                        Channel(Mathf.Lerp(g, eyeTone * 0.80f, eye * 0.58f)),
                        Channel(Mathf.Lerp(b, eyeTone * 0.77f, eye * 0.58f)),
                        Channel(Mathf.Lerp(0.20f, 0.72f, eye) * 255f));
                    continue;
                }

                float skin = Ramp(0.29f, 0.36f, v) * Ramp(60f, 132f, original.r) *
                    Ramp(18f, 52f, original.r - original.b);
                if (skin <= 0f)
                {
                    graded[i] = new Color32(original.r, original.g, original.b, Channel(0.20f * 255f));
                    continue;
                }

                float luma = 0.2126f * original.r + 0.7152f * original.g + 0.0722f * original.b;
                float midtone = 0.93f * luma - 0.22f * Mathf.Max(0f, luma - 128f);
                float cheeks = Mathf.Max(Region(u, v, 0.354f, 0.657f, 0.105f, 0.072f),
                    Region(u, v, 0.659f, 0.654f, 0.102f, 0.069f));
                float ears = Mathf.Max(Region(u, v, 0.245f, 0.625f, 0.040f, 0.062f),
                    Region(u, v, 0.751f, 0.625f, 0.043f, 0.061f));
                float lips = Region(u, v, 0.503f, 0.596f, 0.081f, 0.019f);
                float beard = Region(u, v, 0.50f, 0.559f, 0.14f, 0.057f) * (1f - lips);
                float nose = Region(u, v, 0.502f, 0.676f, 0.038f, 0.069f);
                float forehead = Region(u, v, 0.50f, 0.779f, 0.093f, 0.069f);
                float flush = 5f * cheeks + 9f * ears + 6f * lips + 3f * nose;
                float variation = (Mathf.PerlinNoise(u * 53f, v * 52f) - 0.5f) * 4f *
                    Ramp(0.05f, 0.18f, Mathf.Min(u, 1f - u));
                float smoothness = 0.18f + 0.18f * nose + 0.22f * lips + 0.075f * forehead - 0.05f * beard;
                graded[i] = new Color32(
                    Channel(Mathf.Lerp(original.r, midtone + (original.r - luma) * 0.65f + flush - beard * 4f + variation, skin)),
                    Channel(Mathf.Lerp(original.g, midtone + (original.g - luma) * 0.81f - flush * 0.25f + variation, skin)),
                    Channel(Mathf.Lerp(original.b, midtone + (original.b - luma) * 0.47f + beard * 3f + variation, skin)),
                    Channel(Mathf.Lerp(0.20f, smoothness, skin) * 255f));
            }
            BlendNapePadding(graded, width, height);

            // URP Lit packs smoothness into the opaque albedo alpha. Mips keep it stable at gameplay distance.
            string path = Generated + "/Nra study portrait albedo.png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels32(graded);
                texture.Apply();
                byte[] png = texture.EncodeToPNG();
                if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(png))
                {
                    File.WriteAllBytes(path, png);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
            var output = AssetImporter.GetAtPath(path) as TextureImporter;
            if (output == null) throw new IOException("Could not import portrait atlas: " + path);
            if (output.alphaSource != TextureImporterAlphaSource.FromInput || output.alphaIsTransparency ||
                output.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                output.alphaSource = TextureImporterAlphaSource.FromInput;
                output.alphaIsTransparency = false;
                output.textureCompression = TextureImporterCompression.CompressedHQ;
                output.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void BlendNapePadding(Color32[] pixels, int width, int height)
        {
            float RearEdge(float u) => 0.501f - 0.98f * Mathf.Max(0f, Mathf.Min(u, 1f - u) - 0.112f);
            var tones = new Color[width];
            // Pad the unfolded nape with local skin tone, not long streaks from the atlas edge.
            for (int x = 0; x < width; x++)
            {
                if (Mathf.Min(x, width - x - 1) >= width * 0.2f) continue;
                for (int tap = -3; tap <= 3; tap++)
                {
                    int column = (x + tap * width / 180 + width) % width;
                    int row = Mathf.FloorToInt((RearEdge((column + 0.5f) / width) + 0.003f) * height);
                    tones[x] += (Color)pixels[row * width + column] / 7f;
                }
            }
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float rear = 1f - Ramp(0.14f, 0.20f, Mathf.Min(u, 1f - u));
                if (rear <= 0f) continue;
                float edge = RearEdge(u);
                for (int y = (int)((edge - 0.05f) * height); y < edge * height; y++)
                {
                    float v = (y + 0.5f) / height;
                    float blend = rear * Ramp(0.003f, 0.027f, edge - v);
                    float angle = 2f * Mathf.PI * u;
                    float grain = (Mathf.PerlinNoise(3f * Mathf.Sin(angle), 57f * v + 3f * Mathf.Cos(angle)) - 0.5f) * 0.026f;
                    int i = y * width + x;
                    pixels[i] = Color.Lerp(pixels[i], tones[x] + new Color(grain, grain, grain, 0f), blend);
                }
            }
        }

        private static float Ramp(float from, float to, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        private static float Region(float u, float v, float x, float y, float width, float height)
        {
            float dx = (u - x) / width, dy = (v - y) / height;
            return 1f - Ramp(0.13f, 1f, dx * dx + dy * dy);
        }

        private static byte Channel(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);

        private static Mesh BuildPortraitHead(SkinnedMeshRenderer head)
        {
            Mesh source = head.sharedMesh;
            var vertices = new List<Vector3>(source.vertices);
            var normals = new List<Vector3>(source.normals);
            var tangents = new List<Vector4>(source.tangents);
            var uv = new List<Vector2>(source.uv);
            var weights = new List<BoneWeight>(source.boneWeights);
            var triangles = new List<int>(source.triangles);
            Matrix4x4 toCharacter = head.transform.root.worldToLocalMatrix * head.transform.localToWorldMatrix;
            Matrix4x4 toHead = toCharacter.inverse;
            var border = new HashSet<(int from, int to)>();

            // Lower the center of the upper eyelids, keeping the corners and eyeballs in place.
            for (int i = 0; i < vertices.Count; i++)
            {
                if (uv[i].y < 0.722f) continue;
                Vector3 p = toCharacter.MultiplyPoint3x4(vertices[i]);
                float lid = Region(Mathf.Abs(p.x), p.y, 0.0345f, 1.691f, 0.016f, 0.012f) *
                    Ramp(0.722f, 0.728f, uv[i].y) * Ramp(0.103f, 0.109f, p.z);
                vertices[i] -= toHead.MultiplyVector(Vector3.up * (lid * 0.0015f));
            }

            bool OnNeck(int i) => uv[i].y > 0.32f && uv[i].y < 0.51f &&
                toCharacter.MultiplyPoint3x4(vertices[i]).y < 1.58f;
            void Collect(int a, int b)
            {
                if (OnNeck(a) && OnNeck(b) && !border.Remove((b, a))) border.Add((a, b));
            }
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Collect(triangles[i], triangles[i + 1]);
                Collect(triangles[i + 1], triangles[i + 2]);
                Collect(triangles[i + 2], triangles[i]);
            }
            if (border.Count == 0)
                throw new InvalidOperationException("Could not find the Rocketbox neck opening.");

            // Extend the donor's open edge into the tunic, instead of intersecting it with a flat-topped cylinder.
            var previous = new Dictionary<int, int>();
            foreach (var (a, b) in border)
            {
                previous[a] = a;
                previous[b] = b;
            }
            const int rows = 4;
            for (int row = 1; row <= rows; row++)
            {
                float t = row / (float)rows;
                var next = new Dictionary<int, int>(previous.Count);
                foreach (int i in previous.Keys)
                {
                    Vector3 p = toCharacter.MultiplyPoint3x4(vertices[i]);
                    Vector3 foot = new Vector3(p.x * 1.12f, 1.473f, p.z * 1.12f);
                    next.Add(i, vertices.Count);
                    vertices.Add(toHead.MultiplyPoint3x4(Vector3.Lerp(p, foot, t)));
                    Vector3 radial = toHead.MultiplyVector(new Vector3(p.x, 0f, p.z)).normalized;
                    normals.Add(Vector3.Slerp(normals[i], radial, t));
                    tangents.Add(tangents[i]);
                    float throat = Ramp(0.13f, 0.38f, Mathf.Min(uv[i].x, 1f - uv[i].x));
                    uv.Add(uv[i] + Vector2.up * (t * Mathf.Lerp(-0.035f, 0.025f, throat)));
                    weights.Add(weights[i]);
                }
                foreach (var (a, b) in border)
                {
                    triangles.Add(previous[b]); triangles.Add(previous[a]); triangles.Add(next[b]);
                    triangles.Add(previous[a]); triangles.Add(next[a]); triangles.Add(next[b]);
                }
                previous = next;
            }

            Mesh result = UnityEngine.Object.Instantiate(source);
            result.name = "Nra study portrait head";
            result.SetVertices(vertices);
            result.SetNormals(normals);
            result.SetTangents(tangents);
            result.SetUVs(0, uv);
            result.boneWeights = weights.ToArray();
            result.SetTriangles(triangles, 0);
            return result;
        }
    }
}
