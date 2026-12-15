using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt : MonoBehaviour
    {
        public static readonly Vector3 PrototypeRifleMuzzle = new Vector3(0, 0.025f, 0.78f);
        public static readonly Vector3 PrototypeRifleRearSight = new Vector3(0, 0.085f, 0.035f);
        public static readonly Vector3 PrototypeRifleFrontSight = new Vector3(0, 0.11f, 0.72f);
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly Dictionary<Material, float> tiles = new Dictionary<Material, float>();
        private readonly Dictionary<(Material, Material, bool, bool, Stance), ModelPart[]> bodyModels =
            new Dictionary<(Material, Material, bool, bool, Stance), ModelPart[]>();
        private ModelPart[] rifleModel;
        private readonly System.Random random = new System.Random(1937);
        private Material template;
        private Material brick;
        private Material plaster;
        private Material paving;
        private Material wood;
        private Material metal;
        private Material canvas;
        private Material glass;
        private Material black;
        private Material lamp;
        private Font signFont;
        private Material signMaterial;
        public Material Skin { get; private set; }
        public Material Equipment => black;
        public Material Timber => wood;
        private Mesh bagMesh;
        private Transform geometry;

        private enum Surface { Plaster, Wood, Metal, Canvas }
        private readonly struct ModelPart
        {
            public ModelPart(Mesh mesh, Material material) { Mesh = mesh; Material = material; }
            public Mesh Mesh { get; }
            public Material Material { get; }
        }

        public void Initialize()
        {
            template = Resources.Load<Material>("ShanheArtMaterial");
            if (template == null) throw new InvalidOperationException("Run Shanhe > Prepare prototype to create the art resources.");
            if (!template.IsKeywordEnabled("_NORMALMAP") || !template.IsKeywordEnabled("_METALLICSPECGLOSSMAP"))
                throw new InvalidOperationException("Art shader variants are not prepared. Run Shanhe > Prepare prototype.");
            brick = Photo("Brick", 1.5f);
            plaster = Textured("Aged concrete", Surface.Plaster, new Color(0.36f, 0.37f, 0.34f), 2);
            paving = Photo("Ground", 2);
            wood = Textured("Worn timber", Surface.Wood, new Color(0.34f, 0.25f, 0.14f), 1);
            metal = Textured("Oxidized steel", Surface.Metal, new Color(0.16f, 0.2f, 0.19f), 1);
            canvas = Textured("Sandbag burlap", Surface.Canvas, new Color(0.43f, 0.41f, 0.33f), 0.4f);
            glass = Solid("Old window glass", new Color(0.07f, 0.13f, 0.15f), 0, 0.92f);
            black = Solid("Dark iron", new Color(0.045f, 0.055f, 0.052f), 0.7f, 0.4f);
            lamp = Solid("Warm lamp", new Color(0.8f, 0.51f, 0.21f), 0, 0.3f);
            lamp.SetColor("_EmissionColor", new Color(1, 0.54f, 0.2f) * 2.8f);
            Skin = Solid("Placeholder skin", new Color(0.52f, 0.36f, 0.25f), 0, 0.2f);
            bagMesh = MakeBag();
        }

        public Material Uniform(string materialName, Color tint)
        {
            var material = new Material(canvas) { name = materialName };
            material.SetColor("_BaseColor", tint);
            owned.Add(material);
            tiles.Add(material, 0.4f);
            return material;
        }

        internal void ShadeFirstPersonHands(Animator arms)
        {
            var skin = Array.Find(arms.GetComponentsInChildren<SkinnedMeshRenderer>(),
                part => part.enabled && part.name == "Articulated hands");
            Shader shader = Resources.Load<Shader>("FirstPersonHandSkin");
            if (skin == null || skin.sharedMaterial == null || shader == null)
                throw new InvalidOperationException("The viewmodel requires its hand skin and close-up shader.");
            Material original = skin.sharedMaterial;
            var material = new Material(shader) { name = "First-person hand skin" };
            material.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
            material.SetTexture("_BumpMap", original.GetTexture("_BumpMap"));
            material.SetColor("_BaseColor", original.GetColor("_BaseColor"));
            skin.sharedMaterial = material;
            owned.Add(material);
        }

        internal void FitFirstPersonSleeves(Animator arms)
        {
            foreach (SkinnedMeshRenderer sleeve in arms.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!sleeve.enabled || (sleeve.name != "Tunic and long sleeves" &&
                    sleeve.name != "Tunic placket and cuffs")) continue;
                Mesh source = sleeve.sharedMesh;
                Transform[] bones = sleeve.bones;
                Matrix4x4[] bindPoses = source.bindposes;
                Vector3 Joint(HumanBodyBones joint)
                {
                    int index = Array.IndexOf(bones, arms.GetBoneTransform(joint));
                    if (index < 0) throw new InvalidOperationException("The viewmodel sleeves are missing " + joint);
                    return bindPoses[index].inverse.MultiplyPoint3x4(Vector3.zero);
                }

                Vector3 leftElbow = Joint(HumanBodyBones.LeftLowerArm), rightElbow = Joint(HumanBodyBones.RightLowerArm);
                Vector3 leftAxis = Joint(HumanBodyBones.LeftHand) - leftElbow;
                Vector3 rightAxis = Joint(HumanBodyBones.RightHand) - rightElbow;
                Vector3[] vertices = source.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 vertex = vertices[i];
                    float leftT = Vector3.Dot(vertex - leftElbow, leftAxis) / leftAxis.sqrMagnitude;
                    float rightT = Vector3.Dot(vertex - rightElbow, rightAxis) / rightAxis.sqrMagnitude;
                    bool left = (vertex - leftElbow - leftAxis * Mathf.Clamp01(leftT)).sqrMagnitude <
                        (vertex - rightElbow - rightAxis * Mathf.Clamp01(rightT)).sqrMagnitude;
                    float t = left ? leftT : rightT;
                    Vector3 radial = vertex - (left ? leftElbow + leftAxis * t : rightElbow + rightAxis * t);
                    float fullness = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.15f, 0.65f, t)) *
                        (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.82f, 1, t)));
                    vertices[i] += radial * (0.23f * fullness);
                }
                Mesh mesh = Instantiate(source);
                mesh.vertices = vertices;
                mesh.RecalculateBounds();
                sleeve.sharedMesh = mesh;
                owned.Add(mesh);
            }
        }

        public Transform CreateBody(Transform parent, Material uniform, Material dark, bool relaxedArms = false,
            bool foldedLegs = false, Stance stance = Stance.Standing)
        {
            Transform previous = geometry;
            geometry = new GameObject("Segmented placeholder uniform").transform;
            geometry.SetParent(parent, false);
            if (bodyModels.TryGetValue((uniform, dark, relaxedArms, foldedLegs, stance), out ModelPart[] cached))
            {
                RestoreModel(geometry, cached);
                Transform instance = geometry;
                geometry = previous;
                return instance;
            }
            Vector3 pelvis = stance == Stance.Crouching ? new Vector3(0, 0.46f, -0.12f) :
                stance == Stance.Prone ? new Vector3(0, 0.24f, -0.55f) : Vector3.up * 0.87f;
            Quaternion torso = Quaternion.Euler(stance == Stance.Crouching ? 20 :
                stance == Stance.Prone ? 75 : 0, 0, 0);
            Vector3 TorsoPoint(Vector3 point) => pelvis + torso * (point - Vector3.up * 0.87f);
            Transform tunic = Sphere("Tunic", TorsoPoint(new Vector3(0, 1.17f, 0)),
                new Vector3(0.47f, 0.64f, 0.3f), uniform);
            tunic.localRotation = torso;
            Cube("Belt", TorsoPoint(new Vector3(0, 0.9f, 0)),
                new Vector3(0.42f, 0.06f, 0.29f), dark, rotation: torso);
            Cube("Field pack", TorsoPoint(new Vector3(0, 1.22f, -0.2f)),
                new Vector3(0.29f, 0.37f, 0.16f), uniform, rotation: torso);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 hip = new Vector3(side * 0.12f, 0.87f, 0);
                Vector3 knee = new Vector3(side * 0.13f, 0.51f, 0);
                Vector3 ankle = new Vector3(side * 0.14f, 0.16f, 0.02f);
                Quaternion thighRotation = foldedLegs ? Quaternion.Euler(-50, 0, 0) : Quaternion.identity;
                Quaternion calfRotation = foldedLegs ? Quaternion.Euler(-140, 0, 0) : Quaternion.identity;
                Vector3 posedKnee = foldedLegs ? hip + thighRotation * (knee - hip) : knee;
                Vector3 posedAnkle = foldedLegs ? posedKnee + calfRotation * (ankle - knee) : ankle;
                Vector3 posedHip = hip;
                if (stance == Stance.Crouching)
                {
                    posedHip = pelvis + Vector3.right * hip.x;
                    posedKnee = BendJoint(posedHip, ankle, Vector3.Distance(hip, knee),
                        Vector3.Distance(knee, ankle), Vector3.forward);
                }
                else if (stance == Stance.Prone)
                {
                    posedHip = pelvis + Vector3.right * hip.x;
                    calfRotation = Quaternion.Euler(90, 0, 0);
                    posedKnee = posedHip + calfRotation * (knee - hip);
                    posedAnkle = posedKnee + calfRotation * (ankle - knee);
                }
                Limb(posedHip, posedKnee, 0.09f, uniform);
                Limb(posedKnee, posedAnkle, 0.075f, uniform);
                Vector3 bootPosition = foldedLegs || stance == Stance.Prone ?
                    posedAnkle + calfRotation * new Vector3(0, -0.065f, 0.05f) :
                    new Vector3(side * 0.14f, 0.095f, 0.07f);
                Cube("Boot", bootPosition,
                    new Vector3(0.17f, 0.19f, 0.3f), dark, rotation: calfRotation);
                Vector3 shoulder = new Vector3(side * 0.25f, 1.4f, 0);
                Vector3 elbow = relaxedArms ? new Vector3(side * 0.27f, 1.05f, 0) :
                    new Vector3(side * 0.29f, 1.13f, 0.1f);
                Vector3 hand = relaxedArms ? new Vector3(side * 0.26f, 0.83f, 0.04f) :
                    new Vector3(side == 1 ? 0.25f : 0.21f, 1.21f, side == 1 ? 0.16f : 0.53f);
                if (stance != Stance.Standing)
                {
                    float upperArm = Vector3.Distance(shoulder, elbow);
                    float forearm = Vector3.Distance(elbow, hand);
                    shoulder = TorsoPoint(shoulder);
                    hand.y -= stance == Stance.Crouching ? 0.42f : 0.805f;
                    elbow = BendJoint(shoulder, hand, upperArm, forearm, new Vector3(side * 0.3f, -1, -0.2f));
                }
                Limb(shoulder, elbow, 0.075f, uniform);
                Limb(elbow, hand, 0.065f, uniform);
                Sphere("Hand", hand, new Vector3(0.08f, 0.1f, 0.12f), Skin);
                for (int pouch = 0; pouch < 2; pouch++)
                    Cube("Ammunition pouch", TorsoPoint(new Vector3(side * (0.08f + pouch * 0.1f), 0.92f, 0.17f)),
                        new Vector3(0.085f, 0.13f, 0.07f), uniform, rotation: torso);
            }
            Combine(geometry);
            foreach (Renderer renderer in geometry.GetComponentsInChildren<Renderer>()) renderer.gameObject.layer = 8;
            bodyModels.Add((uniform, dark, relaxedArms, foldedLegs, stance), CaptureModel(geometry));
            Transform result = geometry;
            geometry = previous;
            return result;
        }

        private static Vector3 BendJoint(Vector3 start, Vector3 end, float upper, float lower, Vector3 bend)
        {
            Vector3 offset = end - start;
            float distance = offset.magnitude;
            Vector3 direction = offset / distance;
            float along = (upper * upper - lower * lower + distance * distance) / (2 * distance);
            float height = Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            return start + direction * along + Vector3.ProjectOnPlane(bend, direction).normalized * height;
        }

        private void Limb(Vector3 a, Vector3 b, float radius, Material material)
        {
            Transform limb = Sphere("Uniform sleeve / trouser", (a + b) * 0.5f,
                new Vector3(radius * 2, Vector3.Distance(a, b) + radius * 2, radius * 2), material);
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
        }

        public void DressWorld(Transform navigationGeometry)
        {
            geometry = navigationGeometry;
            foreach (MeshRenderer renderer in geometry.GetComponentsInChildren<MeshRenderer>())
            {
                string part = renderer.name;
                if (part == "North boundary") { renderer.enabled = false; continue; }
                bool cover = part.StartsWith("Low cover", StringComparison.Ordinal) || part == "Enemy cover";
                if (cover)
                {
                    renderer.enabled = false;
                    Sandbags(renderer.transform.position, renderer.transform.localScale);
                    continue;
                }
                Material material = part == "Ground" ? paving :
                    part.Contains("Wall") || part.Contains("boundary") ? brick : plaster;
                renderer.sharedMaterial = material;
                PhysicalUvs(renderer.GetComponent<MeshFilter>(), renderer.transform.localScale, tiles[material]);
            }
            WarehouseFacade();
            Cube("West damp foundation", new Vector3(-15.74f, 0.28f, 4), new Vector3(0.12f, 0.56f, 48), plaster);
            Cube("East damp foundation", new Vector3(15.74f, 0.28f, 4), new Vector3(0.12f, 0.56f, 48), plaster);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    float z = -13 + i * 14;
                    Crate(new Vector3(side * 13.8f, 0.58f, z), new Vector3(1.25f, 1.16f, 1.2f), true);
                    if (i != 1) Crate(new Vector3(side * 13.8f, 1.72f, z), new Vector3(1.15f, 1.08f, 1.1f), true);
                    Barrel(new Vector3(side * 12.4f, 0, z - 1.3f));
                    StreetLamp(new Vector3(side * 14.8f, 0, z + 4));
                }
                for (int i = 0; i < 36; i++)
                {
                    Vector3 position = new Vector3(side * Range(11.9f, 15), Range(0.025f, 0.07f), Range(-17, 26));
                    Cube("Loose masonry", position, new Vector3(Range(0.12f, 0.3f), 0.08f, Range(0.08f, 0.18f)),
                        brick, false, Quaternion.Euler(Range(-12, 12), Range(0, 180), Range(-8, 8)));
                }
            }
            Tarp(new Vector3(-13.8f, 2.3f, -13), new Vector3(1.4f, 0.7f, 1.4f));
            for (int i = 0; i < 7; i++)
            {
                float x = Range(-10, 10);
                float z = Range(-17, 24);
                Puddle(new Vector3(x, 0.025f, z), Range(0.5f, 1.5f), Range(0.3f, 0.7f));
            }
            Wire(new Vector3(-15, 7.3f, -5), new Vector3(15, 8.4f, 0), 1.2f);
            Wire(new Vector3(-15, 9.5f, 24), new Vector3(15, 9, 20), 0.8f);
            Combine(geometry);
        }

        public void LightWorld(Camera camera, Light sun, bool winterSky = false)
        {
            sun.transform.rotation = Quaternion.Euler(21, -38, 0);
            sun.color = new Color(1, 0.85f, 0.68f);
            sun.intensity = 1.15f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.56f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.35f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.14f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.43f, 0.48f, 0.52f);
            RenderSettings.fogDensity = 0.009f;
            Material skyTemplate = Resources.Load<Material>("ShanheSky");
            if (skyTemplate != null)
            {
                var sky = new Material(skyTemplate);
                sky.SetTexture("_Tex", MakeSky(winterSky));
                RenderSettings.skybox = sky;
                owned.Add(sky);
            }
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Resources.Load<VolumeProfile>("ShanheLook");
            if (volume.sharedProfile == null || skyTemplate == null)
                throw new InvalidOperationException("Shanhe lighting resources are missing. Run Prepare prototype.");
            if (Application.isBatchMode || winterSky) return;
            var probeObject = new GameObject("Courtyard reflection probe");
            probeObject.transform.SetParent(transform);
            probeObject.transform.position = new Vector3(0, 2, 4);
            var probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.size = new Vector3(40, 18, 60);
            probe.boxProjection = true;
            probe.cullingMask = ~(1 << 8);
            probe.RenderProbe();
        }

        public Transform CreateRifle(Transform parent, bool firstPerson)
        {
            Transform previous = geometry;
            geometry = new GameObject("Detailed prototype rifle").transform;
            geometry.SetParent(parent, false);
            if (!firstPerson && rifleModel != null)
            {
                RestoreModel(geometry, rifleModel);
                Transform instance = geometry;
                geometry = previous;
                return instance;
            }
            Cube("Wood stock", new Vector3(0, -0.035f, -0.09f), new Vector3(0.075f, 0.095f, 0.63f), wood);
            Cube("Butt", new Vector3(0, -0.065f, -0.43f), new Vector3(0.09f, 0.18f, 0.17f), wood,
                false, Quaternion.Euler(-8, 0, 0));
            Cube("Butt plate", new Vector3(0, -0.065f, -0.522f), new Vector3(0.094f, 0.18f, 0.014f), black);
            Cube("Receiver", new Vector3(0, 0.025f, -0.05f), new Vector3(0.055f, 0.055f, 0.3f), black);
            Pipe(new Vector3(0, 0.025f, 0.02f), PrototypeRifleMuzzle, 0.014f, black);
            Cube("Upper handguard", new Vector3(0, 0.035f, 0.23f), new Vector3(0.068f, 0.062f, 0.3f), wood);
            for (int i = 0; i < 2; i++)
                Cube("Barrel band", new Vector3(0, 0, 0.17f + i * 0.23f), new Vector3(0.078f, 0.105f, 0.018f), black);
            Cube("Front sight", PrototypeRifleFrontSight - Vector3.up * 0.035f, new Vector3(0.012f, 0.07f, 0.027f), black);
            for (int side = -1; side <= 1; side += 2)
                Cube("Rear sight", PrototypeRifleRearSight + new Vector3(side * 0.016f, -0.02f, 0), new Vector3(0.012f, 0.04f, 0.025f), black);
            Pipe(new Vector3(0.03f, 0.045f, -0.09f), new Vector3(0.085f, -0.005f, -0.09f), 0.012f, black);
            Sphere("Bolt handle", new Vector3(0.088f, -0.005f, -0.09f), Vector3.one * 0.034f, black);
            Cube("Trigger guard", new Vector3(0, -0.105f, -0.12f), new Vector3(0.028f, 0.018f, 0.13f), black);
            for (int i = 0; i < 2; i++)
                Cube("Guard support", new Vector3(0, -0.075f, -0.17f + i * 0.1f), new Vector3(0.028f, 0.07f, 0.014f), black);
            if (firstPerson)
            {
                Material sleeve = Uniform("First-person olive sleeves", new Color(0.56f, 0.72f, 0.56f));
                Pipe(new Vector3(0.16f, -0.3f, -0.56f), new Vector3(0.075f, -0.09f, -0.23f), 0.061f, sleeve);
                Pipe(new Vector3(-0.36f, -0.3f, -0.42f), new Vector3(-0.07f, -0.08f, 0.27f), 0.059f, sleeve);
                Sphere("Right hand", new Vector3(0.04f, -0.075f, -0.2f), new Vector3(0.085f, 0.11f, 0.12f), Skin);
                Sphere("Left palm", new Vector3(-0.025f, -0.07f, 0.27f), new Vector3(0.1f, 0.055f, 0.13f), Skin);
                for (int finger = 0; finger < 4; finger++)
                {
                    float z = 0.22f + finger * 0.033f;
                    Pipe(new Vector3(-0.055f, -0.06f, z), new Vector3(0.035f, -0.052f, z), 0.009f, Skin);
                    Pipe(new Vector3(0.035f, -0.052f, z), new Vector3(0.037f, -0.015f, z), 0.009f, Skin);
                }
            }
            Combine(geometry);
            geometry.gameObject.layer = 8;
            foreach (Renderer renderer in geometry.GetComponentsInChildren<Renderer>())
            {
                renderer.gameObject.layer = 8;
                if (firstPerson)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }
            if (!firstPerson) rifleModel = CaptureModel(geometry);
            Transform result = geometry;
            geometry = previous;
            return result;
        }

        private void WarehouseFacade()
        {
            Cube("Facade apron", new Vector3(0, -0.26f, 30), new Vector3(32, 0.5f, 8), paving);
            Cube("Warehouse roof", new Vector3(0, 9.9f, 31.7f), new Vector3(32, 0.2f, 6), plaster);
            for (int side = -1; side <= 1; side += 2)
                Cube("Warehouse side return", new Vector3(side * 16, 5.5f, 31),
                    new Vector3(0.4f, 11, 6.8f), brick);
            for (int floor = 0; floor < 3; floor++)
            {
                float y = floor * 3.3f;
                Cube("Facade sill band", new Vector3(0, y + 0.45f, 29), new Vector3(32, 0.9f, 0.8f), brick);
                Cube("Facade lintel band", new Vector3(0, y + 3.08f, 29), new Vector3(32, 0.44f, 0.8f), brick);
                Cube("Stone string course", new Vector3(0, y + 0.93f, 28.5f), new Vector3(32.3f, 0.12f, 0.25f), plaster);
                for (int bay = 0; bay < 8; bay++)
                {
                    float x = -14 + bay * 4;
                    Cube("Brick pier", new Vector3(x - 1.6f, y + 1.9f, 29), new Vector3(0.8f, 2, 0.8f), brick);
                    Cube("Brick pier", new Vector3(x + 1.6f, y + 1.9f, 29), new Vector3(0.8f, 2, 0.8f), brick);
                    Window(new Vector3(x, y + 1.9f, 28.5f), bay, floor);
                }
            }
            Cube("Concrete cornice", new Vector3(0, 9.94f, 28.9f), new Vector3(33, 0.2f, 1.1f), plaster);
            Cube("Parapet", new Vector3(0, 10.55f, 29), new Vector3(32, 1.05f, 0.8f), brick);
            Cube("Parapet cap", new Vector3(0, 11.1f, 29), new Vector3(32.4f, 0.16f, 1), plaster);
            Cube("Sign timber", new Vector3(0, 10.5f, 28.49f), new Vector3(9, 0.88f, 0.15f), wood);
            var sign = new GameObject("Warehouse sign");
            sign.transform.SetParent(geometry, false);
            sign.transform.localPosition = new Vector3(0, 10.5f, 28.39f);
            var text = sign.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Material textTemplate = Resources.Load<Material>("ShanheWorldText");
            if (textTemplate == null) throw new InvalidOperationException("The world text material is missing. Run Prepare prototype.");
            signFont = text.font;
            signMaterial = new Material(textTemplate);
            owned.Add(signMaterial);
            text.GetComponent<Renderer>().sharedMaterial = signMaterial;
            text.fontSize = 64;
            text.characterSize = 0.22f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.text = "SHANHE  /  1937";
            text.color = new Color(0.72f, 0.68f, 0.51f);
            Font.textureRebuilt += RefreshSignAtlas;
            signFont.RequestCharactersInTexture(text.text, text.fontSize, FontStyle.Normal);
            RefreshSignAtlas(signFont);
            for (int i = 0; i < 3; i++)
            {
                float x = -11.8f + i * 11.8f;
                Pipe(new Vector3(x, 0.1f, 28.42f), new Vector3(x, 10.5f, 28.42f), 0.065f, metal);
                for (int band = 0; band < 5; band++)
                    Pipe(new Vector3(x, band * 2.1f + 0.2f, 28.42f),
                        new Vector3(x, band * 2.1f + 0.27f, 28.42f), 0.085f, black);
            }
            Cube("Warehouse foundation", new Vector3(0, 0.26f, 28.5f), new Vector3(32, 0.52f, 0.2f), plaster);
            for (int side = -1; side <= 1; side += 2)
            {
                Cube("Roof chimney", new Vector3(side * 11, 11.6f, 29.4f), new Vector3(0.85f, 1.2f, 0.85f), brick);
                Cube("Chimney cap", new Vector3(side * 11, 12.22f, 29.4f), new Vector3(1, 0.12f, 1), plaster);
            }
            Cube("Distant factory stack", new Vector3(-21, 8, 41), new Vector3(1.7f, 16, 1.7f), brick);
            Cube("Factory stack rim", new Vector3(-21, 16, 41), new Vector3(1.95f, 0.35f, 1.95f), plaster);
        }

        private void Window(Vector3 center, int bay, int floor)
        {
            Cube("Window recess", center + Vector3.forward * 0.75f, new Vector3(2.4f, 1.96f, 0.1f), black);
            for (int side = -1; side <= 1; side += 2)
            {
                Cube("Window reveal", center + new Vector3(side * 1.22f, 0, 0.18f), new Vector3(0.11f, 2.08f, 0.55f), plaster);
                Cube("Window frame", center + new Vector3(side * 1.15f, 0, 0.05f), new Vector3(0.075f, 1.96f, 0.1f), metal);
                Cube("Window rail", center + new Vector3(0, side * 0.96f, 0.05f), new Vector3(2.4f, 0.075f, 0.1f), metal);
            }
            for (int column = 1; column < 4; column++)
                Cube("Window mullion", center + new Vector3(-1.15f + column * 0.575f, 0, 0.05f),
                    new Vector3(0.045f, 1.9f, 0.085f), metal);
            for (int row = 0; row < 4; row++)
            {
                if (row < 3) Cube("Window crossbar", center + new Vector3(0, -0.48f + row * 0.48f, 0.05f),
                    new Vector3(2.3f, 0.04f, 0.085f), metal);
                for (int column = 0; column < 4; column++)
                {
                    Vector3 paneCenter = center + new Vector3(-0.8625f + column * 0.575f, (row - 1.5f) * 0.48f, 0.15f);
                    if ((bay * 7 + floor * 3 + row + column) % 7 == 0)
                    {
                        MeshObject("Broken glass corner", new[] {
                            paneCenter + new Vector3(-0.255f, -0.205f, 0),
                            paneCenter + new Vector3(-0.255f, 0.17f, 0),
                            paneCenter + new Vector3(0.12f, -0.205f, 0) },
                            new[] { Vector2.zero, Vector2.up, Vector2.right }, new[] { 0, 1, 2 }, glass);
                        continue;
                    }
                    Material pane = (bay + floor * 3) % 9 == 2 ? lamp : glass;
                    Cube("Window pane", paneCenter, new Vector3(0.515f, 0.415f, 0.025f), pane);
                }
            }
            Cube("Window sill", center + new Vector3(0, -1.03f, -0.04f), new Vector3(2.65f, 0.13f, 0.55f), plaster);
        }

        private void Sandbags(Vector3 center, Vector3 size)
        {
            int rows = Mathf.Max(1, Mathf.RoundToInt(size.y / 0.28f));
            int count = Mathf.CeilToInt(size.x / 0.85f);
            float width = size.x / count;
            for (int row = 0; row < rows; row++)
            {
                float start = -size.x * 0.5f - (row % 2 == 0 ? 0 : width * 0.5f);
                for (float left = start; left < size.x * 0.5f - 0.01f; left += width)
                {
                    float a = Mathf.Max(left, -size.x * 0.5f);
                    float b = Mathf.Min(left + width, size.x * 0.5f);
                    var bag = new GameObject("Seamed burlap sandbag");
                    bag.transform.SetParent(geometry, false);
                    bag.transform.localPosition = center + new Vector3((a + b) * 0.5f,
                        -size.y * 0.5f + (row + 0.5f) * size.y / rows, Range(-0.025f, 0.025f));
                    bag.transform.localScale = new Vector3((b - a) * 1.03f, size.y / rows * 1.06f, size.z * 1.02f);
                    bag.transform.localRotation = Quaternion.Euler(0, Range(-3, 3), 0);
                    bag.AddComponent<MeshFilter>().sharedMesh = bagMesh;
                    bag.AddComponent<MeshRenderer>().sharedMaterial = canvas;
                }
            }
        }

        private void Crate(Vector3 center, Vector3 size, bool collider)
        {
            Cube("Timber shipping crate", center, size, wood, collider);
            for (int side = -1; side <= 1; side += 2)
            {
                Cube("Crate edge", center + new Vector3(side * size.x * 0.43f, 0, -size.z * 0.52f),
                    new Vector3(0.1f, size.y, 0.08f), wood);
                Cube("Crate strap", center + new Vector3(0, side * size.y * 0.41f, -size.z * 0.52f),
                    new Vector3(size.x, 0.1f, 0.08f), wood);
                Cube("Iron crate band", center + new Vector3(side * size.x * 0.32f, size.y * 0.505f, 0),
                    new Vector3(0.04f, 0.012f, size.z), metal);
            }
            Cube("Diagonal crate brace", center + new Vector3(0, 0, -size.z * 0.57f),
                new Vector3(0.095f, size.y * 1.24f, 0.065f), wood, false, Quaternion.Euler(0, 0, -38));
        }

        private void Barrel(Vector3 foot)
        {
            Cylinder("Steel drum", foot + Vector3.up * 0.47f, 0.34f, 0.94f, metal, true);
            for (int i = 0; i < 3; i++)
                Cylinder("Drum hoop", foot + Vector3.up * (0.09f + i * 0.39f), 0.351f, 0.035f, black);
            Cylinder("Drum lid", foot + Vector3.up * 0.95f, 0.32f, 0.015f, black);
            Cylinder("Bung", foot + new Vector3(0.17f, 0.965f, 0), 0.035f, 0.017f, metal);
        }

        private void StreetLamp(Vector3 foot)
        {
            Cylinder("Lamp post", foot + Vector3.up * 2, 0.06f, 4, black, true);
            Vector3 bulb = foot + new Vector3(foot.x > 0 ? -0.55f : 0.55f, 3.8f, 0);
            Pipe(foot + Vector3.up * 4, bulb + Vector3.up * 0.15f, 0.04f, black);
            Cylinder("Lamp shade", bulb + Vector3.up * 0.1f, 0.24f, 0.08f, metal);
            Sphere("Lamp bulb", bulb, new Vector3(0.16f, 0.18f, 0.16f), lamp);
            var source = new GameObject("Warm courtyard light");
            source.transform.SetParent(geometry, false);
            source.transform.localPosition = bulb;
            var light = source.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 7;
            light.intensity = 2.6f;
            light.color = new Color(1, 0.64f, 0.32f);
        }

        private void Wire(Vector3 a, Vector3 b, float sag)
        {
            Vector3 previous = a;
            for (int i = 1; i <= 20; i++)
            {
                float t = i / 20f;
                Vector3 next = Vector3.Lerp(a, b, t) - Vector3.up * (4 * sag * t * (1 - t));
                Pipe(previous, next, 0.014f, black);
                previous = next;
            }
        }

        private void Tarp(Vector3 center, Vector3 size)
        {
            const int count = 12;
            var vertices = new Vector3[(count + 1) * (count + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[count * count * 6];
            for (int z = 0; z <= count; z++)
                for (int x = 0; x <= count; x++)
                {
                    float u = (float)x / count;
                    float v = (float)z / count;
                    int index = z * (count + 1) + x;
                    float drape = Mathf.Pow(Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2, 5);
                    vertices[index] = center + new Vector3((u - 0.5f) * size.x,
                        -drape * size.y + Mathf.Sin(u * 35 + v * 8) * 0.025f, (v - 0.5f) * size.z);
                    uv[index] = new Vector2(u * 4, v * 4);
                    if (x == count || z == count) continue;
                    int t = (z * count + x) * 6;
                    triangles[t] = index; triangles[t + 1] = index + count + 1; triangles[t + 2] = index + 1;
                    triangles[t + 3] = index + 1; triangles[t + 4] = index + count + 1; triangles[t + 5] = index + count + 2;
                }
            MeshObject("Draped canvas", vertices, uv, triangles, canvas);
        }

        private void Puddle(Vector3 center, float radius, float stretch)
        {
            const int sides = 28;
            var vertices = new Vector3[sides + 1];
            var uv = new Vector2[sides + 1];
            var triangles = new int[sides * 3];
            vertices[0] = center;
            uv[0] = Vector2.one * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                float r = radius * Range(0.85f, 1.1f);
                vertices[i + 1] = center + new Vector3(Mathf.Cos(angle) * r, 0, Mathf.Sin(angle) * r * stretch);
                uv[i + 1] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.5f + Vector2.one * 0.5f;
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            MeshObject("Rainwater puddle", vertices, uv, triangles, glass);
        }

        private void Cube(string partName, Vector3 center, Vector3 size, Material material,
            bool collider = false, Quaternion? rotation = null)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.transform.SetParent(geometry, false);
            part.transform.localPosition = center;
            part.transform.localScale = size;
            part.transform.localRotation = rotation ?? Quaternion.identity;
            part.GetComponent<Collider>().enabled = collider;
            part.GetComponent<Renderer>().sharedMaterial = material;
            PhysicalUvs(part.GetComponent<MeshFilter>(), size, tiles[material]);
        }

        private Transform Cylinder(string partName, Vector3 center, float radius, float height, Material material, bool collider = false)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = partName;
            part.transform.SetParent(geometry, false);
            part.transform.localPosition = center;
            part.transform.localScale = new Vector3(radius * 2, height * 0.5f, radius * 2);
            part.GetComponent<Collider>().enabled = collider;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        private void Pipe(Vector3 a, Vector3 b, float radius, Material material)
        {
            Transform pipe = Cylinder("Ironwork", (a + b) * 0.5f, radius, Vector3.Distance(a, b), material);
            pipe.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
        }

        private Transform Sphere(string partName, Vector3 position, Vector3 size, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            part.name = partName;
            part.transform.SetParent(geometry, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        private void PhysicalUvs(MeshFilter filter, Vector3 size, float tile)
        {
            Mesh mesh = Instantiate(filter.sharedMesh);
            owned.Add(mesh);
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = Vector3.Scale(vertices[i] + Vector3.one * 0.5f, size);
                Vector3 n = normals[i];
                uv[i] = Mathf.Abs(n.y) > 0.5f ? new Vector2(p.x, p.z) :
                    Mathf.Abs(n.x) > 0.5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                uv[i] /= tile;
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
            filter.sharedMesh = mesh;
        }

        private void MeshObject(string partName, Vector3[] vertices, Vector2[] uv, int[] triangles, Material material)
        {
            var mesh = new Mesh { name = partName, vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            owned.Add(mesh);
            var part = new GameObject(partName);
            part.transform.SetParent(geometry, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private Mesh MakeBag()
        {
            const int longitude = 16;
            const int latitude = 10;
            var vertices = new Vector3[(longitude + 1) * (latitude + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[longitude * latitude * 6];
            for (int y = 0; y <= latitude; y++)
                for (int x = 0; x <= longitude; x++)
                {
                    float a = y * Mathf.PI / latitude;
                    float b = x * Mathf.PI * 2 / longitude;
                    Vector3 sphere = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    int index = y * (longitude + 1) + x;
                    for (int axis = 0; axis < 3; axis++)
                        sphere[axis] = Mathf.Sign(sphere[axis]) * Mathf.Pow(Mathf.Abs(sphere[axis]), 0.65f) * 0.5f;
                    sphere.z += Mathf.Sin(b * 8) * Mathf.Sin(a * 5) * 0.008f;
                    vertices[index] = sphere;
                    uv[index] = new Vector2((float)x / longitude * 3, (float)y / latitude * 2);
                    if (x == longitude || y == latitude) continue;
                    int t = (y * longitude + x) * 6;
                    triangles[t] = index; triangles[t + 1] = index + 1; triangles[t + 2] = index + longitude + 1;
                    triangles[t + 3] = index + 1; triangles[t + 4] = index + longitude + 2; triangles[t + 5] = index + longitude + 1;
                }
            var mesh = new Mesh { name = "Rounded cloth bag", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            owned.Add(mesh);
            return mesh;
        }

        private void Combine(Transform root)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled || filter.sharedMesh == null) continue;
                // GPU-only imported meshes must keep their renderers instead of entering CPU batching.
                if (!filter.sharedMesh.isReadable) continue;
                Material[] materials = renderer.sharedMaterials;
                for (int submesh = 0; submesh < filter.sharedMesh.subMeshCount; submesh++)
                {
                    Material material = materials[Mathf.Min(submesh, materials.Length - 1)];
                    if (!groups.TryGetValue(material, out List<CombineInstance> group))
                    {
                        group = new List<CombineInstance>();
                        groups.Add(material, group);
                    }
                    group.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = submesh,
                        transform = root.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                }
                renderer.enabled = false;
            }
            foreach (KeyValuePair<Material, List<CombineInstance>> group in groups)
            {
                var mesh = new Mesh { name = "Batched " + group.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(group.Value.ToArray(), true, true);
                owned.Add(mesh);
                var combined = new GameObject(mesh.name);
                combined.transform.SetParent(root, false);
                combined.AddComponent<MeshFilter>().sharedMesh = mesh;
                combined.AddComponent<MeshRenderer>().sharedMaterial = group.Key;
            }
        }

        private static ModelPart[] CaptureModel(Transform root)
        {
            var parts = new List<ModelPart>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer != null && renderer.enabled)
                    parts.Add(new ModelPart(filter.sharedMesh, renderer.sharedMaterial));
            }
            return parts.ToArray();
        }

        private static void RestoreModel(Transform parent, ModelPart[] parts)
        {
            parent.gameObject.layer = 8;
            foreach (ModelPart part in parts)
            {
                var instance = new GameObject(part.Mesh.name);
                instance.layer = 8;
                instance.transform.SetParent(parent, false);
                instance.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                instance.AddComponent<MeshRenderer>().sharedMaterial = part.Material;
            }
        }

        private Material Solid(string materialName, Color color, float metallic, float smoothness)
        {
            var material = new Material(template) { name = materialName };
            ConfigureSurface(material);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_MetallicGlossMap", Texture(materialName + " packed", new[] { new Color(metallic, 0, 0, smoothness) }, 1, true));
            owned.Add(material);
            tiles.Add(material, 1);
            return material;
        }

        private Material Photo(string materialName, float tile)
        {
            Material source = Resources.Load<Material>("Photoscans/" + materialName);
            if (source == null) throw new InvalidOperationException("CC0 material is missing: " + materialName + ". Run Prepare prototype.");
            var material = new Material(source);
            owned.Add(material);
            tiles.Add(material, tile);
            return material;
        }

        private Material Textured(string materialName, Surface surface, Color baseColor, float tile)
        {
            int resolution = Application.isBatchMode ? 64 : 512;
            var colors = new Color[resolution * resolution];
            var packed = new Color[colors.Length];
            var normals = new Color[colors.Length];
            var heights = new float[colors.Length];
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    float u = (x + 0.5f) / resolution;
                    float v = (y + 0.5f) / resolution;
                    float fine = Noise(u, v, 96);
                    float coarse = Noise(u, v, 7);
                    int index = y * resolution + x;
                    Color color = baseColor * (0.72f + fine * 0.38f + coarse * 0.25f);
                    float height = fine * 0.002f;
                    float smoothness = 0.065f;
                    float metallic = 0;
                    if (surface == Surface.Wood)
                    {
                        float grain = Mathf.Sin(u * 350 + coarse * 18) * 0.5f + 0.5f;
                        float seam = Mathf.Min(Mathf.Repeat(u * 4, 1), 1 - Mathf.Repeat(u * 4, 1));
                        color *= seam < 0.025f ? 0.3f : 0.7f + grain * 0.4f;
                        height += grain * 0.001f - (seam < 0.025f ? 0.004f : 0);
                    }
                    else if (surface == Surface.Metal)
                    {
                        float rust = Mathf.SmoothStep(0.42f, 0.67f, coarse + (fine - 0.5f) * 0.3f);
                        color = Color.Lerp(color, new Color(0.32f, 0.16f, 0.075f) * (0.7f + fine * 0.4f), rust);
                        metallic = 0.75f * (1 - rust);
                        smoothness = 0.4f * (1 - rust) + 0.09f;
                    }
                    else if (surface == Surface.Canvas)
                    {
                        float weave = Mathf.Sin(u * Mathf.PI * 128) * Mathf.Sin(v * Mathf.PI * 128);
                        color *= 0.9f + weave * 0.08f;
                        height += weave * 0.0007f;
                        smoothness = 0.025f;
                    }
                    else
                    {
                        float stain = Mathf.SmoothStep(0.3f, 0.7f, coarse);
                        color *= 0.72f + stain * 0.4f;
                    }
                    color.a = 1;
                    colors[index] = color;
                    heights[index] = height;
                    packed[index] = new Color(metallic, 0, 0, smoothness);
                }
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    float dx = heights[y * resolution + (x + 1) % resolution] -
                        heights[y * resolution + (x + resolution - 1) % resolution];
                    float dy = heights[((y + 1) % resolution) * resolution + x] -
                        heights[((y + resolution - 1) % resolution) * resolution + x];
                    Vector3 n = new Vector3(-dx * resolution / tile * 0.5f, -dy * resolution / tile * 0.5f, 1).normalized;
                    normals[y * resolution + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1);
                }
            var material = new Material(template) { name = materialName };
            ConfigureSurface(material);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", Texture(materialName + " albedo", colors, resolution, false));
            material.SetTexture("_BumpMap", Texture(materialName + " normal", normals, resolution, true));
            material.SetTexture("_MetallicGlossMap", Texture(materialName + " packed", packed, resolution, true));
            owned.Add(material);
            tiles.Add(material, tile);
            return material;
        }

        private static void ConfigureSurface(Material material)
        {
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.black);
        }

        private Texture2D Texture(string textureName, Color[] colors, int size, bool linear)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, size > 1, linear)
                { name = textureName, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            texture.SetPixels(colors);
            texture.Apply(size > 1, true);
            owned.Add(texture);
            return texture;
        }

        private static float Noise(float u, float v, float scale) =>
            Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(u * scale, v * scale), Mathf.PerlinNoise((u - 1) * scale, v * scale), u),
                Mathf.Lerp(Mathf.PerlinNoise(u * scale, (v - 1) * scale), Mathf.PerlinNoise((u - 1) * scale, (v - 1) * scale), u), v);

        private Cubemap MakeSky(bool winterSky)
        {
            int size = Application.isBatchMode && !winterSky ? 16 : 128;
            var sky = new Cubemap(size, TextureFormat.RGBA32, true) { name = "Original overcast sky" };
            for (int face = 0; face < 6; face++)
            {
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2 - 1;
                        float v = (y + 0.5f) / size * 2 - 1;
                        Vector3 d = face == 0 ? new Vector3(1, -v, -u) :
                            face == 1 ? new Vector3(-1, -v, u) :
                            face == 2 ? new Vector3(u, 1, v) :
                            face == 3 ? new Vector3(u, -1, -v) :
                            face == 4 ? new Vector3(u, -v, 1) : new Vector3(-u, -v, -1);
                        d.Normalize();
                        Color color = Color.Lerp(new Color(0.56f, 0.56f, 0.53f),
                            new Color(0.28f, 0.34f, 0.39f), Mathf.Pow(Mathf.Max(0, d.y), 0.55f));
                        float projection = 1 / (Mathf.Max(0, d.y) + 0.35f);
                        float cloud = Mathf.PerlinNoise(d.x * projection * 2.5f + 17, d.z * projection * 2.5f + 31) * 0.65f +
                            Mathf.PerlinNoise(d.x * projection * 7 + 4, d.z * projection * 7 + 23) * 0.35f;
                        float cloudMask = Mathf.SmoothStep(0.32f, 0.7f, cloud) * Mathf.Clamp01(d.y * 5 + 0.2f);
                        color = Color.Lerp(color, new Color(0.63f, 0.62f, 0.58f), cloudMask * 0.7f);
                        if (winterSky)
                        {
                            float skyHeight = Mathf.Clamp01(d.y * 1.65f);
                            Color clear = Color.Lerp(new Color(0.63f, 0.61f, 0.57f), new Color(0.31f, 0.40f, 0.47f), skyHeight);
                            float uCloud = d.x * projection * 3.2f;
                            float vCloud = d.z * projection * 1.9f;
                            float belt = Mathf.PerlinNoise(uCloud + 55.2f, vCloud + 13.8f) * 0.65f +
                                Mathf.PerlinNoise(uCloud * 2.45f + 32, vCloud * 3.4f + 4.7f) * 0.24f +
                                Mathf.PerlinNoise(uCloud * 8.3f + 3.7f, vCloud * 7.8f + 50.2f) * 0.11f;
                            color = Color.Lerp(clear, new Color(0.73f, 0.71f, 0.65f),
                                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.33f, 0.69f, belt)) * Mathf.Clamp01(d.y * 4f));
                        }
                        float glow = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, new Vector3(-0.65f, 0.25f, -0.72f).normalized)), 24);
                        color = Color.Lerp(color, new Color(0.85f, 0.71f, 0.5f), glow * 0.45f);
                        pixels[y * size + x] = color;
                    }
                sky.SetPixels(pixels, (CubemapFace)face);
            }
            sky.Apply(true, true);
            owned.Add(sky);
            return sky;
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        private void RefreshSignAtlas(Font font)
        {
            if (font == signFont) signMaterial.mainTexture = font.material.mainTexture;
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= RefreshSignAtlas;
            foreach (UnityEngine.Object asset in owned) if (asset != null) Destroy(asset);
        }
    }
}
