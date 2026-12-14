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
    public static partial class NraSoldierAssets
    {
        private const string SourcePath = "Assets/Art/Characters/Rocketbox/Military_Male_02.fbx";
        private const string HeadSourcePath = "Assets/Art/Characters/Rocketbox/Male_Adult_10.fbx";
        private const string Output = "Assets/Resources/Characters";
        private const string Generated = "Assets/Art/Characters/NraStudy";
        private const string TwillSource = "Assets/Art/Characters/UniformTwill";
        private static readonly Color UniformColor = new Color(0.45f, 0.46f, 0.36f);
        private static readonly Color NraStudyBlueGrey = new Color(0.36f, 0.40f, 0.45f);

        [MenuItem("Shanhe/Prepare four uniform studies")]
        public static void PrepareFourUniformStudies()
        {
            PrepareInfantryUniformStudies();
            PrepareOfficerUniformStudies();
        }

        [MenuItem("Shanhe/Prepare infantry uniform studies")]
        public static void PrepareInfantryUniformStudies()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Texture2D clothSurface = BuildStudyClothSurface();
                Texture2D leatherSurface = BuildStudyLeatherSurface();
                Texture2D leatherPolish = BuildStudyLeatherPolish();
                Texture2D steelSurface = BuildStudySurface("Uniform study painted steel", null, 0.26f, 19);
                PrepareInfantryUniformStudy(scene, false, clothSurface, leatherSurface, leatherPolish, steelSurface);
                PrepareInfantryUniformStudy(scene, true, clothSurface, leatherSurface, leatherPolish, steelSurface);
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void PrepareInfantryUniformStudy(UnityEngine.SceneManagement.Scene scene, bool opposing,
            Texture2D clothSurface, Texture2D leatherSurface, Texture2D leatherPolish, Texture2D steelSurface)
        {
            string source = opposing ? "OpposingRifleman" : "NraRifleman";
            string variant = opposing ? "OpposingInfantryStudy" : "NraInfantryStudy";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/" + source + ".prefab");
            if (prefab == null) throw new InvalidOperationException("Missing source uniform: " + source);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = variant;
            var skin = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                r => r.name == "Licensed human skin");
            var tunic = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                r => r.name == "Tunic and long sleeves");
            if (skin == null || tunic == null || tunic.sharedMaterial == null)
                throw new InvalidOperationException("Missing skinned body or tunic on " + source);
            if (!opposing) ApplyStudyPortrait(root, skin);
            Transform[] bones = skin.bones;
            Material cloth = StudyMaterial(variant + " wool cotton", tunic.sharedMaterial);
            cloth.SetTexture("_BaseMap", clothSurface);
            cloth.SetColor("_BaseColor", opposing ? new Color(0.55f, 0.48f, 0.32f) : NraStudyBlueGrey);
            cloth.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(cloth);
            Material canvas = StudyMaterial(variant + " canvas", RequiredUniformMaterial("Woven puttees"));
            canvas.SetTexture("_BaseMap", clothSurface);
            canvas.SetTextureScale("_BaseMap", new Vector2(3, 3));
            canvas.SetColor("_BaseColor", opposing ? new Color(0.49f, 0.43f, 0.30f) : new Color(0.54f, 0.48f, 0.36f));
            canvas.SetFloat("_Smoothness", 0.12f);
            EditorUtility.SetDirty(canvas);
            Material wraps = StudyMaterial(variant + " cloth wraps", canvas);
            wraps.SetColor("_BaseColor", opposing ? new Color(0.43f, 0.37f, 0.26f) : new Color(0.32f, 0.36f, 0.41f));
            EditorUtility.SetDirty(wraps);
            Material wornLeather = RequiredUniformMaterial("Cartridge pouch leather");
            Material boots = StudyMaterial(variant + " worn boot leather", wornLeather);
            boots.SetColor("_BaseColor", opposing ? new Color(0.30f, 0.21f, 0.15f) : new Color(0.24f, 0.21f, 0.18f));
            CoatStudyLeather(boots, wornLeather, leatherSurface, leatherPolish, 0.54f, 0.49f, 0.84f);
            Material harness = StudyMaterial(variant + " waxed belt leather", wornLeather);
            harness.SetColor("_BaseColor", new Color(0.36f, 0.226f, 0.145f));
            CoatStudyLeather(harness, wornLeather, leatherSurface, leatherPolish, 0.64f, 0.75f, 0.85f);
            Material pouches = StudyMaterial(variant + " pouch leather", wornLeather);
            pouches.SetColor("_BaseColor", harness.GetColor("_BaseColor"));
            CoatStudyLeather(pouches, wornLeather, leatherSurface, leatherPolish, 0.55f, 0.58f, 0.78f);
            Material lace = Material(variant + " boot laces", new Color(0.14f, 0.12f, 0.095f), 0.16f);
            Material seams = Material(variant + " cloth seams", opposing ?
                new Color(0.34f, 0.29f, 0.19f) : new Color(0.25f, 0.28f, 0.25f), 0.08f);
            Material fittings = Material(variant + " worn brass", new Color(0.49f, 0.37f, 0.23f), 0.34f);
            fittings.SetFloat("_Metallic", 0.45f);
            EditorUtility.SetDirty(fittings);
            Material sole = RequiredUniformMaterial("Worn shoe soles");
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                switch (renderer.name)
                {
                    case "Tunic and long sleeves":
                    case "Sewn tunic pockets":
                    case "Tunic placket and cuffs":
                    case "Double stitched garment seams":
                    case "Sewn tunic fasteners":
                    case "Period trousers":
                    case "Cloth shoes":
                    case "Layered shoe soles":
                    case "Leather shoulder strap":
                    case "Shoulder strap buckle":
                    case "Shoulder strap stitching":
                    case "Cloth leg wraps":
                    case "Leather waist belt":
                    case "Belt buckle":
                    case "Chinese white sun helmet mark":
                    case "Sewn infantry collar tabs":
                    case "Collar tab edge stitches":
                        UnityEngine.Object.DestroyImmediate(renderer.gameObject);
                        break;
                    case "Leather cartridge pouches":
                        renderer.sharedMaterial = pouches;
                        break;
                    case "M1935 helmet shell":
                    case "Type 90 inspired helmet":
                        Material helmet = StudyMaterial(variant + " field painted steel", renderer.sharedMaterial);
                        helmet.SetTexture("_BaseMap", steelSurface);
                        helmet.SetColor("_BaseColor", opposing ? new Color(0.27f, 0.29f, 0.17f) :
                            new Color(0.21f, 0.24f, 0.25f));
                        helmet.SetFloat("_Smoothness", 0.38f);
                        EditorUtility.SetDirty(helmet);
                        renderer.sharedMaterial = helmet;
                        if (!opposing)
                        {
                            if (!(renderer is SkinnedMeshRenderer shell))
                                throw new InvalidOperationException("The M1935 study requires a skinned helmet.");
                            FinishM35StudySteel(helmet);
                            const string meshName = "Infantry study M1935 helmet shell";
                            var builder = new NraUniformMesh(root.transform, shell.bones, infantryStudy: true);
                            builder.Helmet();
                            shell.sharedMesh = Store(builder.Finish(meshName), meshName);
                        }
                        break;
                    case "Helmet chinstrap":
                        if (!opposing) UnityEngine.Object.DestroyImmediate(renderer.gameObject);
                        break;
                    case "Helmet ventilation eyelet":
                    case "Helmet ventilation recess":
                        if (!opposing)
                        {
                            Vector3 point = root.transform.InverseTransformPoint(renderer.transform.position);
                            point.x *= 1.08f;
                            point.z = 0.004f + (point.z - 0.004f) * 1.05f;
                            point.y += 0.003f;
                            renderer.transform.position = root.transform.TransformPoint(point);
                        }
                        break;
                    case "Standing tunic collar":
                        renderer.sharedMaterial = cloth;
                        break;
                }
            }
            void Fitted(string name, Material material, Action<NraUniformMesh> build) =>
                AddGarment(root, bones, name, material, build, infantryStudy: true, assetName: "Infantry study " + name);
            Fitted("Infantry tunic and sleeves", cloth, m => m.Tunic());
            Fitted("Infantry pocket flaps", cloth, m => m.Pockets());
            Fitted("Infantry placket and cuffs", cloth, m => m.Construction());
            Fitted("Infantry seam stitching", seams, m => m.Seams());
            Fitted("Infantry buttons", fittings, m => m.Fasteners());
            AddGarment(root, bones, "Infantry trousers", cloth, m => m.Trousers(tailoredThighs: !opposing),
                infantryStudy: true, assetName: opposing ? "Infantry study Infantry trousers" : "Nra infantry study trousers");
            Fitted("Infantry wrapped puttees", wraps, m => m.Puttees());
            Fitted("Infantry short boots", boots, m => m.OfficerBootFeet(false));
            Fitted("Infantry boot soles", sole, m => m.OfficerBootFeet(true));
            Fitted("Infantry boot laces", lace, m => m.InfantryBootDetails());
            Fitted("Infantry cross harness", canvas, m => m.InfantryCrossHarness());
            Fitted("Infantry harness buckles", fittings, m =>
            {
                m.InfantryHarnessHardware();
                m.InfantryPackBuckles();
                m.OfficerWaistBuckle();
            });
            Fitted("Infantry waist belt", harness, m => m.Belt());
            Fitted("Infantry field pack", canvas, m => m.InfantryPack());
            Fitted("Infantry pack webbing", canvas, m => m.InfantryPackWebbing());
            AddGarment(root, bones, "Infantry field bags", canvas,
                m => m.InfantryFieldEquipment(nraSatchelOnly: !opposing), infantryStudy: true,
                assetName: opposing ? "Infantry study Infantry field bags" : "Nra infantry study satchel");
            AddGarment(root, bones, "Infantry satchel flap", canvas,
                m => m.InfantryEquipmentFlaps(mirrored: !opposing), infantryStudy: true,
                assetName: opposing ? "Infantry study Infantry satchel flap" : "Nra infantry study satchel flap");
            if (!opposing)
            {
                Material canteen = StudyMaterial("Nra infantry canteen canvas", canvas);
                canteen.SetColor("_BaseColor", new Color(0.38f, 0.35f, 0.31f));
                EditorUtility.SetDirty(canteen);
                Material canteenCap = Material("Nra infantry canteen cap", new Color(0.13f, 0.15f, 0.15f), 0.38f);
                Material canteenSeam = Material("Nra infantry canteen seams", new Color(0.22f, 0.20f, 0.17f), 0.12f);
                Fitted("Infantry canteen", canteen, m => m.NraCanteen(false));
                Fitted("Infantry canteen cap", canteenCap, m => m.NraCanteen(true));
                Fitted("Infantry canteen seam", canteenSeam, m => m.NraCanteenSeams());
            }
            AddStudyCollar(root, bones, cloth, variant, false, opposing);
            if (!opposing)
            {
                Material insignia = NraStudyHeadwearInsignia();
                Fitted("Helmet chinstrap", RequiredUniformMaterial("Cartridge pouch leather"), m => m.Chinstrap());
                Fitted("Infantry helmet badge", insignia, m => m.InfantryHelmetBadge());
                Fitted("Infantry sleeve patch", NraSleevePatchMaterial(clothSurface), m => m.NraSleevePatch());
            }
            if (PrefabUtility.SaveAsPrefabAsset(root, Output + "/" + variant + ".prefab") == null)
                throw new IOException("Could not save " + variant);
        }

        private static Material StudyMaterial(string name, Material source)
        {
            string path = Generated + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            else material.CopyPropertiesFromMaterial(source);
            material.name = name;
            EditorUtility.SetDirty(material);
            return material;
        }

        [MenuItem("Shanhe/Prepare officer uniform studies")]
        public static void PrepareOfficerUniformStudies()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Texture2D clothSurface = BuildStudyClothSurface();
                Texture2D leatherSurface = BuildStudyLeatherSurface();
                Texture2D leatherPolish = BuildStudyLeatherPolish();
                PrepareOfficerUniformStudy(scene, false, clothSurface, leatherSurface, leatherPolish);
                PrepareOfficerUniformStudy(scene, true, clothSurface, leatherSurface, leatherPolish);
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void PrepareOfficerUniformStudy(UnityEngine.SceneManagement.Scene scene, bool opposing,
            Texture2D clothSurface, Texture2D leatherSurface, Texture2D leatherPolish)
        {
            string source = opposing ? "OpposingRifleman" : "NraRifleman";
            string variant = opposing ? "OpposingOfficer" : "NraOfficer";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/" + source + ".prefab");
            if (prefab == null) throw new InvalidOperationException("Missing source uniform: " + source);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = variant + " uniform study";
            var skin = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                r => r.name == "Licensed human skin");
            if (skin == null) throw new InvalidOperationException("Missing humanoid skin on " + source);
            if (!opposing) ApplyStudyPortrait(root, skin);
            Transform[] bones = skin.bones;
            var tunic = Array.Find(root.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                r => r.name == "Tunic and long sleeves");
            if (tunic == null || tunic.sharedMaterial == null)
                throw new InvalidOperationException("Missing tunic on " + source);
            Material cloth = StudyMaterial(variant + " cotton", tunic.sharedMaterial);
            cloth.SetTexture("_BaseMap", clothSurface);
            cloth.SetColor("_BaseColor", opposing ? new Color(0.55f, 0.48f, 0.34f) : NraStudyBlueGrey);
            EditorUtility.SetDirty(cloth);
            Material gloves = Material(variant + " white gloves", new Color(0.86f, 0.85f, 0.78f), 0.12f);
            Material visor = Material(variant + " cap visor",
                opposing ? new Color(0.23f, 0.131f, 0.075f) : new Color(0.055f, 0.058f, 0.064f), 0.35f);
            Material capStrap = opposing ? visor : Material("Nra officer cap satin leather strap",
                new Color(0.087f, 0.091f, 0.102f), 0.32f);
            Material boots = Material(variant + " polished boots",
                opposing ? new Color(0.26f, 0.154f, 0.109f) : new Color(0.145f, 0.139f, 0.124f), 0.53f);
            Material harness = Material("Officer satin strap leather", new Color(0.34f, 0.186f, 0.113f), 0.34f);
            Material belt = Material("Officer mahogany harness", harness.GetColor("_BaseColor"), 0.34f);
            Material seam = Material("Officer muted stitching", new Color(0.34f, 0.30f, 0.22f), 0.12f);
            Material trim = Material("Officer dull brass", new Color(0.64f, 0.46f, 0.23f), 0.28f);
            trim.SetFloat("_Metallic", 0.55f);
            trim.SetFloat("_Smoothness", 0.4f);
            EditorUtility.SetDirty(trim);
            Material sole = RequiredUniformMaterial("Worn shoe soles");
            Material wornLeather = RequiredUniformMaterial("Cartridge pouch leather");
            ConfigureStudyLeather(harness, wornLeather, leatherSurface, 0.23f);
            CoatStudyLeather(belt, wornLeather, leatherSurface, leatherPolish, 0.65f, 0.75f, 0.85f);
            CoatStudyLeather(boots, wornLeather, leatherSurface, leatherPolish, 0.69f, 0.88f, 0.90f);
            CoatStudyLeather(visor, wornLeather, leatherSurface, leatherPolish,
                opposing ? 0.46f : 0.79f, opposing ? 0.36f : 0.90f, opposing ? 0.80f : 0.92f);
            if (!opposing) ConfigureStudyLeather(capStrap, wornLeather, leatherSurface, 0.32f);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                switch (renderer.name)
                {
                    case "M1935 helmet shell":
                    case "Type 90 inspired helmet":
                    case "Opposing army helmet star":
                    case "Chinese white sun helmet mark":
                    case "Helmet ventilation eyelet":
                    case "Helmet ventilation recess":
                    case "Helmet chinstrap":
                    case "Tunic and long sleeves":
                    case "Sewn tunic pockets":
                    case "Tunic placket and cuffs":
                    case "Double stitched garment seams":
                    case "Sewn tunic fasteners":
                    case "Period trousers":
                    case "Sewn infantry collar tabs":
                    case "Collar tab edge stitches":
                    case "Leather waist belt":
                    case "Belt buckle":
                    case "Leather shoulder strap":
                    case "Shoulder strap buckle":
                    case "Shoulder strap stitching":
                    case "Leather cartridge pouches":
                    case "Cartridge pouch saddle stitches":
                    case "Cartridge pouch fastening studs":
                    case "Cloth leg wraps":
                    case "Cloth shoes":
                    case "Layered shoe soles":
                        UnityEngine.Object.DestroyImmediate(renderer.gameObject);
                        break;
                    case "Articulated hands":
                        renderer.sharedMaterial = gloves;
                        break;
                    case "Standing tunic collar":
                        renderer.sharedMaterial = cloth;
                        break;
                }
            }
            void Fitted(string name, Material material, Action<NraUniformMesh> build, bool factionSpecific = false) =>
                AddGarment(root, bones, name, material, build, officer: true,
                    assetName: factionSpecific && opposing ? "Opposing " + name : name);

            Fitted("Officer cloth cap", cloth, m => m.OfficerCap(opposing), factionSpecific: true);
            AddGarment(root, bones, "Officer cap visor", visor, m => m.OfficerVisor(opposing), officer: true,
                assetName: opposing ? "Officer cap visor" : "Nra officer cap visor");
            Fitted("Officer cap leather band", capStrap, m => m.OfficerCapBand(opposing), factionSpecific: true);
            Fitted("Officer cap badge", opposing ? trim : NraStudyHeadwearInsignia(),
                m => m.OfficerCapBadge(opposing), factionSpecific: true);
            if (!opposing)
            {
                Material capBand = StudyMaterial("Nra officer cap woven band", cloth);
                Material welts = StudyMaterial("Nra officer cap blue-grey piping", cloth);
                capBand.SetColor("_BaseColor", new Color(0.28f, 0.32f, 0.37f));
                welts.SetColor("_BaseColor", new Color(0.31f, 0.35f, 0.40f));
                EditorUtility.SetDirty(capBand);
                EditorUtility.SetDirty(welts);
                Fitted("Officer cap woven band", capBand, m => m.OfficerCapClothBand());
                Fitted("Officer cap welt seams", welts, m => m.OfficerCapWelts());
                Fitted("Officer sleeve patch", NraSleevePatchMaterial(clothSurface), m => m.NraSleevePatch());
            }
            Fitted("Officer tailored tunic", cloth, m => m.Tunic());
            Fitted("Officer four pocket flaps", cloth, m => m.Pockets());
            Fitted("Officer placket and cuffs", cloth, m => m.Construction());
            Fitted("Officer tailored seams", seam, m => m.Seams());
            AddGarment(root, bones, "Officer trousers", cloth, m => m.Trousers(tailoredThighs: !opposing),
                officer: true, assetName: opposing ? "Officer trousers" : "Nra officer study trousers");
            Fitted("Officer tall boot shafts", boots, m => m.OfficerBootShafts());
            Fitted("Officer boot uppers", boots, m => m.OfficerBootFeet(false));
            Fitted("Officer boot soles", sole, m => m.OfficerBootFeet(true));
            AddStudyCollar(root, bones, cloth, variant, true, opposing);
            Fitted("Officer waist belt", belt, m => m.Belt());
            AddGarment(root, bones, "Officer shoulder strap", harness, m => m.ShoulderStrap(mirrored: !opposing),
                officer: true, assetName: opposing ? "Officer shoulder strap" : "Nra officer shoulder strap");
            Fitted("Officer brass fittings", trim, m =>
            {
                m.Fasteners();
                m.OfficerWaistBuckle();
                m.ShoulderStrapBuckle(mirrored: !opposing);
            }, factionSpecific: true);
            if (!opposing)
                Fitted("Officer chest cloth patch", NraOfficerChestPatchMaterial(), m => m.OfficerChestPatch());
            if (PrefabUtility.SaveAsPrefabAsset(root, Output + "/" + variant + ".prefab") == null)
                throw new IOException("Could not save " + variant);
        }

        private static void AddStudyCollar(GameObject root, Transform[] bones, Material cloth, string variant,
            bool officer, bool opposing)
        {
            string role = officer ? "Officer" : "Infantry";
            Material facing = Material(variant + " rank cloth",
                opposing ? new Color(0.48f, 0.071f, 0.046f) :
                officer ? new Color(0.48f, 0.30f, 0.108f) : new Color(0.19f, 0.24f, 0.30f), 0.15f);
            Material edge = Material(variant + " collar piping",
                officer ? new Color(0.69f, 0.60f, 0.42f) :
                opposing ? new Color(0.45f, 0.38f, 0.25f) : new Color(0.43f, 0.48f, 0.53f), 0.12f);
            Material embroidery = Material(variant + " collar embroidery",
                officer || opposing ? new Color(0.88f, 0.65f, 0.31f) : new Color(0.70f, 0.74f, 0.77f), 0.24f);
            void CollarPart(string part, Material material, Action<NraUniformMesh> build, bool factionSpecific = false)
            {
                string name = role + " " + part;
                string assetName = factionSpecific && opposing ? "Opposing " + name : name;
                AddGarment(root, bones, name, material, build, officer: officer, infantryStudy: !officer, assetName: assetName);
            }
            CollarPart("folded collar", cloth, m => m.StudyFoldedCollar());
            CollarPart("collar piping", edge, m => m.StudyCollarPiping());
            CollarPart("collar tabs", facing, m => m.StudyRankTabs());
            CollarPart("collar embroidery", embroidery, m => m.StudyCollarEmbroidery(opposing), factionSpecific: true);
        }

        private static Material RequiredUniformMaterial(string name)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + name + ".mat");
            if (material == null) throw new InvalidOperationException("Missing prepared uniform material: " + name);
            return material;
        }

        private static Material NraStudyHeadwearInsignia()
        {
            Material original = RequiredUniformMaterial("White sun helmet paint");
            var source = original.GetTexture("_BaseMap") as Texture2D;
            if (source == null) throw new InvalidOperationException("Missing white sun insignia texture.");
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true);
            Color[] pixels = source.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];
                if (pixel.grayscale > 0.30f && pixel.a > 0)
                {
                    float alpha = pixel.a;
                    pixel = Color.Lerp(pixel, Color.white, 0.80f);
                    pixel.a = alpha;
                    pixels[i] = pixel;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            Texture2D saved = StoreTexture(texture, "Nra study bright headwear insignia");
            saved.wrapMode = TextureWrapMode.Clamp;
            EditorUtility.SetDirty(saved);
            Material material = StudyMaterial("Nra study bright white sun", original);
            material.SetTexture("_BaseMap", saved);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D BuildStudyClothSurface() =>
            BuildStudySurface("Uniform study twill wear", RequiredStudyAlbedo("ScannedTwillAlbedo"), 0.13f, 71);

        private static void FinishM35StudySteel(Material helmet)
        {
            const int size = 256;
            var paint = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var relief = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var albedo = new Color[size * size];
            var normals = new Color[size * size];
            var pits = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float broad = TileStudyNoise(u, v, 9, 47, 21);
                    float cloudy = TileStudyNoise(u, v, 4, 17, 61);
                    float speckle = TileStudyNoise(u, v, 44, 37, 51);
                    float grains = TileStudyNoise(u, v, 116, 71, 13);
                    float nick = Mathf.Clamp01((grains - 0.67f) * 4.5f) *
                        Mathf.SmoothStep(0.18f, 1, Mathf.InverseLerp(0.88f, 0.995f, v));
                    float shade = Mathf.Clamp(0.30f + 0.40f * (cloudy - 0.5f) +
                        0.27f * (broad - 0.5f) + 0.10f * (speckle - 0.5f) +
                        0.055f * (grains - 0.5f) + nick * 0.12f, 0.12f, 0.52f);
                    int i = y * size + x;
                    albedo[i] = new Color(shade, shade * 0.99f, shade * 0.96f,
                        Mathf.Clamp01(0.49f + 0.34f * broad + 0.20f * nick - 0.12f * grains));
                    pits[i] = 0.13f * grains + 0.06f * broad;
                }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = pits[y * size + (x + size - 1) % size] - pits[y * size + (x + 1) % size];
                    float dy = pits[Mathf.Max(0, y - 1) * size + x] - pits[Mathf.Min(size - 1, y + 1) * size + x];
                    Vector3 n = new Vector3(dx, dy, 1).normalized;
                    normals[y * size + x] = new Color(0.5f + 0.5f * n.x, 0.5f + 0.5f * n.y, n.z, 1);
                }
            paint.SetPixels(albedo);
            relief.SetPixels(normals);
            paint.Apply(true, false);
            relief.Apply(true, false);
            Texture2D surface = StoreTexture(paint, "M35 study worn graphite paint");
            surface.wrapModeV = TextureWrapMode.Clamp;
            EditorUtility.SetDirty(surface);
            helmet.SetTexture("_BaseMap", surface);
            helmet.SetColor("_BaseColor", Color.white);
            helmet.SetFloat("_Metallic", 0.30f);
            helmet.SetFloat("_Smoothness", 0.77f);
            helmet.SetFloat("_SmoothnessTextureChannel", 1);
            helmet.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            helmet.SetTexture("_BumpMap", StoreTexture(relief, "M35 study paint pitting"));
            helmet.SetFloat("_BumpScale", 0.9f);
            helmet.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(helmet);
        }

        private static Material NraOfficerChestPatchMaterial()
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Texture2D emblem = RequiredStudyAlbedo("HelmetMark");
            var pixels = new Color[size * size];
            var navy = new Color(0.070f, 0.099f, 0.168f);
            var mutedGold = new Color(0.78f, 0.65f, 0.41f);
            var boundEdge = new Color(0.37f, 0.31f, 0.24f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size) - Vector2.one * 0.5f;
                    float edge = 2 * Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
                    Color color;
                    if (edge > 0.92f) color = boundEdge;
                    else if (edge > 0.74f) color = mutedGold;
                    else
                    {
                        Vector2 uv = p / 0.74f + Vector2.one * 0.5f;
                        Color sun = emblem.GetPixelBilinear(uv.x, uv.y);
                        color = Color.Lerp(navy, sun, sun.a);
                    }
                    color *= 0.91f + 0.09f * Mathf.Cos((x - y) * 2f);
                    color.a = 1;
                    pixels[y * size + x] = color;
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            Texture2D albedo = StoreTexture(texture, "Nra officer square chest insignia");
            albedo.wrapMode = TextureWrapMode.Clamp;
            EditorUtility.SetDirty(albedo);
            Material patch = Material("Nra officer woven chest insignia", Color.white, 0.22f);
            patch.SetTexture("_BaseMap", albedo);
            EditorUtility.SetDirty(patch);
            return patch;
        }

        private static Material NraSleevePatchMaterial(Texture2D cloth)
        {
            const int width = 128, height = 166;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
            var pixels = new Color[width * height];
            var navy = new Color(0.065f, 0.103f, 0.174f);
            var paleThread = new Color(0.78f, 0.77f, 0.69f);
            var binding = new Color(0.39f, 0.43f, 0.47f);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width, v = (y + 0.5f) / height;
                    Vector2 p = new Vector2(2 * u - 1, (2 * v - 1) * height / width);
                    Vector2 box = new Vector2(Mathf.Abs(p.x) - 0.82f, Mathf.Abs(p.y) - 1.10f);
                    float edge = Vector2.Max(box, Vector2.zero).magnitude +
                        Mathf.Min(Mathf.Max(box.x, box.y), 0) - 0.12f;
                    float stitch = box.x > box.y ? p.y : p.x;
                    float radius = p.magnitude;
                    float ray = 1 - Mathf.Abs(Mathf.DeltaAngle(0, Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg * 12)) / 180;
                    bool sun = radius < 0.29f || radius > 0.337f && radius < Mathf.Lerp(0.40f, 0.66f, ray);
                    Color color = navy;
                    if (edge > -0.13f && edge < -0.032f)
                        color = edge > -0.105f && Mathf.Repeat(stitch * 18f, 1) < 0.76f ? paleThread : binding;
                    else if (sun)
                        color = paleThread;
                    float grain = cloth.GetPixelBilinear(u * 3, v * 3).grayscale;
                    color *= Mathf.Lerp(0.70f, 1f, grain) * (0.90f + 0.10f * Mathf.Cos((x - y) * 1.8f));
                    color.a = edge <= 0 ? 1 : 0;
                    pixels[y * width + x] = color;
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            Texture2D albedo = StoreTexture(texture, "Nra embroidered sleeve patch");
            albedo.wrapMode = TextureWrapMode.Clamp;
            EditorUtility.SetDirty(albedo);
            Material patch = Material("Nra dark woven sleeve badge", Color.white, 0.20f);
            patch.SetTexture("_BaseMap", albedo);
            patch.SetFloat("_AlphaClip", 1);
            patch.SetFloat("_Cutoff", 0.5f);
            patch.EnableKeyword("_ALPHATEST_ON");
            patch.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(patch);
            return patch;
        }

        private static Texture2D BuildStudyLeatherSurface() =>
            BuildStudySurface("Uniform study leather wear", RequiredStudyAlbedo("OriginalLeatherGrain"), 0.23f, 43);

        private static void CoatStudyLeather(Material material, Material source, Texture2D albedo, Texture2D polish,
            float smoothness, float coat, float coatSmoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Complex Lit");
            if (shader == null) throw new InvalidOperationException("Missing URP Complex Lit for uniform leather.");
            material.shader = shader;
            ConfigureStudyLeather(material, source, albedo, 0.17f);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_ClearCoat", 1);
            material.SetTexture("_ClearCoatMap", polish);
            material.SetFloat("_ClearCoatMask", coat);
            material.SetFloat("_ClearCoatSmoothness", coatSmoothness);
            material.DisableKeyword("_CLEARCOAT");
            material.EnableKeyword("_CLEARCOATMAP");
            EditorUtility.SetDirty(material);
        }

        private static void ConfigureStudyLeather(Material material, Material source, Texture2D albedo, float grain)
        {
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
            material.SetFloat("_BumpScale", grain);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
        }

        private static Texture2D BuildStudyLeatherPolish()
        {
            const int size = 256;
            Texture2D grain = RequiredStudyAlbedo("OriginalLeatherGrain");
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float rub = TileStudyNoise(u, v, 4, 43, 17) * 0.75f + TileStudyNoise(u, v, 19, 62, 12) * 0.25f;
                    float pores = grain.GetPixelBilinear(u, v).grayscale;
                    pixels[y * size + x] = new Color(Mathf.Lerp(0.35f, 1, rub),
                        Mathf.Clamp01(0.77f + 0.24f * rub + 0.12f * (pores - 0.85f)), 0, 1);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return StoreTexture(texture, "Uniform study leather polish");
        }

        private static Texture2D RequiredStudyAlbedo(string name)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "/" + name + ".asset");
            if (texture == null || !texture.isReadable)
                throw new InvalidOperationException("Missing readable uniform albedo: " + name);
            return texture;
        }

        private static Texture2D BuildStudySurface(string name, Texture2D source, float variation, int seed)
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float mottling = (TileStudyNoise(u, v, 4, seed, 17) - 0.5f) * 1.65f +
                        (TileStudyNoise(u, v, 17, seed, 7) - 0.5f) * 0.85f;
                    float fleck = (TileStudyNoise(u, v, 93, seed, 65) - 0.5f) * 0.28f;
                    Color grain = source ? source.GetPixelBilinear(u, v) : new Color(0.90f, 0.90f, 0.90f);
                    Color color = grain * (1 + variation * (mottling + fleck));
                    color.a = 1;
                    pixels[y * size + x] = color;
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return StoreTexture(texture, name);
        }

        private static float TileStudyNoise(float u, float v, float scale, float seed, float offset)
        {
            float x = u * scale + seed, y = v * scale + offset;
            float xu = u * u * (3 - 2 * u), yv = v * v * (3 - 2 * v);
            return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(x, y), Mathf.PerlinNoise(x - scale, y), xu),
                Mathf.Lerp(Mathf.PerlinNoise(x, y - scale), Mathf.PerlinNoise(x - scale, y - scale), xu), yv);
        }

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

        private static void AddGarment(GameObject root, Transform[] bones, string name, Material material,
            Action<NraUniformMesh> build, bool officer = false, string assetName = null, bool infantryStudy = false)
        {
            var builder = new NraUniformMesh(root.transform, bones, officer, infantryStudy);
            build(builder);
            var part = new GameObject(name);
            part.transform.SetParent(root.transform, false);
            var renderer = part.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = Store(builder.Finish(assetName ?? name), assetName ?? name);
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
