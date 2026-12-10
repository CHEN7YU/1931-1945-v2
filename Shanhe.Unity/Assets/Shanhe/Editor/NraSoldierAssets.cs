using System;
using System.Collections.Generic;
using System.IO;
using Shanhe.Prototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shanhe.Editor
{
    public static class NraSoldierAssets
    {
        private const string SourcePath = "Assets/Art/Characters/Rocketbox/Military_Male_02.fbx";
        private const string HeadSourcePath = "Assets/Art/Characters/Rocketbox/Male_Adult_10.fbx";
        private const string Output = "Assets/Resources/Characters";
        private const string Generated = "Assets/Art/Characters/NraStudy";
        private const string TwillSource = "Assets/Art/Characters/UniformTwill";
        private static readonly Color UniformColor = new Color(0.45f, 0.46f, 0.36f);

        [MenuItem("Shanhe/Refresh rifleman clothing detail")]
        public static void RefreshClothingDetail()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/NraRifleman.prefab"), scene);
                if (root == null) throw new InvalidOperationException("The prepared rifleman prefab is missing.");
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var skin = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    r => r.name == "Licensed human skin");
                var pouches = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    r => r.name == "Leather cartridge pouches");
                var fasteners = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    r => r.name == "Sewn tunic fasteners");
                var stitches = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    r => r.name == "Cartridge pouch saddle stitches");
                var tunic = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    r => r.name == "Tunic and long sleeves");
                if (skin == null || pouches == null || fasteners == null || stitches == null || tunic == null)
                    throw new InvalidOperationException("The prepared rifleman is missing its skin or equipment.");
                Transform[] bones = skin.bones;
                tunic.sharedMaterial.SetColor("_BaseColor", UniformColor);
                EditorUtility.SetDirty(tunic.sharedMaterial);
                bool changed = false;
                changed |= RefreshGarment(root, bones, "Tunic and long sleeves", null, m => m.Tunic());
                changed |= RefreshGarment(root, bones, "Sewn tunic pockets", null, m => m.Pockets());
                changed |= RefreshGarment(root, bones, "Tunic placket and cuffs", null, m => m.Construction());
                changed |= RefreshGarment(root, bones, "Double stitched garment seams", null, m => m.Seams());
                changed |= RefreshGarment(root, bones, "Sewn tunic fasteners", null, m => m.Fasteners());
                changed |= RefreshGarment(root, bones, "Leather cartridge pouches", null, m => m.CartridgePouches());
                changed |= RefreshGarment(root, bones, "Cartridge pouch saddle stitches", null, m => m.CartridgeSeams());
                changed |= RefreshGarment(root, bones, "Cartridge pouch fastening studs", null, m => m.CartridgeStuds());
                changed |= RefreshGarment(root, bones, "Neck skin under collar", skin.sharedMaterial, m => m.NeckSkin());
                changed |= RefreshGarment(root, bones, "Leather shoulder strap", pouches.sharedMaterial, m => m.ShoulderStrap());
                changed |= RefreshGarment(root, bones, "Shoulder strap buckle", fasteners.sharedMaterial, m => m.ShoulderStrapBuckle());
                changed |= RefreshGarment(root, bones, "Shoulder strap stitching", stitches.sharedMaterial, m => m.ShoulderStrapSeams());
                if (changed && PrefabUtility.SaveAsPrefabAsset(root, Output + "/NraRifleman.prefab") == null)
                    throw new IOException("Could not save the dressed rifleman prefab.");
                var enemy = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/OpposingRifleman.prefab"), scene);
                if (enemy == null) throw new InvalidOperationException("The prepared opposing rifleman prefab is missing.");
                PrefabUtility.UnpackPrefabInstance(enemy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var enemySkin = Array.Find(enemy.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    r => r.name == "Licensed human skin");
                if (enemySkin == null) throw new InvalidOperationException("The opposing rifleman is missing its skin.");
                bool enemyChanged = RefreshGarment(enemy, enemySkin.bones, "Neck skin under collar",
                    enemySkin.sharedMaterial, m => m.NeckSkin());
                if (enemyChanged && PrefabUtility.SaveAsPrefabAsset(enemy, Output + "/OpposingRifleman.prefab") == null)
                    throw new IOException("Could not save the opposing rifleman prefab.");
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            NraFirstPersonAssets.RefreshSleeves();
        }

        private static bool RefreshGarment(GameObject root, Transform[] bones, string name, Material material,
            Action<NraUniformMesh> build)
        {
            var renderer = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name == name);
            if (renderer == null)
            {
                if (material == null) throw new InvalidOperationException("Missing prepared garment: " + name);
                AddGarment(root, bones, name, material, build);
                return true;
            }
            var builder = new NraUniformMesh(root.transform, bones);
            build(builder);
            Mesh mesh = Store(builder.Finish(name), name);
            bool changed = renderer.sharedMesh != mesh || (material != null && renderer.sharedMaterial != material);
            renderer.sharedMesh = mesh;
            if (material != null) renderer.sharedMaterial = material;
            return changed;
        }

        [MenuItem("Shanhe/Fit hidden rifleman scalp to helmets")]
        public static void PrepareHelmetFit()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/NraRifleman.prefab"), scene);
                var skin = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(),
                    r => r.name == "Licensed human skin");
                if (skin == null) throw new InvalidOperationException("The prepared rifleman skin is missing.");
                Store(ReplacementHead(skin, scene), "Head");
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [MenuItem("Shanhe/Prepare 1937 rifleman study")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Generated);
            AssetDatabase.Refresh();
            ConfigureModel(SourcePath);
            ConfigureModel(HeadSourcePath);
            foreach (string texture in new[] { "m024_head_color", "m024_head_normal", "sm024_body_color_acu", "sm024_body_normal" })
            {
                string path = "Assets/Art/Characters/Rocketbox/" + texture + ".tga";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null) throw new InvalidOperationException("Missing licensed skin map: " + path);
                importer.textureType = texture.EndsWith("normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !texture.EndsWith("normal");
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            Material skin = Material("Photographic skin", Color.white, 0.34f);
            skin.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/Rocketbox/m024_head_color.tga"));
            skin.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/Rocketbox/m024_head_normal.tga"));
            skin.SetFloat("_BumpScale", 0.55f);
            skin.EnableKeyword("_NORMALMAP");
            Material hands = Material("Uncovered hands", Color.white, 0.3f);
            hands.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/Rocketbox/sm024_body_color_acu.tga"));
            hands.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/Rocketbox/sm024_body_normal.tga"));
            hands.SetFloat("_BumpScale", 0.5f);
            hands.EnableKeyword("_NORMALMAP");
            Material cloth = Material("1937 cotton tunic", UniformColor, 0.13f);
            Material puttees = Material("Woven puttees", new Color(0.3f, 0.32f, 0.23f), 0.1f);
            Material leather = Material("Brown leather equipment", new Color(0.16f, 0.085f, 0.038f), 0.29f);
            Material pouchLeather = Material("Cartridge pouch leather", new Color(0.22f, 0.105f, 0.045f), 0.24f);
            Material leatherThread = Material("Waxed leather stitching", new Color(0.26f, 0.19f, 0.11f), 0.12f);
            ConfigurePouchLeather(pouchLeather);
            Material shoe = Material("Dark cloth shoes", new Color(0.055f, 0.052f, 0.043f), 0.12f);
            Material sole = Material("Worn shoe soles", new Color(0.09f, 0.08f, 0.055f), 0.1f);
            Material steel = Material("M1935 painted steel", new Color(0.16f, 0.19f, 0.13f), 0.32f);
            steel.SetFloat("_Metallic", 0.35f);
            Material brass = Material("Dull brass fasteners", new Color(0.32f, 0.23f, 0.1f), 0.32f);
            brass.SetFloat("_Metallic", 0.65f);
            Material tabs = Material("Infantry collar cloth", new Color(0.28f, 0.06f, 0.035f), 0.08f);
            Material thread = Material("Cotton seam thread", new Color(0.27f, 0.28f, 0.18f), 0.1f);
            Material redThread = Material("Collar tab sewing thread", new Color(0.36f, 0.12f, 0.08f), 0.08f);
            Material ventRecess = Material("Helmet vent recess", new Color(0.018f, 0.022f, 0.014f), 0.1f);
            Texture2D weave = Weave();
            Texture2D weaveNormal = WeaveNormal();
            foreach (Material material in new[] { puttees, shoe, tabs })
            {
                material.SetTexture("_BaseMap", weave);
                material.SetTextureScale("_BaseMap", new Vector2(12, 12));
                material.SetTexture("_BumpMap", weaveNormal);
                material.SetFloat("_BumpScale", 0.2f);
                material.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(material);
            }
            ConfigureTwill(cloth);
            RuntimeAnimatorController controller = Controller();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath), scene);
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = "1937 NRA 88th Division rifleman study";
                SkinnedMeshRenderer original = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (original == null) throw new InvalidOperationException("The licensed source has no skinned human mesh.");
                Transform[] bones = original.bones;
                Mesh sourceMesh = original.sharedMesh;
                Mesh head = ReplacementHead(original, scene);
                Mesh handMesh = Subset(sourceMesh, ArticulatedHandTriangles(sourceMesh, bones), "Licensed articulated hands");
                var handObject = new GameObject("Articulated hands");
                handObject.transform.SetParent(original.transform.parent, false);
                handObject.transform.localPosition = original.transform.localPosition;
                handObject.transform.localRotation = original.transform.localRotation;
                handObject.transform.localScale = original.transform.localScale;
                var handRenderer = handObject.AddComponent<SkinnedMeshRenderer>();
                handRenderer.sharedMesh = Store(handMesh, "Hands");
                handRenderer.bones = bones;
                handRenderer.rootBone = original.rootBone;
                handRenderer.sharedMaterial = hands;
                handRenderer.localBounds = original.localBounds;
                original.name = "Licensed human skin";
                original.sharedMesh = Store(head, "Head");
                original.sharedMaterials = new[] { skin };
                original.updateWhenOffscreen = true;
                AddGarment(root, bones, "Neck skin under collar", skin, m => m.NeckSkin());
                AddGarment(root, bones, "Tunic and long sleeves", cloth, m => m.Tunic());
                AddGarment(root, bones, "Sewn tunic pockets", cloth, m => m.Pockets());
                AddGarment(root, bones, "Tunic placket and cuffs", cloth, m => m.Construction());
                AddGarment(root, bones, "Double stitched garment seams", thread, m => m.Seams());
                AddGarment(root, bones, "Sewn tunic fasteners", brass, m => m.Fasteners());
                AddGarment(root, bones, "Period trousers", cloth, m => m.Trousers());
                AddGarment(root, bones, "Cloth leg wraps", puttees, m => m.Puttees());
                AddGarment(root, bones, "Cloth shoes", shoe, m => m.Shoes(false));
                AddGarment(root, bones, "Layered shoe soles", sole, m => m.Shoes(true));
                AddGarment(root, bones, "M1935 helmet shell", steel, m => m.Helmet());
                AddGarment(root, bones, "Standing tunic collar", cloth, m => m.Collar());
                AddGarment(root, bones, "Sewn infantry collar tabs", tabs, m => m.CollarTabs());
                AddGarment(root, bones, "Collar tab edge stitches", redThread, m => m.CollarTabStitches());
                AddGarment(root, bones, "Leather waist belt", leather, m => m.Belt());
                AddGarment(root, bones, "Leather cartridge pouches", pouchLeather, m => m.CartridgePouches());
                AddGarment(root, bones, "Cartridge pouch saddle stitches", leatherThread, m => m.CartridgeSeams());
                AddGarment(root, bones, "Cartridge pouch fastening studs", brass, m => m.CartridgeStuds());
                AddGarment(root, bones, "Leather shoulder strap", pouchLeather, m => m.ShoulderStrap());
                AddGarment(root, bones, "Shoulder strap buckle", brass, m => m.ShoulderStrapBuckle());
                AddGarment(root, bones, "Shoulder strap stitching", leatherThread, m => m.ShoulderStrapSeams());
                AddGarment(root, bones, "Helmet chinstrap", leather, m => m.Chinstrap());
                AddHelmetMark(root, Find(bones, "Head"));
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 vent = NraUniformMesh.HelmetSurface(5.2f, side * Mathf.PI * 0.5f);
                    vent.x += side * 0.001f;
                    Part(root, Find(bones, "Head"), "Helmet ventilation eyelet", vent,
                        new Vector3(0.003f, 0.008f, 0.008f), steel, true);
                    vent.x += side * 0.0015f;
                    Part(root, Find(bones, "Head"), "Helmet ventilation recess", vent,
                        new Vector3(0.001f, 0.0035f, 0.0035f), ventRecess, true);
                }
                Transform waist = Find(bones, "Spine");
                Part(root, waist, "Belt buckle", new Vector3(0, 1.07f, 0.128f), new Vector3(0.048f, 0.037f, 0.01f), brass);
                Animator animator = root.GetComponent<Animator>();
                if (animator == null || !animator.isHuman || !animator.avatar.isValid)
                    throw new InvalidOperationException("The source must provide a valid humanoid avatar.");
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                root.AddComponent<NraRifleman>();
                if (PrefabUtility.SaveAsPrefabAsset(root, Output + "/NraRifleman.prefab") == null)
                    throw new IOException("Could not save the dressed rifleman prefab.");
                PrepareOpposingRifleman(scene);
                NraFirstPersonAssets.Prepare();
                Debug.Log($"NRA STUDY: fitted licensed Male_Adult_10 head ({original.sharedMesh.vertexCount} vertices) to the existing rig and bare hands; no original modern uniform or cap.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            AssetDatabase.SaveAssets();
            NraGeneratedCharacterSurfaces.ApplyGeneratedSurfaces();
        }

        private static void PrepareOpposingRifleman(UnityEngine.SceneManagement.Scene scene)
        {
            GameObject enemy = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/NraRifleman.prefab"), scene);
            PrefabUtility.UnpackPrefabInstance(enemy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            enemy.name = "1937 opposing infantry prototype";
            Material khaki = Material("Opposing khaki cotton", new Color(0.52f, 0.43f, 0.27f), 0.13f);
            ConfigureTwill(khaki);
            Material thread = Material("Opposing khaki seams", new Color(0.35f, 0.29f, 0.18f), 0.12f);
            Material wraps = Material("Opposing woven wraps", new Color(0.4f, 0.35f, 0.23f), 0.1f);
            Material boots = Material("Opposing brown footwear", new Color(0.16f, 0.085f, 0.035f), 0.26f);
            Material helmet = Material("Type 90 olive steel", new Color(0.25f, 0.27f, 0.14f), 0.28f);
            helmet.SetFloat("_Metallic", 0.35f);
            Material badge = Material("Opposing dull helmet badge", new Color(0.38f, 0.29f, 0.12f), 0.3f);
            badge.SetFloat("_Metallic", 0.6f);
            Transform[] bones = null;
            foreach (Renderer renderer in enemy.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name == "Chinese white sun helmet mark" || renderer.name == "M1935 helmet shell" ||
                    renderer.name == "Sewn infantry collar tabs" || renderer.name == "Collar tab edge stitches" ||
                    renderer.name == "Helmet ventilation eyelet" || renderer.name == "Helmet ventilation recess" ||
                    renderer.name == "Leather shoulder strap" || renderer.name == "Shoulder strap buckle" ||
                    renderer.name == "Shoulder strap stitching")
                {
                    UnityEngine.Object.DestroyImmediate(renderer.gameObject);
                    continue;
                }
                if (renderer is SkinnedMeshRenderer skin && renderer.name == "Licensed human skin") bones = skin.bones;
                switch (renderer.sharedMaterial.name)
                {
                    case "1937 cotton tunic": renderer.sharedMaterial = khaki; break;
                    case "Cotton seam thread": renderer.sharedMaterial = thread; break;
                    case "Woven puttees": renderer.sharedMaterial = wraps; break;
                    case "Dark cloth shoes": renderer.sharedMaterial = boots; break;
                }
                if (renderer.name == "Helmet chinstrap") renderer.sharedMaterial = wraps;
            }
            if (bones == null) throw new InvalidOperationException("The opposing prototype requires the licensed human skeleton.");
            AddGarment(enemy, bones, "Type 90 inspired helmet", helmet, m => m.Helmet(true));
            AddGarment(enemy, bones, "Opposing army helmet star", badge, m => m.Type90Star());
            if (PrefabUtility.SaveAsPrefabAsset(enemy, Output + "/OpposingRifleman.prefab") == null)
                throw new IOException("Could not save the distinct opposing rifleman prototype.");
        }

        private static Mesh ReplacementHead(SkinnedMeshRenderer target, UnityEngine.SceneManagement.Scene scene)
        {
            GameObject donor = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(HeadSourcePath), scene);
            try
            {
                var source = donor.GetComponentInChildren<SkinnedMeshRenderer>();
                if (source == null) throw new InvalidOperationException("The selected head donor has no skinned mesh.");
                int slot = Array.FindIndex(source.sharedMaterials, m => m.name == "m024_head");
                if (slot < 0) throw new InvalidOperationException("The selected head skin material is missing.");
                Transform sourceHead = Find(source.bones, "Head"), targetHead = Find(target.bones, "Head");
                Matrix4x4 alignment = Matrix4x4.Translate(targetHead.position - sourceHead.position);
                Matrix4x4 conversion = target.transform.worldToLocalMatrix *
                    alignment * source.transform.localToWorldMatrix;
                Matrix4x4 toCharacter = target.transform.root.worldToLocalMatrix * alignment * source.transform.localToWorldMatrix;
                int[] skin = source.sharedMesh.GetTriangles(slot);
                Vector3[] sourceVertices = source.sharedMesh.vertices;
                var visible = new List<int>();
                for (int i = 0; i < skin.Length; i += 3)
                {
                    // Occluded scalp/hair must not protrude through the fitted helmet crown.
                    if (toCharacter.MultiplyPoint3x4(sourceVertices[skin[i]]).y > 1.775f ||
                        toCharacter.MultiplyPoint3x4(sourceVertices[skin[i + 1]]).y > 1.775f ||
                        toCharacter.MultiplyPoint3x4(sourceVertices[skin[i + 2]]).y > 1.775f) continue;
                    visible.Add(skin[i]); visible.Add(skin[i + 1]); visible.Add(skin[i + 2]);
                }
                Mesh result = Subset(source.sharedMesh, visible.ToArray(), "Licensed replacement head");
                Matrix4x4 normalMatrix = conversion.inverse.transpose;
                Vector3[] vertices = result.vertices, normals = result.normals;
                Vector4[] tangents = result.tangents;
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = conversion.MultiplyPoint3x4(vertices[i]);
                    normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
                    if (tangents.Length > 0)
                    {
                        Vector3 direction = conversion.MultiplyVector(tangents[i]).normalized;
                        tangents[i] = new Vector4(direction.x, direction.y, direction.z, tangents[i].w);
                    }
                }
                int[] remap = new int[source.bones.Length];
                for (int i = 0; i < remap.Length; i++)
                {
                    Transform bone = source.bones[i];
                    remap[i] = -1;
                    while (bone != null && remap[i] < 0)
                    {
                        string suffix = bone.name.Substring(bone.name.IndexOf(' ') + 1);
                        remap[i] = Array.FindIndex(target.bones, b => b.name.EndsWith(" " + suffix));
                        bone = bone.parent;
                    }
                }
                BoneWeight[] weights = result.boneWeights;
                for (int i = 0; i < weights.Length; i++)
                {
                    BoneWeight weight = weights[i];
                    int Map(int index, float amount)
                    {
                        if (amount <= 0) return 0;
                        if (remap[index] < 0) throw new InvalidOperationException("Unmapped replacement head bone: " + source.bones[index].name);
                        return remap[index];
                    }
                    weight.boneIndex0 = Map(weight.boneIndex0, weight.weight0);
                    weight.boneIndex1 = Map(weight.boneIndex1, weight.weight1);
                    weight.boneIndex2 = Map(weight.boneIndex2, weight.weight2);
                    weight.boneIndex3 = Map(weight.boneIndex3, weight.weight3);
                    weights[i] = weight;
                }
                result.vertices = vertices;
                result.normals = normals;
                if (tangents.Length > 0) result.tangents = tangents;
                result.boneWeights = weights;
                FitHiddenScalp(result, target);
                var bindposes = new Matrix4x4[target.bones.Length];
                for (int i = 0; i < bindposes.Length; i++)
                    bindposes[i] = target.bones[i].worldToLocalMatrix * target.transform.localToWorldMatrix;
                result.bindposes = bindposes;
                result.RecalculateBounds();
                return result;
            }
            finally { UnityEngine.Object.DestroyImmediate(donor); }
        }

        private static void FitHiddenScalp(Mesh mesh, SkinnedMeshRenderer target)
        {
            Vector3[] vertices = mesh.vertices;
            int adjusted = 0;
            foreach (bool type90 in new[] { false, true })
            {
                var builder = new NraUniformMesh(target.transform.root, target.bones);
                builder.Helmet(type90);
                Mesh shell = builder.Finish("Scalp fitting shell");
                try
                {
                    Vector3 center = shell.bounds.center;
                    Vector3[] points = shell.vertices;
                    int[] triangles = shell.triangles;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 point = target.transform.root.InverseTransformPoint(target.transform.TransformPoint(vertices[i]));
                        if (point.y <= 1.66f) continue;
                        Vector3 offset = point - center;
                        Vector3 direction = offset.normalized;
                        float surface = float.PositiveInfinity;
                        for (int t = 0; t < triangles.Length; t += 3)
                        {
                            Vector3 a = points[triangles[t]], edge1 = points[triangles[t + 1]] - a,
                                edge2 = points[triangles[t + 2]] - a;
                            Vector3 cross = Vector3.Cross(direction, edge2);
                            float determinant = Vector3.Dot(edge1, cross);
                            if (Mathf.Abs(determinant) < 0.00000001f) continue;
                            float inverse = 1 / determinant;
                            Vector3 start = center - a;
                            float u = Vector3.Dot(start, cross) * inverse;
                            if (u < 0 || u > 1) continue;
                            Vector3 q = Vector3.Cross(start, edge1);
                            float v = Vector3.Dot(direction, q) * inverse;
                            if (v < 0 || u + v > 1) continue;
                            float distance = Vector3.Dot(edge2, q) * inverse;
                            if (distance > 0) surface = Mathf.Min(surface, distance);
                        }
                        // Below the crown, rays through the open brim belong to exposed skin.
                        if (float.IsInfinity(surface) && point.y <= 1.735f) continue;
                        if (float.IsInfinity(surface))
                            throw new InvalidOperationException("A hidden scalp fitting ray missed the helmet.");
                        if (offset.magnitude <= surface - 0.004f) continue;
                        point = center + direction * (surface - 0.004f);
                        vertices[i] = target.transform.InverseTransformPoint(target.transform.root.TransformPoint(point));
                        adjusted++;
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(shell); }
            }
            mesh.vertices = vertices;
            Debug.Log($"HELMET FIT: {adjusted} hidden scalp adjustments against both actual shells; skin below the 1.66m shell skirt and open-brim directions unchanged.");
        }

        internal static void ConfigureModel(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing humanoid source: " + path);
            importer.isReadable = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }

        private static RuntimeAnimatorController Controller()
        {
            var clips = new AnimationClip[3];
            string[] names = { "Idle", "Walk", "Jog" };
            string[] files = { "m_idle_breathe_01.max", "m_walk_neutral.max", "m_run_neutral.max" };
            for (int i = 0; i < files.Length; i++)
            {
                string path = "Assets/Art/Characters/Rocketbox/Animations/" + files[i] + ".fbx";
                ConfigureModel(path);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                ModelImporterClipAnimation[] settings = importer.defaultClipAnimations;
                if (settings.Length != 1) throw new InvalidOperationException("Expected one motion take: " + path);
                settings[0].name = names[i];
                settings[0].loopTime = true;
                settings[0].loopPose = true;
                settings[0].lockRootRotation = true;
                settings[0].lockRootPositionXZ = true;
                settings[0].lockRootHeightY = true;
                settings[0].heightFromFeet = true;
                importer.clipAnimations = settings;
                importer.SaveAndReimport();
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) clips[i] = clip;
                if (clips[i] == null || !clips[i].humanMotion)
                    throw new InvalidOperationException("The imported clip cannot be retargeted to the humanoid: " + path);
            }
            string controllerPath = Generated + "/Rifleman.controller";
            if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var state = controller.layers[0].stateMachine.AddState("Locomotion");
            var tree = new BlendTree { name = "Idle walk jog", blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, controller);
            for (int i = 0; i < clips.Length; i++) tree.AddChild(clips[i], i);
            state.motion = tree;
            state.iKOnFeet = true;
            controller.layers[0].stateMachine.defaultState = state;
            foreach (string turn in new[] { "left_90", "right_180" })
            {
                string path = "Assets/Art/Characters/Rocketbox/Animations/m_turn_" + turn + ".max.fbx";
                ConfigureModel(path);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                ModelImporterClipAnimation[] settings = importer.defaultClipAnimations;
                if (settings.Length != 1) throw new InvalidOperationException("Expected one turn take: " + path);
                settings[0].name = turn == "left_90" ? "TurnLeft90" : "TurnRight180";
                settings[0].loopTime = false;
                settings[0].loopPose = false;
                settings[0].lockRootRotation = false;
                settings[0].keepOriginalOrientation = true;
                settings[0].lockRootPositionXZ = true;
                settings[0].lockRootHeightY = true;
                settings[0].heightFromFeet = true;
                importer.clipAnimations = settings;
                importer.SaveAndReimport();
                AnimationClip turnClip = null;
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) turnClip = clip;
                if (turnClip == null || !turnClip.humanMotion)
                    throw new InvalidOperationException("The turn take cannot be retargeted to the humanoid: " + path);
                var turnState = controller.layers[0].stateMachine.AddState(settings[0].name);
                turnState.motion = turnClip;
                turnState.iKOnFeet = true;
            }
            AddMirroredTurns(controller);
            NraCombatAnimationAssets.AddStates(controller);
            return controller;
        }

        [MenuItem("Shanhe/Prepare rifleman turn variants")]
        public static void PrepareTurnVariants()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Generated + "/Rifleman.controller");
            if (controller == null) throw new InvalidOperationException("Prepare the rifleman controller before adding turn variants.");
            AddMirroredTurns(controller);
            AssetDatabase.SaveAssets();
        }

        private static void AddMirroredTurns(AnimatorController controller)
        {
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (var names in new[] { (source: "TurnLeft90", target: "TurnRight90"),
                (source: "TurnRight180", target: "TurnLeft180") })
            {
                AnimatorState source = Array.Find(machine.states, state => state.state.name == names.source).state;
                if (source == null || !(source.motion is AnimationClip clip) || !clip.humanMotion)
                    throw new InvalidOperationException("The mirrored turn requires a humanoid source state: " + names.source);
                AnimatorState target = Array.Find(machine.states, state => state.state.name == names.target).state;
                if (target == null) target = machine.AddState(names.target);
                target.motion = clip;
                target.mirror = true;
                target.iKOnFeet = true;
                EditorUtility.SetDirty(target);
            }
            EditorUtility.SetDirty(controller);
        }

        private static Material Material(string name, Color color, float smoothness)
        {
            string path = Generated + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.name = name;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void AddHelmetMark(GameObject root, Transform head)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Original white sun helmet mark" };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1);
                    float r = p.magnitude;
                    float ray = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(Mathf.Atan2(p.y, p.x) * 12), 1.2f);
                    bool white = r < 0.34f || r > 0.43f && r < 0.45f + ray * 0.34f;
                    float wear = 0.82f + Mathf.PerlinNoise(x * 0.21f, y * 0.21f) * 0.18f;
                    pixels[y * size + x] = r > 0.94f ? Color.clear :
                        (white ? new Color(0.75f, 0.74f, 0.64f) : new Color(0.035f, 0.075f, 0.18f)) * wear;
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            string path = Generated + "/HelmetMark.asset";
            Texture2D saved = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (saved == null) { AssetDatabase.CreateAsset(texture, path); saved = texture; }
            else { EditorUtility.CopySerialized(texture, saved); UnityEngine.Object.DestroyImmediate(texture); }
            Material material = Material("White sun helmet paint", Color.white, 0.18f);
            material.SetTexture("_BaseMap", saved);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            var mesh = new Mesh { name = "Curved helmet paint patch" };
            const int divisions = 8;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int row = 0; row <= divisions; row++)
                for (int col = 0; col <= divisions; col++)
            {
                float u = col / (float)divisions, v = row / (float)divisions;
                Vector3 p = NraUniformMesh.HelmetSurface(Mathf.Lerp(4.2f, 5.8f, v),
                    -Mathf.PI * 0.5f + Mathf.Lerp(-0.17f, 0.17f, u));
                p.x -= 0.0007f;
                vertices.Add(p);
                uv.Add(new Vector2(u, 1 - v));
                if (row > 0 && col < divisions)
                {
                    int previous = (row - 1) * (divisions + 1) + col;
                    triangles.AddRange(new[] { previous, previous + divisions + 1, previous + 1,
                        previous + 1, previous + divisions + 1, previous + divisions + 2 });
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            var mark = new GameObject("Chinese white sun helmet mark");
            mark.transform.SetParent(root.transform, false);
            mark.AddComponent<MeshFilter>().sharedMesh = Store(mesh, "Helmet paint patch");
            mark.AddComponent<MeshRenderer>().sharedMaterial = material;
            mark.transform.SetParent(head, true);
        }

        private static void ConfigureTwill(Material material)
        {
            foreach (string map in new[] { "diff", "nor_gl", "rough" })
            {
                string path = TwillSource + "/denim_fabric_05_" + map + "_2k.jpg";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing CC0 twill map: " + path);
                importer.textureType = map == "nor_gl" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = map == "diff";
                importer.isReadable = map != "nor_gl";
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            Texture2D diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(TwillSource + "/denim_fabric_05_diff_2k.jpg");
            Texture2D roughness = AssetDatabase.LoadAssetAtPath<Texture2D>(TwillSource + "/denim_fabric_05_rough_2k.jpg");
            Color32[] color = diffuse.GetPixels32(), rough = roughness.GetPixels32();
            if (diffuse.width != roughness.width || diffuse.height != roughness.height)
                throw new InvalidOperationException("The twill PBR source maps must have matching dimensions.");
            float Luminance(Color32 p) => p.r * 0.2126f + p.g * 0.7152f + p.b * 0.0722f;
            double sum = 0;
            foreach (Color32 pixel in color) sum += Luminance(pixel);
            float mean = (float)(sum / color.Length);
            if (mean <= 0) throw new InvalidOperationException("The twill albedo has no usable luminance.");
            for (int i = 0; i < color.Length; i++)
            {
                byte value = (byte)Mathf.Clamp(Mathf.RoundToInt(Luminance(color[i]) / mean * 219), 0, 250);
                color[i] = new Color32(value, value, value, 255);
                rough[i] = new Color32(0, 0, 0, (byte)(255 - rough[i].r));
            }
            var albedo = new Texture2D(diffuse.width, diffuse.height, TextureFormat.RGBA32, true);
            albedo.SetPixels32(color);
            albedo.Apply(true, false);
            var gloss = new Texture2D(diffuse.width, diffuse.height, TextureFormat.RGBA32, true, true);
            gloss.SetPixels32(rough);
            gloss.Apply(true, false);
            material.SetTexture("_BaseMap", StoreTexture(albedo, "ScannedTwillAlbedo"));
            material.SetTextureScale("_BaseMap", new Vector2(3, 3));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TwillSource + "/denim_fabric_05_nor_gl_2k.jpg"));
            material.SetFloat("_BumpScale", 0.4f);
            material.SetTexture("_MetallicGlossMap", StoreTexture(gloss, "ScannedTwillGloss"));
            material.SetFloat("_Smoothness", 0.4f);
            material.SetFloat("_Metallic", 0);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
        }

        private static Texture2D StoreTexture(Texture2D texture, string name)
        {
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.anisoLevel = 4;
            string path = Generated + "/" + name + ".asset";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing == null) { AssetDatabase.CreateAsset(texture, path); return texture; }
            EditorUtility.CopySerialized(texture, existing);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(texture);
            return existing;
        }

        private static void ConfigurePouchLeather(Material material)
        {
            const int size = 256;
            var albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var color = new Color[size * size];
            var relief = new Color[size * size];
            float Grain(float x, float y) => Mathf.PerlinNoise(x * 0.39f, y * 0.39f) * 0.7f +
                Mathf.PerlinNoise(x * 0.11f + 31, y * 0.11f + 17) * 0.3f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float value = 0.82f + Grain(x, y) * 0.26f;
                    color[y * size + x] = new Color(value, value, value, 1);
                    relief[y * size + x] = new Color(0.5f + (Grain(x - 1, y) - Grain(x + 1, y)) * 0.18f,
                        0.5f + (Grain(x, y - 1) - Grain(x, y + 1)) * 0.18f, 1, 1);
                }
            albedo.SetPixels(color); albedo.Apply(true, false);
            normal.SetPixels(relief); normal.Apply(true, false);
            material.SetTexture("_BaseMap", StoreTexture(albedo, "OriginalLeatherGrain"));
            material.SetTexture("_BumpMap", StoreTexture(normal, "OriginalLeatherNormal"));
            material.SetFloat("_BumpScale", 0.25f);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
        }

        private static Texture2D Weave()
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Original cotton weave", wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float yarn = ((x / 2 + y / 2) % 2 == 0 ? 0.012f : -0.012f);
                    float value = 0.86f + yarn + (Mathf.PerlinNoise(x * 0.17f, y * 0.17f) - 0.5f) * 0.13f;
                    pixels[y * size + x] = new Color(value, value, value, 1);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            string path = Generated + "/CottonWeave.asset";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing == null) { AssetDatabase.CreateAsset(texture, path); return texture; }
            EditorUtility.CopySerialized(texture, existing);
            UnityEngine.Object.DestroyImmediate(texture);
            return existing;
        }

        private static Texture2D WeaveNormal()
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "Fine woven cotton normal" };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color(0.5f + Mathf.Sin(x * Mathf.PI * 0.5f) * 0.12f,
                        0.5f + Mathf.Sin(y * Mathf.PI * 0.5f) * 0.12f, 1, 1);
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            string path = Generated + "/CottonNormal.asset";
            Texture2D saved = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (saved == null) { AssetDatabase.CreateAsset(texture, path); return texture; }
            EditorUtility.CopySerialized(texture, saved);
            EditorUtility.SetDirty(saved);
            UnityEngine.Object.DestroyImmediate(texture);
            return saved;
        }

        private static Transform Find(Transform[] bones, string name)
        {
            Transform bone = Array.Find(bones, b => b.name.EndsWith(" " + name));
            if (bone == null) throw new InvalidOperationException("Missing humanoid bone: " + name);
            return bone;
        }

        private static void Part(GameObject root, Transform bone, string name, Vector3 position, Vector3 scale, Material material, bool round = false)
        {
            GameObject part = GameObject.CreatePrimitive(round ? PrimitiveType.Sphere : PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.SetParent(bone, true);
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void AddGarment(GameObject root, Transform[] bones, string name, Material material, Action<NraUniformMesh> build)
        {
            var builder = new NraUniformMesh(root.transform, bones);
            build(builder);
            var part = new GameObject(name);
            part.transform.SetParent(root.transform, false);
            var renderer = part.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = Store(builder.Finish(name), name);
            renderer.bones = bones;
            renderer.rootBone = Find(bones, "Pelvis");
            renderer.sharedMaterial = material;
            renderer.localBounds = new Bounds(Vector3.up * 0.95f, new Vector3(2, 2.2f, 2));
            renderer.updateWhenOffscreen = true;
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }

        internal static Mesh Store(Mesh mesh, string name)
        {
            string path = Generated + "/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            // Replace the native skin streams explicitly when switching source bone order.
            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.tangents = mesh.tangents;
            existing.uv = mesh.uv;
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.boneWeights = mesh.boneWeights;
            existing.bindposes = mesh.bindposes;
            existing.bounds = mesh.bounds;
            existing.name = mesh.name;
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            return existing;
        }

        private static int[] ArticulatedHandTriangles(Mesh mesh, Transform[] bones)
        {
            BoneWeight[] weights = mesh.boneWeights;
            var parents = new int[mesh.vertexCount];
            for (int i = 0; i < parents.Length; i++) parents[i] = i;
            int Group(int vertex)
            {
                while (parents[vertex] != vertex)
                {
                    parents[vertex] = parents[parents[vertex]];
                    vertex = parents[vertex];
                }
                return vertex;
            }
            int[] triangles = mesh.GetTriangles(0);
            var selected = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (!IsHand(weights[a], bones) || !IsHand(weights[b], bones) || !IsHand(weights[c], bones)) continue;
                parents[Group(b)] = Group(a);
                parents[Group(c)] = Group(a);
                selected.Add(a); selected.Add(b); selected.Add(c);
            }
            // The donor's separate modern cuff islands also have hand weights; keep only skin connected to fingers.
            var articulated = new HashSet<int>();
            foreach (int vertex in selected)
            {
                BoneWeight weight = weights[vertex];
                foreach ((int index, float value) in new[] { (weight.boneIndex0, weight.weight0), (weight.boneIndex1, weight.weight1),
                    (weight.boneIndex2, weight.weight2), (weight.boneIndex3, weight.weight3) })
                    if (value > 0.5f && bones[index].name.Contains("Finger")) articulated.Add(Group(vertex));
            }
            selected.RemoveAll(vertex => !articulated.Contains(Group(vertex)));
            if (selected.Count == 0) throw new InvalidOperationException("No reusable articulated hand skin was found.");
            return selected.ToArray();
        }

        private static bool IsHand(BoneWeight weight, Transform[] bones)
        {
            float amount = 0;
            foreach ((int index, float value) in new[] { (weight.boneIndex0, weight.weight0), (weight.boneIndex1, weight.weight1),
                (weight.boneIndex2, weight.weight2), (weight.boneIndex3, weight.weight3) })
                if (bones[index].name.Contains("Hand") || bones[index].name.Contains("Finger")) amount += value;
            return amount > 0.65f;
        }

        internal static Mesh Subset(Mesh source, int[] triangles, string name)
        {
            var remap = new Dictionary<int, int>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var weights = new List<BoneWeight>();
            Vector3[] sourceVertices = source.vertices;
            Vector3[] sourceNormals = source.normals;
            Vector4[] sourceTangents = source.tangents;
            Vector2[] sourceUv = source.uv;
            BoneWeight[] sourceWeights = source.boneWeights;
            int[] indices = new int[triangles.Length];
            for (int i = 0; i < triangles.Length; i++)
            {
                int old = triangles[i];
                if (!remap.TryGetValue(old, out int index))
                {
                    index = vertices.Count;
                    remap.Add(old, index);
                    vertices.Add(sourceVertices[old]);
                    normals.Add(sourceNormals[old]);
                    if (sourceTangents.Length > 0) tangents.Add(sourceTangents[old]);
                    uv.Add(sourceUv[old]);
                    weights.Add(sourceWeights[old]);
                }
                indices[i] = index;
            }
            var result = new Mesh { name = name };
            result.SetVertices(vertices);
            result.SetNormals(normals);
            if (tangents.Count > 0) result.SetTangents(tangents);
            result.SetUVs(0, uv);
            result.SetTriangles(indices, 0);
            result.boneWeights = weights.ToArray();
            result.bindposes = source.bindposes;
            result.RecalculateBounds();
            return result;
        }

        public static void InspectSource() => InspectModel(SourcePath);

        public static void InspectHeadSource() => InspectModel(HeadSourcePath);

        public static void InspectHandRig()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            foreach (Transform hand in source.GetComponentsInChildren<Transform>(true))
            {
                if (!hand.name.EndsWith(" L Hand") && !hand.name.EndsWith(" R Hand")) continue;
                Debug.Log($"HAND RIG {hand.name}: root position={hand.position:F5}, rotation={hand.rotation.eulerAngles:F3}");
                foreach (Transform joint in hand.GetComponentsInChildren<Transform>(true))
                    Debug.Log($"HAND JOINT {joint.name}: parent={joint.parent.name}, palm={hand.InverseTransformPoint(joint.position):F5}, " +
                        $"local={joint.localPosition:F5}, rotation={joint.localRotation.eulerAngles:F3}");
            }
        }

        private static void InspectModel(string sourcePath)
        {
            AssetDatabase.Refresh();
            var importer = (ModelImporter)AssetImporter.GetAtPath(sourcePath);
            if (importer == null) throw new InvalidOperationException("The licensed humanoid source is missing.");
            importer.isReadable = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            foreach (SkinnedMeshRenderer renderer in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string slots = string.Join(", ", Array.ConvertAll(renderer.sharedMaterials, m => m == null ? "missing" : m.name));
                Debug.Log($"SOURCE MESH {renderer.name}: {renderer.sharedMesh.vertexCount} vertices, bounds {renderer.bounds}, materials {slots}");
            }
            foreach (Transform bone in source.GetComponentsInChildren<Transform>(true))
                if (bone.name.Contains("Bip") && !bone.name.Contains("Finger"))
                    Debug.Log($"SOURCE BONE {bone.name}: {bone.position:F4}, parent {bone.parent?.name}");
            Animator animator = source.GetComponent<Animator>();
            Debug.Log($"SOURCE AVATAR valid={animator != null && animator.avatar != null && animator.avatar.isValid}, human={animator != null && animator.isHuman}");
        }
    }
}
