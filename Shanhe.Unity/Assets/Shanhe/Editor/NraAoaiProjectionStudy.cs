using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class NraAoaiProjectionStudy
    {
        private const string Source = "Assets/Resources/Characters/NraRifleman.prefab";
        private const string Folder = "Assets/Art/Characters/NraStudy/AoaiProjection";
        public const string Candidate = "Assets/Resources/Characters/NraRifleman AOAI projection.prefab";
        private const int Sides = 48;
        private const int Pad = 12;

        [MenuItem("Shanhe/Create AOAI projection candidate")]
        public static void PrepareCandidate()
        {
            GameObject original = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (original == null) throw new InvalidOperationException("The prepared rifleman is missing: " + Source);
            Texture2D uniformTexture = LoadTexture("AOAI projected uniform.png");
            Texture2D trousersTexture = LoadTexture("AOAI projected trousers.png");
            Texture2D wrapsTexture = LoadTexture("AOAI projected leg wraps.png");
            Texture2D faceTexture = LoadTexture("AOAI projected face.png");
            Texture2D helmetTexture = LoadTexture("AOAI projected helmet.png");
            GameObject candidate = (GameObject)PrefabUtility.InstantiatePrefab(original);
            if (candidate == null) throw new InvalidOperationException("Could not instantiate the source rifleman.");
            try
            {
                candidate.name = "NraRifleman AOAI projection";
                SkinnedMeshRenderer tunic = Part(candidate, "Tunic and long sleeves");
                SkinnedMeshRenderer trousers = Part(candidate, "Period trousers");
                SkinnedMeshRenderer wraps = Part(candidate, "Cloth leg wraps");
                SkinnedMeshRenderer head = Part(candidate, "Licensed human skin");
                SkinnedMeshRenderer helmet = Part(candidate, "M1935 helmet shell");
                SkinnedMeshRenderer shoes = Part(candidate, "Cloth shoes");
                SkinnedMeshRenderer soles = Part(candidate, "Layered shoe soles");
                Material uniform = SaveMaterial("AOAI projected uniform.mat", tunic.sharedMaterial, uniformTexture, false);
                Material pants = SaveMaterial("AOAI projected trousers.mat", trousers.sharedMaterial, trousersTexture, false);
                Material wrapSurface = SaveMaterial("AOAI projected leg wraps.mat", wraps.sharedMaterial, wrapsTexture, false);
                Material face = SaveMaterial("AOAI projected face.mat", head.sharedMaterial, faceTexture, true);
                Material helmetSurface = SaveMaterial("AOAI projected helmet.mat", helmet.sharedMaterial, helmetTexture, true);
                Material leatherTemplate = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/Art/Characters/NraStudy/Opposing brown footwear.mat");
                if (leatherTemplate == null)
                    throw new InvalidOperationException("The generated leather footwear material is missing.");
                Texture leatherTexture = leatherTemplate.GetTexture("_BaseMap");
                Material footwear = SaveMaterial("AOAI projected footwear.mat", leatherTemplate, leatherTexture, false);
                footwear.SetColor("_BaseColor", new Color(0.3f, 0.2f, 0.105f, 1));
                footwear.SetTextureScale("_BaseMap", leatherTemplate.GetTextureScale("_BaseMap"));
                footwear.SetTextureScale("_BumpMap", leatherTemplate.GetTextureScale("_BumpMap"));
                footwear.SetFloat("_BumpScale", leatherTemplate.GetFloat("_BumpScale"));
                footwear.SetFloat("_Smoothness", leatherTemplate.GetFloat("_Smoothness"));
                footwear.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(footwear);

                ApplyMesh(tunic, "Tunic projected.asset", mesh => RemapTunic(mesh));
                tunic.sharedMaterial = uniform;
                SkinnedMeshRenderer pockets = Part(candidate, "Sewn tunic pockets");
                ApplyMesh(pockets, "Pockets projected.asset", mesh => RemapPockets(mesh));
                pockets.sharedMaterial = uniform;
                SkinnedMeshRenderer construction = Part(candidate, "Tunic placket and cuffs");
                ApplyMesh(construction, "Construction projected.asset", mesh => RemapConstruction(mesh));
                construction.sharedMaterial = uniform;
                foreach (string part in new[] { "Double stitched garment seams", "Sewn tunic fasteners" })
                {
                    SkinnedMeshRenderer renderer = Part(candidate, part);
                    ApplyMesh(renderer, part + " projected.asset", mesh => ShapeHem(mesh));
                }
                ApplyMesh(trousers, "Trousers projected.asset", mesh => RemapTrousers(mesh, trousers, candidate.transform));
                trousers.sharedMaterial = pants;
                ApplyMesh(wraps, "Leg wraps projected.asset", RemapLegWraps);
                wraps.sharedMaterial = wrapSurface;
                ApplyMesh(shoes, "Footwear projected.asset",
                    mesh => ShapeFootwear(mesh, shoes, candidate.transform, false));
                shoes.sharedMaterial = footwear;
                ApplyMesh(soles, "Footwear soles projected.asset",
                    mesh => ShapeFootwear(mesh, soles, candidate.transform, true));
                head.sharedMaterial = face;
                helmet.sharedMaterial = helmetSurface;
                AssetDatabase.SaveAssets();
                if (PrefabUtility.SaveAsPrefabAsset(candidate, Candidate) == null)
                    throw new InvalidOperationException("Could not save the AOAI projection candidate.");
                AssetDatabase.SaveAssets();
                Debug.Log("Created isolated AOAI projection candidate: " + Candidate);
            }
            finally { UnityEngine.Object.DestroyImmediate(candidate); }
        }

        [MenuItem("Shanhe/Select AOAI projection candidate")]
        public static void SelectCandidate()
        {
            GameObject candidate = AssetDatabase.LoadAssetAtPath<GameObject>(Candidate);
            if (candidate == null) throw new InvalidOperationException("Create the AOAI projection candidate first.");
            Selection.activeObject = candidate;
            EditorGUIUtility.PingObject(candidate);
        }

        private static Texture2D LoadTexture(string name)
        {
            string path = Folder + "/" + name;
            if (!File.Exists(path)) throw new InvalidOperationException("Missing AOAI projection image: " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Could not import AOAI image: " + path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ??
                throw new InvalidOperationException("Could not load AOAI image: " + path);
        }

        private static SkinnedMeshRenderer Part(GameObject root, string name)
        {
            SkinnedMeshRenderer renderer = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                item => item.name == name);
            if (renderer == null || renderer.sharedMesh == null)
                throw new InvalidOperationException("The source rifleman is missing a skinned part: " + name);
            return renderer;
        }

        private static Material SaveMaterial(string name, Material source, Texture texture, bool face)
        {
            if (source == null) throw new InvalidOperationException("The source part has no material: " + name);
            string path = Folder + "/" + name;
            Material result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result == null)
            {
                result = new Material(source);
                AssetDatabase.CreateAsset(result, path);
            }
            else
            {
                result.shader = source.shader;
                result.CopyPropertiesFromMaterial(source);
            }
            result.name = Path.GetFileNameWithoutExtension(name);
            result.SetTexture("_BaseMap", texture);
            result.SetTextureScale("_BaseMap", Vector2.one);
            result.SetTextureOffset("_BaseMap", Vector2.zero);
            result.SetColor("_BaseColor", Color.white);
            if (!face)
            {
                result.SetTextureScale("_BumpMap", new Vector2(8, 8));
                result.SetFloat("_BumpScale", 0.2f);
                result.SetFloat("_Smoothness", 0.2f);
            }
            EditorUtility.SetDirty(result);
            return result;
        }

        private static void ApplyMesh(SkinnedMeshRenderer renderer, string name, Action<Mesh> edit)
        {
            Mesh source = renderer.sharedMesh;
            Mesh copy = UnityEngine.Object.Instantiate(source);
            copy.name = Path.GetFileNameWithoutExtension(name);
            edit(copy);
            copy.RecalculateBounds();
            copy.RecalculateNormals();
            copy.RecalculateTangents();
            string path = Folder + "/" + name;
            Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(copy, path);
                saved = copy;
            }
            else
            {
                EditorUtility.CopySerialized(copy, saved);
                UnityEngine.Object.DestroyImmediate(copy);
                EditorUtility.SetDirty(saved);
            }
            renderer.sharedMesh = saved;
        }

        private static Vector2 UniformUV(int column, int row, float u, float v)
        {
            const float size = 1024;
            const float inner = size - 2 * Pad - 1;
            return new Vector2((column * size + Pad + 0.5f + Mathf.Clamp01(u) * inner) / (size * 2),
                (row * size + Pad + 0.5f + Mathf.Clamp01(v) * inner) / (size * 2));
        }

        private static Vector2 TrouserUV(int column, float u, float v)
        {
            const float size = 1024;
            const float inner = size - 2 * Pad - 1;
            return new Vector2((column * size + Pad + 0.5f + Mathf.Clamp01(u) * inner) / (size * 2),
                (Pad + 0.5f + Mathf.Clamp01(v) * inner) / size);
        }

        private static float BodyHeight(float y) => Mathf.InverseLerp(0.79f, 1.515f, y);

        private static void RemapTunic(Mesh mesh)
        {
            const int bodyCount = 97 * (Sides + 1);
            const int sleeveCount = 41 * (Sides + 1);
            if (mesh.vertexCount != bodyCount + 2 * sleeveCount)
                throw new InvalidOperationException("The tunic topology changed; AOAI projection cannot be applied safely.");
            Vector3[] vertices = mesh.vertices;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < bodyCount; i++)
                uv[i] = UniformUV(0, 1, (i % (Sides + 1)) / (float)Sides, BodyHeight(vertices[i].y));
            for (int sleeve = 0; sleeve < 2; sleeve++)
                for (int i = 0; i < sleeveCount; i++)
                {
                    float u = (i % (Sides + 1)) / (float)Sides;
                    float v = 1 - (i / (Sides + 1)) / 40f;
                    uv[bodyCount + sleeve * sleeveCount + i] = UniformUV(sleeve == 0 ? 1 : 0,
                        sleeve == 0 ? 1 : 0, u, v);
                }
            mesh.uv = uv;
            ShapeHem(mesh, bodyCount);
        }

        private static void RemapPockets(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            Vector2[] old = mesh.uv;
            if (mesh.vertexCount != 1296 || old.Length != vertices.Length)
                throw new InvalidOperationException("The pocket topology changed; AOAI projection cannot be applied safely.");
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                uv[i] = UniformUV(0, 1, Mathf.Repeat(old[i].x, 1), BodyHeight(vertices[i].y));
            mesh.uv = uv;
            ShapeHem(mesh);
        }

        private static void RemapConstruction(Mesh mesh)
        {
            const int frontCount = 81 * 3;
            const int cuffCount = 5 * (Sides + 1);
            if (mesh.vertexCount != frontCount + 2 * cuffCount)
                throw new InvalidOperationException("The tunic construction topology changed; projection cannot be applied safely.");
            Vector3[] vertices = mesh.vertices;
            Vector2[] old = mesh.uv;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < frontCount; i++)
                uv[i] = UniformUV(0, 1, Mathf.Repeat(old[i].x, 1), BodyHeight(vertices[i].y));
            for (int sleeve = 0; sleeve < 2; sleeve++)
                for (int i = 0; i < cuffCount; i++)
                {
                    float u = (i % (Sides + 1)) / (float)Sides;
                    float t = Mathf.Lerp(0.965f, 1, (i / (Sides + 1)) / 4f);
                    uv[frontCount + sleeve * cuffCount + i] = UniformUV(sleeve == 0 ? 1 : 0,
                        sleeve == 0 ? 1 : 0, u, 1 - t);
                }
            mesh.uv = uv;
            ShapeHem(mesh, frontCount);
        }

        private static void ShapeHem(Mesh mesh, int count = -1)
        {
            Vector3[] vertices = mesh.vertices;
            if (count < 0) count = vertices.Length;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = vertices[i];
                float flare = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.07f, 0.82f, p.y));
                p.x *= 1 + 0.07f * flare;
                p.z = (p.z + 0.012f) * (1 + 0.035f * flare) - 0.012f;
                vertices[i] = p;
            }
            mesh.vertices = vertices;
        }

        private static void RemapTrousers(Mesh mesh, SkinnedMeshRenderer renderer, Transform root)
        {
            const int legCount = 23 * (Sides + 1);
            if (mesh.vertexCount != 2 * legCount)
                throw new InvalidOperationException("The trouser topology changed; AOAI projection cannot be applied safely.");
            Vector3[] vertices = mesh.vertices;
            var uv = new Vector2[vertices.Length];
            for (int leg = 0; leg < 2; leg++)
            {
                string side = leg == 0 ? "L" : "R";
                Vector3 hip = Bone(renderer, root, side + " Thigh") + Vector3.up * 0.08f;
                Vector3 knee = Bone(renderer, root, side + " Calf");
                Vector3 ankle = Bone(renderer, root, side + " Foot");
                Vector3 cuff = Vector3.Lerp(ankle, knee, Mathf.InverseLerp(ankle.y, knee.y, 0.44f));
                for (int i = 0; i < legCount; i++)
                {
                    float t = (i / (Sides + 1)) / 22f;
                    Vector3 center = t < 0.58f ? Vector3.Lerp(hip, knee, t / 0.58f) :
                        Vector3.Lerp(knee, cuff, (t - 0.58f) / 0.42f);
                    float fullness = Mathf.Sin(Mathf.PI * t);
                    int index = leg * legCount + i;
                    Vector3 p = vertices[index];
                    float angle = (i % (Sides + 1)) / (float)Sides * Mathf.PI * 2;
                    float hemGather = Mathf.Exp(-Mathf.Pow((t - 0.88f) / 0.075f, 2));
                    float ripple = 0.004f * hemGather * Mathf.Cos(angle * 6 + leg * 0.7f);
                    float width = 1 + 0.08f * fullness * fullness + 0.12f * hemGather;
                    p.x = center.x + (p.x - center.x) * width + Mathf.Sin(angle) * ripple;
                    p.z = center.z + (p.z - center.z) * (1 + 0.04f * fullness * fullness +
                        0.12f * hemGather) + Mathf.Cos(angle) * ripple;
                    vertices[index] = p;
                    uv[index] = TrouserUV(leg, (i % (Sides + 1)) / (float)Sides, 1 - t);
                }
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
        }

        private static void ShapeFootwear(Mesh mesh, SkinnedMeshRenderer renderer, Transform root, bool sole)
        {
            const int shoeCount = 17 * (Sides + 1);
            if (mesh.vertexCount != 2 * shoeCount)
                throw new InvalidOperationException("The footwear topology changed; projection cannot be applied safely.");
            Vector3[] vertices = mesh.vertices;
            for (int shoe = 0; shoe < 2; shoe++)
            {
                string side = shoe == 0 ? "L" : "R";
                Vector3 ankle = Bone(renderer, root, side + " Foot");
                Vector3 forward = Bone(renderer, root, side + " Toe0") - ankle;
                forward.y = 0;
                if (forward.sqrMagnitude < 0.0001f)
                    throw new InvalidOperationException("The footwear toe direction is invalid: " + side);
                forward.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                for (int i = 0; i < shoeCount; i++)
                {
                    int row = i / (Sides + 1);
                    float t = row / 16f;
                    int index = shoe * shoeCount + i;
                    Vector3 p = vertices[index];
                    Vector3 offset = p - ankle;
                    float along = Vector3.Dot(offset, forward) * 1.04f;
                    float toeCap = Mathf.Lerp(1, 1.28f, Mathf.SmoothStep(0.62f, 0.96f, t));
                    float across = Vector3.Dot(offset, right) * (sole ? 1.16f : 1.12f * toeCap);
                    Vector3 horizontal = ankle + forward * along + right * across;
                    p.x = horizontal.x;
                    p.z = horizontal.z;
                    if (sole)
                    {
                        p.y = 0.003f + Mathf.Max(0, p.y - 0.002f) * 1.25f;
                    }
                    else
                    {
                        float top = Mathf.Lerp(0.09f, 0.045f, Mathf.SmoothStep(0, 1, t));
                        float topness = Mathf.Clamp01((p.y - 0.025f) / top);
                        p.y += 0.012f * (1 - Mathf.SmoothStep(0.35f, 1, t)) * topness;
                    }
                    vertices[index] = p;
                }
            }
            mesh.vertices = vertices;
        }

        private static void RemapLegWraps(Mesh mesh)
        {
            const int legCount = 37 * (Sides + 1);
            if (mesh.vertexCount != 2 * legCount)
                throw new InvalidOperationException("The leg wrap topology changed; projection cannot be applied safely.");
            var uv = new Vector2[mesh.vertexCount];
            for (int leg = 0; leg < 2; leg++)
                for (int i = 0; i < legCount; i++)
                    uv[leg * legCount + i] = TrouserUV(leg, (i % (Sides + 1)) / (float)Sides,
                        (i / (Sides + 1)) / 36f);
            mesh.uv = uv;
        }

        private static Vector3 Bone(SkinnedMeshRenderer renderer, Transform root, string name)
        {
            Transform bone = Array.Find(renderer.bones, item => item != null && item.name.EndsWith(" " + name));
            if (bone == null) throw new InvalidOperationException("The source rifleman is missing bone: " + name);
            return root.InverseTransformPoint(bone.position);
        }
    }
}
