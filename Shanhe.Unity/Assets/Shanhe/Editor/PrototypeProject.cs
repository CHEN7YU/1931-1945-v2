using System;
using System.IO;
using Shanhe.Prototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Shanhe.Editor
{
    public static class PrototypeProject
    {
        public const string ScenePath = "Assets/Scenes/" + ReviewLauncher.SquadScene + ".unity";
        public const string StreetScenePath = "Assets/Scenes/" + ReviewLauncher.StreetScene + ".unity";
        public const string SoldierScenePath = "Assets/Scenes/" + ReviewLauncher.RiflemanScene + ".unity";
        public const string ReviewScenePath = "Assets/Scenes/" + ReviewLauncher.MenuScene + ".unity";
        public const string NanjingScenePath = "Assets/Scenes/" + ReviewLauncher.NanjingScene + ".unity";
        private const string PipelinePath = "Assets/Settings/ShanheURP.asset";
        private const string RendererPath = "Assets/Settings/ShanheRenderer.asset";

        [InitializeOnLoadMethod]
        private static void ScheduleFirstSetup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode ||
                    (File.Exists(ScenePath) && File.Exists(ReviewScenePath) && File.Exists(NanjingScenePath) &&
                     File.Exists("Assets/Resources/ShanheLook.asset"))) return;
                if (SceneManager.GetActiveScene().isDirty)
                {
                    Debug.LogWarning("Save your current scene, then select Shanhe > Prepare prototype.");
                    return;
                }
                Prepare();
            };
        }

        [MenuItem("Shanhe/Prepare prototype")]
        public static void Prepare()
        {
            if (!Application.isBatchMode && (!File.Exists(ScenePath) || !File.Exists(StreetScenePath) ||
                !File.Exists(SoldierScenePath) || !File.Exists(ReviewScenePath) || !File.Exists(NanjingScenePath)) &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Settings");
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.name = "Shanhe URP";
                pipeline.msaaSampleCount = 2;
                pipeline.shadowDistance = 45;
                pipeline.renderScale = 1;
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            PrepareAppearance(pipeline);
            PlayerSettings.companyName = "Shanhe";
            PlayerSettings.productName = "Shanhe Squad Prototype";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.runInBackground = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            EditorSettings.serializationMode = SerializationMode.ForceText;
            var playerSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty inputHandler = playerSettings.FindProperty("activeInputHandler");
            if (inputHandler == null) throw new InvalidOperationException("Cannot configure Input System in this editor.");
            if (inputHandler.intValue != 1)
            {
                inputHandler.intValue = 1;
                playerSettings.ApplyModifiedPropertiesWithoutUndo();
                Debug.LogWarning("Input System enabled. Restart the editor if Unity asks.");
            }

            if (!File.Exists(ScenePath))
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject("Shanhe Prototype");
                var bootstrap = root.AddComponent<PrototypeBootstrap>();
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit == null) throw new InvalidOperationException("URP Lit shader was not imported.");
                bootstrap.ConfigureShader(lit);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("Could not save the prototype scene.");
            }
            if (!File.Exists(StreetScenePath))
            {
                Scene street = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Warehouse street study").AddComponent<WarehouseStreetStudy>();
                if (!EditorSceneManager.SaveScene(street, StreetScenePath))
                    throw new IOException("Could not save the street study scene.");
            }
            if (!File.Exists(SoldierScenePath))
            {
                Scene soldier = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject("1937 warehouse rifleman study");
                root.AddComponent<WarehouseStreetStudy>();
                root.AddComponent<NraSoldierStudy>();
                if (!EditorSceneManager.SaveScene(soldier, SoldierScenePath))
                    throw new IOException("Could not save the rifleman study scene.");
            }
            if (!File.Exists(ReviewScenePath))
            {
                Scene review = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Shanhe offline review").AddComponent<ReviewLauncher>();
                if (!EditorSceneManager.SaveScene(review, ReviewScenePath))
                    throw new IOException("Could not save the offline review scene.");
            }
            if (!File.Exists(NanjingScenePath))
            {
                Scene nanjing = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Nanjing route graybox").AddComponent<NanjingRouteStudy>();
                if (!EditorSceneManager.SaveScene(nanjing, NanjingScenePath))
                    throw new IOException("Could not save the Nanjing route scene.");
            }
            EditorBuildSettings.scenes = new[] {
                new EditorBuildSettingsScene(ReviewScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(StreetScenePath, true),
                new EditorBuildSettingsScene(SoldierScenePath, true),
                new EditorBuildSettingsScene(NanjingScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Shanhe prototype prepared. Open Assets/Scenes/SquadPrototype.unity and press Play.");
        }

        private static void PrepareAppearance(UniversalRenderPipelineAsset pipeline)
        {
            const string textMaterialPath = "Assets/Resources/ShanheWorldText.mat";
            if (!File.Exists(textMaterialPath))
            {
                Shader textShader = Shader.Find("Shanhe/WorldText");
                if (textShader == null) throw new InvalidOperationException("The world text shader was not imported.");
                AssetDatabase.CreateAsset(new Material(textShader), textMaterialPath);
            }
            pipeline.msaaSampleCount = 4;
            pipeline.supportsHDR = true;
            pipeline.shadowDistance = 48;
            pipeline.shadowCascadeCount = 2;
            pipeline.mainLightShadowmapResolution = 2048;
            EditorUtility.SetDirty(pipeline);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            ScreenSpaceAmbientOcclusion occlusion = null;
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
                if (feature is ScreenSpaceAmbientOcclusion existing) { occlusion = existing; break; }
            if (occlusion == null)
            {
                occlusion = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                occlusion.name = "Courtyard ambient occlusion";
                var serialized = new SerializedObject(occlusion);
                SerializedProperty settings = serialized.FindProperty("m_Settings");
                if (settings == null) throw new InvalidOperationException("The installed URP SSAO settings are unavailable.");
                settings.FindPropertyRelative("Intensity").floatValue = 1.15f;
                settings.FindPropertyRelative("Radius").floatValue = 0.22f;
                settings.FindPropertyRelative("Downsample").boolValue = true;
                settings.FindPropertyRelative("Falloff").floatValue = 45;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.AddObjectToAsset(occlusion, renderer);
                renderer.rendererFeatures.Add(occlusion);
                EditorUtility.SetDirty(renderer);
            }
            // Adreno D3D11 corrupts opaque depth with the SSAO normal prepass; reconstruct normals from depth.
            var occlusionSettings = new SerializedObject(occlusion);
            SerializedProperty source = occlusionSettings.FindProperty("m_Settings.Source");
            if (source == null) throw new InvalidOperationException("The installed URP SSAO depth source is unavailable.");
            source.intValue = 0;
            occlusionSettings.ApplyModifiedPropertiesWithoutUndo();
            if (!File.Exists("Assets/Resources/ShanheLook.asset"))
            {
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, "Assets/Resources/ShanheLook.asset");
                profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
                ColorAdjustments color = profile.Add<ColorAdjustments>(true);
                color.postExposure.value = 0.35f;
                color.contrast.value = 9;
                color.saturation.value = -12;
                Bloom bloom = profile.Add<Bloom>(true);
                bloom.threshold.value = 1.1f;
                bloom.intensity.value = 0.16f;
                Vignette vignette = profile.Add<Vignette>(true);
                vignette.intensity.value = 0.16f;
                vignette.smoothness.value = 0.55f;
                foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ShanheArtMaterial.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, "Assets/Resources/ShanheArtMaterial.mat");
            }
            // Real texture references keep Unity's material validation and build stripping consistent with runtime maps.
            material.SetTexture("_BumpMap", SupportTexture("ShanheFlatNormal", new Color(0.5f, 0.5f, 1, 1)));
            material.SetTexture("_MetallicGlossMap", SupportTexture("ShanhePackedSurface", new Color(0, 0, 0, 0.25f)));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_EMISSION");
            material.SetFloat("_Smoothness", 1);
            material.SetColor("_EmissionColor", Color.white);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(material);
            PreparePhotographicMaterial("brick_wall_001", "Brick");
            PreparePhotographicMaterial("cobblestone_floor_001", "Ground");
            PreparePhotographicMaterial("brown_mud_03", "StreetMud");
            PreparePhotographicMaterial("damaged_plaster", "StreetPlaster");
            PreparePhotographicMaterial("weathered_brown_planks", "StreetTimber");
            PreparePhotographicMaterial("grey_roof_tiles", "StreetRoof");
            PreparePhotographicMaterial("concrete_floor_02", "StreetConcrete");
            PreparePhotographicMaterial("wooden_crate_01", "StreetCrate");
            PreparePhotographicMaterial("barrel_03", "StreetBarrel");
            PreparePhotographicMaterial("fine_grained_wood", "RifleStock");
            PrepareStreetProp("wooden_crate_01", "Crate", "StreetCrate", 0.350f);
            PrepareStreetProp("barrel_03", "Barrel", "StreetBarrel", 0.930f);
            const string masonryPath = "Assets/Resources/ShanheStreetMasonry.mat";
            if (!File.Exists(masonryPath))
            {
                Shader masonryShader = Shader.Find("Shanhe/StreetMasonry");
                if (masonryShader == null) throw new InvalidOperationException("The street masonry shader was not imported.");
                var masonry = new Material(masonryShader);
                masonry.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Photoscans/Brick.mat"));
                AssetDatabase.CreateAsset(masonry, masonryPath);
            }
            const string waterPath = "Assets/Resources/ShanheStreetWater.mat";
            var streetWater = AssetDatabase.LoadAssetAtPath<Material>(waterPath);
            if (streetWater == null)
            {
                streetWater = new Material(material);
                AssetDatabase.CreateAsset(streetWater, waterPath);
            }
            streetWater.SetColor("_BaseColor", Color.white);
            streetWater.SetColor("_EmissionColor", Color.black);
            streetWater.SetTexture("_MetallicGlossMap", SupportTexture("ShanheRainwaterSurface", new Color(0, 0, 0, 0.86f)));
            streetWater.SetFloat("_Surface", 1);
            streetWater.SetFloat("_Blend", 0);
            streetWater.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            streetWater.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            streetWater.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            streetWater.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            streetWater.SetFloat("_ZWrite", 0);
            streetWater.SetOverrideTag("RenderType", "Transparent");
            streetWater.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            streetWater.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(streetWater);
            const string groundPath = "Assets/Resources/ShanheStreetGround.mat";
            if (!File.Exists(groundPath))
            {
                Shader groundShader = Shader.Find("Shanhe/StreetGround");
                if (groundShader == null) throw new InvalidOperationException("The street ground shader was not imported.");
                var ground = new Material(groundShader);
                Material stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Photoscans/Ground.mat");
                Material mud = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Photoscans/StreetMud.mat");
                ground.SetTexture("_StoneColor", stone.GetTexture("_BaseMap"));
                ground.SetTexture("_StoneNormal", stone.GetTexture("_BumpMap"));
                ground.SetTexture("_StoneSurface", stone.GetTexture("_MetallicGlossMap"));
                ground.SetTexture("_MudColor", mud.GetTexture("_BaseMap"));
                ground.SetTexture("_MudNormal", mud.GetTexture("_BumpMap"));
                ground.SetTexture("_MudSurface", mud.GetTexture("_MetallicGlossMap"));
                AssetDatabase.CreateAsset(ground, groundPath);
            }
            Texture2D streetSkyTexture = ImportPhoto("Assets/Art/PolyHaven/overcast_soil_puresky/Sky.hdr", false, true, false);
            const string streetSkyPath = "Assets/Resources/ShanheStreetSky.mat";
            var streetSky = AssetDatabase.LoadAssetAtPath<Material>(streetSkyPath);
            if (streetSky == null)
            {
                Shader streetSkyShader = Shader.Find("Skybox/Panoramic");
                if (streetSkyShader == null) throw new InvalidOperationException("Unity's panoramic sky shader is missing.");
                streetSky = new Material(streetSkyShader);
                AssetDatabase.CreateAsset(streetSky, streetSkyPath);
            }
            streetSky.SetTexture("_MainTex", streetSkyTexture);
            streetSky.SetFloat("_Exposure", 0.9f);
            streetSky.SetColor("_Tint", Color.gray);
            EditorUtility.SetDirty(streetSky);
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ShanheSky.mat");
            if (sky == null || sky.shader.name != "Skybox/Cubemap")
            {
                Shader skyShader = Shader.Find("Skybox/Cubemap");
                if (skyShader == null) throw new InvalidOperationException("Unity's cubemap sky shader is missing.");
                if (sky == null)
                {
                    sky = new Material(skyShader);
                    AssetDatabase.CreateAsset(sky, "Assets/Resources/ShanheSky.mat");
                }
                else sky.shader = skyShader;
                sky.SetFloat("_Exposure", 1);
                sky.SetColor("_Tint", Color.gray);
                EditorUtility.SetDirty(sky);
            }
        }

        private static Texture2D SupportTexture(string textureName, Color value)
        {
            string path = "Assets/Resources/" + textureName + ".asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null) return texture;
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { name = textureName };
            texture.SetPixels(new[] { value, value, value, value });
            texture.Apply(false, true);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        public static void PrepareRifleSurface()
        {
            PreparePhotographicMaterial("fine_grained_wood", "RifleStock");
            AssetDatabase.SaveAssets();
        }

        private static void PreparePhotographicMaterial(string assetId, string materialName)
        {
            string source = "Assets/Art/PolyHaven/" + assetId + "/";
            Directory.CreateDirectory("Assets/Resources/Photoscans");
            string packedPath = "Assets/Resources/Photoscans/" + materialName + "Packed.png";
            bool repack = !File.Exists(packedPath) ||
                File.GetLastWriteTimeUtc(source + "arm.png") > File.GetLastWriteTimeUtc(packedPath);
            Texture2D albedo = ImportPhoto(source + "Diffuse.png", false, false, false);
            Texture2D normal = ImportPhoto(source + "nor_gl.png", true, true, false);
            Texture2D arm = ImportPhoto(source + "arm.png", false, true, repack);
            if (repack)
            {
                Color32[] pixels = arm.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 p = pixels[i];
                    pixels[i] = new Color32(p.b, p.r, 0, (byte)(255 - p.g));
                }
                var packed = new Texture2D(arm.width, arm.height, TextureFormat.RGBA32, false, true);
                packed.SetPixels32(pixels);
                packed.Apply(false);
                File.WriteAllBytes(packedPath, packed.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(packed);
                AssetDatabase.ImportAsset(packedPath, ImportAssetOptions.ForceSynchronousImport);
                ImportPhoto(source + "arm.png", false, true, false);
            }
            Texture2D surface = ImportPhoto(packedPath, false, true, false);
            string materialPath = "Assets/Resources/Photoscans/" + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_BumpMap", normal);
            material.SetTexture("_MetallicGlossMap", surface);
            material.SetTexture("_OcclusionMap", surface);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 1);
            material.SetFloat("_BumpScale", 0.8f);
            material.SetFloat("_OcclusionStrength", 0.65f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
        }

        private static Texture2D ImportPhoto(string path, bool normal, bool linear, bool readable)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("Required CC0 art texture is missing.", path);
            TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            TextureImporterCompression compression = readable ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            if (importer.textureType != type || importer.sRGBTexture != !linear || importer.isReadable != readable ||
                importer.textureCompression != compression || importer.maxTextureSize != 2048 || importer.anisoLevel != 8)
            {
                importer.textureType = type;
                importer.sRGBTexture = !linear;
                importer.isReadable = readable;
                importer.textureCompression = compression;
                importer.maxTextureSize = 2048;
                importer.anisoLevel = 8;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void PrepareStreetProp(string assetId, string prefabName, string materialName, float height)
        {
            string source = "Assets/Art/PolyHaven/" + assetId + "/Model.fbx";
            string path = "Assets/Resources/StreetProps/" + prefabName + ".prefab";
            Directory.CreateDirectory("Assets/Resources/StreetProps");
            var importer = AssetImporter.GetAtPath(source) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Required CC0 scanned prop is missing.", source);
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.importAnimation ||
                importer.importCameras || importer.importLights)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.SaveAndReimport();
            }
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(prefabName);
                SceneManager.MoveGameObjectToScene(root, preview);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(source), preview);
                model.transform.SetParent(root.transform, false);
                Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) throw new InvalidOperationException("Scanned prop has no renderers: " + assetId);
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer item in renderers) bounds.Encapsulate(item.bounds);
                if (bounds.size.y < 0.0001f) throw new InvalidOperationException("Scanned prop has invalid bounds: " + assetId);
                float scale = height / bounds.size.y;
                model.transform.localScale *= scale;
                model.transform.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
                Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Photoscans/" + materialName + ".mat");
                foreach (Renderer item in renderers)
                {
                    Material[] slots = item.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = material;
                    item.sharedMaterials = slots;
                }
                var collider = root.AddComponent<BoxCollider>();
                collider.center = Vector3.up * (height * 0.5f);
                collider.size = bounds.size * scale;
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new IOException("Could not save scanned prop: " + path);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        [MenuItem("Shanhe/Build Windows prototype")]
        public static void BuildWindows() => BuildWindowsScene(ScenePath, "Builds/Warehouse/Shanhe.exe");

        [MenuItem("Shanhe/Build warehouse street study")]
        public static void BuildStreetWindows() => BuildWindowsScene(StreetScenePath, "Builds/StreetDetail/Shanhe.exe");

        [MenuItem("Shanhe/Build 1937 rifleman study")]
        public static void BuildSoldierWindows()
        {
            NraSoldierAssets.Prepare();
            BuildWindowsScene(SoldierScenePath, "Builds/SoldierReview/Shanhe.exe", BuildOptions.None);
        }

        [MenuItem("Shanhe/Build offline review")]
        public static void BuildReviewWindows()
        {
            NraSoldierAssets.Prepare();
            Prepare();
            KevinSkirmishAssets.Prepare();
            BuildWindowsScenes(new[] { ReviewScenePath, ScenePath, SoldierScenePath, StreetScenePath, NanjingScenePath },
                "Builds/Review/Shanhe.exe", BuildOptions.None);
        }

        public static void BuildPreparedReviewWindows()
        {
            string path = GetArgument("-shanheBuildPath");
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("A new absolute -shanheBuildPath ending in .exe is required.");
            string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (Directory.Exists(outputDirectory) || File.Exists(outputDirectory))
                throw new BuildFailedException("The prepared review requires a new output directory: " + outputDirectory);
            foreach (string scene in new[] { ReviewScenePath, ScenePath, SoldierScenePath, StreetScenePath, NanjingScenePath })
                if (!File.Exists(scene)) throw new BuildFailedException("The prepared scene is missing: " + scene);
            foreach (string prefab in new[] { "NraRifleman", "NraRifleman AOAI projection", "OpposingRifleman", "NraFirstPersonArms" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/" + prefab + ".prefab");
                if (asset == null)
                    throw new BuildFailedException("The prepared character prefab is missing: " + prefab);
                var animator = asset.GetComponent<Animator>();
                var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
                if (animator == null || animator.avatar == null || !animator.avatar.isValid || controller == null ||
                    !Array.Exists(controller.parameters, p => p.name == NraRifleman.LocomotionPhaseParameter &&
                        p.type == AnimatorControllerParameterType.Float))
                    throw new BuildFailedException("The prepared character rig or locomotion phase is missing: " + prefab);
            }
            KevinSkirmishAssets.ValidatePrepared();
            BuildWindowsScenes(new[] { ReviewScenePath, ScenePath, SoldierScenePath, StreetScenePath, NanjingScenePath },
                path, BuildOptions.None);
        }

        private static void BuildWindowsScene(string scene, string defaultPath, BuildOptions options = BuildOptions.None)
        {
            Prepare();
            BuildWindowsScenes(new[] { scene }, defaultPath, options);
        }

        private static void BuildWindowsScenes(string[] scenes, string defaultPath, BuildOptions options)
        {
            string path = GetArgument("-shanheBuildPath") ?? defaultPath;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = options
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Windows build failed: {report.summary.result} ({report.summary.totalErrors} errors).");
            string notices = Path.GetFullPath("ThirdPartyNotices.txt");
            string outputNotices = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path), "ThirdPartyNotices.txt"));
            if (!string.Equals(notices, outputNotices, StringComparison.OrdinalIgnoreCase))
                File.Copy(notices, outputNotices, true);
            File.Copy("Assets/Art/Fonts/ZCOOLXiaoWei-OFL.txt",
                Path.Combine(Path.GetDirectoryName(path), "ZCOOLXiaoWei-OFL.txt"), true);
            File.Copy("Assets/Art/Fonts/NotoSerifCJKtc-OFL.txt",
                Path.Combine(Path.GetDirectoryName(path), "NotoSerifCJKtc-OFL.txt"), true);
            File.Copy("Assets/Art/Characters/Rocketbox/Rocketbox-MIT.txt",
                Path.Combine(Path.GetDirectoryName(path), "Rocketbox-MIT.txt"), true);
            File.Copy("Assets/Art/Animations/KayKit/KayKit-CC0.txt",
                Path.Combine(Path.GetDirectoryName(path), "KayKit-CC0.txt"), true);
            Debug.Log($"Windows build succeeded: {Path.GetFullPath(path)}");
        }

        private static string GetArgument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == key) return args[i + 1];
            return null;
        }
    }
}
