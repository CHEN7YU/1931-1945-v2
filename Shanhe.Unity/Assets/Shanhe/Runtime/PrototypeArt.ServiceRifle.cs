using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        public static readonly Vector3 ServiceRifleMuzzle = new Vector3(0, 0.01f, 0.69f);
        public const float WorldServiceRifleScale = 1.1f;
        private ModelPart[] serviceRifleModel;
        private ModelPart[] serviceBoltModel;
        private ModelPart[] serviceClipModel, serviceCartridgeModel;
        private Material serviceFlashMaterial, serviceViewFlashMaterial;
        private Material serviceSmokeMaterial;

        public Transform CreateServiceRifle(Transform parent, bool fullerViewmodel = false)
        {
            Transform previous = geometry;
            geometry = new GameObject("Zhongzheng-style service rifle").transform;
            geometry.SetParent(parent, false);
            if (!fullerViewmodel && serviceRifleModel != null) RestoreModel(geometry, serviceRifleModel);
            else
            {
                float stockWidth = 1.2f;
                float foreEndWidth = stockWidth * (fullerViewmodel ? 1.24f : 1f);
                Material walnut = Photo("RifleStock", 1);
                walnut.name = "Scanned worn rifle stock";
                walnut.SetTextureScale("_BaseMap", new Vector2(0.25f, 1.5f));
                walnut.SetFloat("_BumpScale", fullerViewmodel ? 0.17f : 0.22f);
                walnut.SetFloat("_Smoothness", fullerViewmodel ? 0.72f : 0.65f);
                RifleProfile("Shaped walnut stock", walnut, new[]
                {
                    (-0.42f, -0.055f, 0.018f * stockWidth, 0.057f), (-0.395f, -0.055f, 0.019f * stockWidth, 0.059f),
                    (-0.30f, -0.045f, 0.019f * stockWidth, 0.050f), (-0.245f, -0.031f, 0.016f * stockWidth, 0.028f),
                    (-0.19f, -0.025f, 0.0175f * stockWidth, 0.021f), (-0.12f, -0.016f, 0.02f * stockWidth, 0.024f),
                    (-0.035f, -0.011f, 0.023f * stockWidth, 0.026f), (0.08f, -0.01f, 0.022f * foreEndWidth, 0.020f),
                    (0.32f, -0.01f, 0.0205f * foreEndWidth, 0.018f), (0.50f, -0.007f, 0.017f * foreEndWidth, 0.016f)
                }, seamUnderneath: fullerViewmodel);
                RifleProfile("Rounded upper handguard", walnut, new[]
                {
                    (0.04f, 0.01f, 0.018f * foreEndWidth, 0.012f), (0.075f, 0.01f, 0.019f * foreEndWidth, 0.013f),
                    (0.34f, 0.01f, 0.018f * foreEndWidth, 0.012f), (0.40f, 0.01f, 0.016f * foreEndWidth, 0.011f)
                }, seamUnderneath: fullerViewmodel);
                Material blued = Solid("Worn blued rifle steel", new Color(0.055f, 0.063f, 0.067f), 0.78f, 0.34f);
                Material receiver = fullerViewmodel
                    ? Solid("Satin first-person receiver steel", new Color(0.30f, 0.289f, 0.266f), 0.40f, 0.69f)
                    : blued;
                Pipe(new Vector3(0, 0.01f, -0.02f), new Vector3(0, 0.01f, 0.685f), 0.009f, blued);
                RifleBand("Receiver front ring", 0.01f, 0.011f, 0.017f, 0.015f, 0.048f, 0.003f, receiver, 1);
                RifleBand("Receiver rear bridge", -0.112f, 0.011f, 0.017f, 0.015f, 0.022f, 0.003f, receiver, 1);
                if (fullerViewmodel)
                {
                    RifleProfile("Tapered receiver tang", receiver, new[]
                    {
                        (-0.210f, -0.010f, 0.001f, 0.001f), (-0.207f, -0.008f, 0.0045f, 0.003f),
                        (-0.201f, -0.005f, 0.007f, 0.005f), (-0.188f, -0.003f, 0.0085f, 0.0065f),
                        (-0.165f, 0.000f, 0.010f, 0.008f), (-0.150f, 0.003f, 0.012f, 0.008f),
                        (-0.136f, 0.004f, 0.0145f, 0.0075f), (-0.125f, 0.004f, 0.0155f, 0.0065f)
                    }, seamUnderneath: true);
                    var railProfile = new[]
                    {
                        (-0.109f, 0.007f, 0.002f, 0.004f), (-0.100f, 0.0085f, 0.005f, 0.007f),
                        (-0.086f, 0.0085f, 0.006f, 0.008f), (-0.029f, 0.0085f, 0.006f, 0.008f),
                        (-0.017f, 0.010f, 0.005f, 0.006f), (-0.010f, 0.010f, 0.0025f, 0.004f)
                    };
                    foreach (int side in new[] { -1, 1 })
                        RifleProfile("Radiused receiver rail", receiver, railProfile, rows: 32, sides: 16,
                            seamUnderneath: true).localPosition = Vector3.right * (side * 0.0155f);
                }
                else
                    foreach (int side in new[] { -1, 1 })
                        StreetBlock("Machined receiver rail", new Vector3(side * 0.013f, 0.004f, -0.058f),
                            new Vector3(0.005f, 0.008f, 0.095f), receiver, false, bevel: 0.001f);
                foreach (float z in new[] { 0.32f, 0.48f })
                    RifleBand("Formed barrel band", z, -0.0025f, (z < 0.4f ? 0.023f : 0.0205f) * foreEndWidth,
                        z < 0.4f ? 0.027f : 0.023f, 0.011f, 0.002f, blued);
                StreetBlock("Rear sight ramp", new Vector3(0, 0.025f, 0.095f), new Vector3(0.019f, 0.012f, 0.07f),
                    receiver, false, bevel: 0.002f);
                StreetBlock("Rear sight leaf", new Vector3(0, 0.033f, 0.095f), new Vector3(0.014f, 0.003f, 0.052f),
                    blued, false, bevel: 0.0006f);
                StreetBlock("Rear sight elevation slide", new Vector3(0, fullerViewmodel ? 0.033f : 0.036f, 0.091f),
                    new Vector3(0.019f, 0.006f, 0.009f), receiver, false, bevel: 0.001f);
                foreach (int side in new[] { -1, 1 })
                    StreetBlock("Rear sight notch shoulder", new Vector3(side * (fullerViewmodel ? 0.0058f : 0.0045f), 0.037f, 0.069f),
                        new Vector3(0.005f, 0.006f, 0.003f), blued, false, bevel: 0.0005f);
                StreetBlock("Front sight base", new Vector3(0, 0.022f, 0.64f), new Vector3(0.018f, 0.012f, 0.025f),
                    blued, false, bevel: 0.002f);
                Material blade = fullerViewmodel
                    ? Solid("First-person sight blade", new Color(0.19f, 0.2f, 0.19f), 0.24f, 0.42f)
                    : blued;
                StreetBlock("Front sight blade", new Vector3(0, 0.033f, 0.64f), new Vector3(0.003f, 0.014f, 0.01f),
                    blade, false, bevel: 0.0005f);
                RifleBand("Muzzle crown", 0.6875f, 0.01f, 0.008f, 0.008f, 0.005f, 0.004f, blued, 1);
                Pipe(new Vector3(0, 0.01f, 0.678f), new Vector3(0, 0.01f, 0.680f), 0.0038f, black);
                var guard = new List<Vector3>();
                for (int i = 0; i <= 16; i++)
                {
                    float angle = i * Mathf.PI / 16;
                    guard.Add(new Vector3(0, -0.035f - Mathf.Sin(angle) * 0.028f, -0.10f + Mathf.Cos(angle) * 0.038f));
                }
                for (int i = 1; i < guard.Count; i++) Pipe(guard[i - 1], guard[i], 0.003f, black);
                Pipe(new Vector3(0, -0.034f, -0.095f), new Vector3(0, -0.05f, -0.105f), 0.0025f, black);
                RifleProfile("Fitted steel butt plate", blued, new[]
                {
                    (-0.424f, -0.055f, 0.0222f, 0.0575f),
                    (-0.423f, -0.055f, 0.0234f, 0.0585f),
                    (-0.4195f, -0.055f, 0.0228f, 0.058f)
                });
                Combine(geometry);
                foreach (Renderer renderer in geometry.GetComponentsInChildren<Renderer>()) renderer.gameObject.layer = 8;
                geometry.gameObject.layer = 8;
                if (!fullerViewmodel) serviceRifleModel = CaptureModel(geometry);
            }
            Transform movingBolt = CreateServiceBolt(geometry, fullerViewmodel, out Vector3 knobCenter);
            Transform loadingClip = CreateServiceLoadingClip(geometry, fullerViewmodel, out Transform[] cartridges);
            if (serviceFlashMaterial == null)
            {
                serviceFlashMaterial = Solid("Rifle muzzle flash", new Color(1, 0.34f, 0.06f), 0, 0.2f);
                serviceFlashMaterial.EnableKeyword("_EMISSION");
                serviceFlashMaterial.SetColor("_EmissionColor", new Color(1, 0.28f, 0.035f) * 4);
            }
            if (fullerViewmodel && serviceViewFlashMaterial == null)
            {
                serviceViewFlashMaterial = Solid("First-person muzzle flash", new Color(1, 0.56f, 0.15f), 0, 0.2f);
                serviceViewFlashMaterial.EnableKeyword("_EMISSION");
                serviceViewFlashMaterial.SetColor("_EmissionColor", new Color(1, 0.56f, 0.14f) * 4);
            }
            Transform flash = Sphere("Rifle muzzle flash",
                ServiceRifleMuzzle + new Vector3(0, fullerViewmodel ? 0.012f : 0, 0.055f),
                fullerViewmodel ? new Vector3(0.066f, 0.078f, 0.135f) : new Vector3(0.035f, 0.035f, 0.12f),
                fullerViewmodel ? serviceViewFlashMaterial : serviceFlashMaterial);
            flash.GetComponent<Renderer>().enabled = false;
            flash.gameObject.layer = geometry.gameObject.layer;
            geometry.gameObject.AddComponent<ServiceRifleAction>().Initialize(movingBolt, knobCenter, loadingClip, cartridges,
                flash.GetComponent<Renderer>(), fullerViewmodel, fullerViewmodel ? CreateServiceMuzzleSmoke() : null);
            Transform result = geometry;
            geometry = previous;
            return result;
        }

        private ParticleSystem CreateServiceMuzzleSmoke()
        {
            if (serviceSmokeMaterial == null)
            {
                Material alphaTemplate = Resources.Load<Material>("ShanheWorldText");
                if (alphaTemplate == null) throw new System.InvalidOperationException("Prepare the prototype's transparent material.");
                serviceSmokeMaterial = new Material(alphaTemplate) { name = "First-person muzzle haze" };
                const int size = 32;
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var uv = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                        float radius = (uv - Vector2.one * 0.5f).magnitude * 2;
                        float wisps = Mathf.PerlinNoise(uv.x * 4 + 0.7f, uv.y * 4 + 1.1f);
                        float alpha = 1 - Mathf.SmoothStep(0.14f, 1, Mathf.Clamp01(radius + (wisps - 0.5f) * 0.26f));
                        pixels[y * size + x] = new Color(1, 1, 1, alpha * (0.32f + wisps * 0.68f));
                    }
                serviceSmokeMaterial.mainTexture = Texture("Muzzle haze alpha", pixels, size, true);
                serviceSmokeMaterial.mainTexture.wrapMode = TextureWrapMode.Clamp;
                owned.Add(serviceSmokeMaterial);
            }
            var source = new GameObject("First-person muzzle haze");
            source.transform.SetParent(geometry, false);
            source.transform.localPosition = ServiceRifleMuzzle + Vector3.forward * 0.023f;
            var particles = source.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.36f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.19f, 0.31f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.075f, 0.13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.44f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new Color(0.46f, 0.45f, 0.435f, 0.40f);
            main.gravityModifier = -0.07f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 8;
            var emission = particles.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, 6) });
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40;
            shape.radius = 0.014f;
            var sizeOverLifetime = particles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.38f, 1, 1.25f));
            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                alphaKeys = new[] { new GradientAlphaKey(0.25f, 0), new GradientAlphaKey(1, 0.19f),
                    new GradientAlphaKey(0, 1) }
            };
            var renderer = source.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = serviceSmokeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return particles;
        }

        private Transform CreateServiceBolt(Transform rifle, bool fullerViewmodel, out Vector3 knobCenter)
        {
            Transform previous = geometry;
            geometry = new GameObject("Moving service rifle bolt").transform;
            geometry.SetParent(rifle, false);
            knobCenter = new Vector3(fullerViewmodel ? 0.075f : 0.048f, 0.002f, 0);
            if (!fullerViewmodel && serviceBoltModel != null) RestoreModel(geometry, serviceBoltModel);
            else
            {
                Material steel = fullerViewmodel
                    ? Solid("Service rifle bolt steel", new Color(0.33f, 0.321f, 0.3f), 0.45f, 0.67f)
                    : Solid("Service rifle bolt steel", new Color(0.21f, 0.22f, 0.21f), 0.85f, 0.4f);
                Material knob = fullerViewmodel
                    ? Solid("Service rifle bolt knob", new Color(0.32f, 0.315f, 0.295f), 0.46f, 0.62f)
                    : Solid("Service rifle bolt knob", new Color(0.22f, 0.23f, 0.22f), 0.82f, 0.4f);
                Pipe(new Vector3(0, 0, -0.025f), new Vector3(0, 0, 0.09f), 0.01f, steel);
                if (fullerViewmodel)
                {
                    Material endSteel = Solid("First-person bolt end", new Color(0.205f, 0.198f, 0.186f), 0.4f, 0.56f);
                    RifleBand("Bolt end collar", -0.022f, 0, 0.0115f, 0.0115f, 0.014f, 0.0025f, steel, 1);
                    Pipe(new Vector3(0, 0, -0.0275f), new Vector3(0, 0, -0.017f), 0.01f, endSteel);
                    Transform tab = RifleProfile("Rolled transverse bolt detail", endSteel, new[]
                    {
                        (-0.0305f, 0.0095f, 0.0008f, 0.0008f), (-0.0295f, 0.0095f, 0.0035f, 0.0022f),
                        (-0.027f, 0.009f, 0.0056f, 0.0032f), (-0.021f, 0.0085f, 0.0053f, 0.003f),
                        (-0.014f, 0.009f, 0.0048f, 0.003f), (-0.007f, 0.0105f, 0.0055f, 0.0038f),
                        (0.004f, 0.0085f, 0.004f, 0.0025f)
                    }, rows: 32, sides: 16, seamUnderneath: true);
                    tab.SetLocalPositionAndRotation(new Vector3(0, 0, -0.024f), Quaternion.Euler(0, 90, 0));
                    RifleProfile("Tapered bolt handle stem", steel, new[]
                    {
                        (0.008f, 0.006f, 0.0095f, 0.0095f),
                        (0.020f, 0.0055f, 0.013f, 0.0125f),
                        (0.030f, 0.0048f, 0.011f, 0.011f),
                        (0.054f, 0.0031f, 0.0085f, 0.0085f),
                        (knobCenter.x - 0.003f, knobCenter.y, 0.0075f, 0.0075f)
                    }, rows: 32, sides: 16).localRotation = Quaternion.Euler(0, 90, 0);
                }
                else
                    Pipe(new Vector3(0.012f, 0.006f, 0), knobCenter - Vector3.right * 0.003f, 0.0045f, steel);
                Sphere("Bolt knob", knobCenter, Vector3.one * 0.04f, knob);
                Combine(geometry);
                if (!fullerViewmodel) serviceBoltModel = CaptureModel(geometry);
            }
            geometry.localPosition = new Vector3(0, 0.011f, -0.115f);
            foreach (Renderer renderer in geometry.GetComponentsInChildren<Renderer>()) renderer.gameObject.layer = 8;
            Transform result = geometry;
            geometry = previous;
            return result;
        }

        private Transform CreateServiceLoadingClip(Transform rifle, bool fullerViewmodel, out Transform[] cartridges)
        {
            Transform previous = geometry;
            geometry = new GameObject("Visible rifle loading clip").transform;
            geometry.SetParent(rifle, false);
            if (!fullerViewmodel && serviceClipModel != null) RestoreModel(geometry, serviceClipModel);
            else
            {
                Material steel = Solid("Loading clip spring steel", new Color(0.12f, 0.13f, 0.13f), 0.78f, 0.36f);
                StreetBlock("Formed loading clip", new Vector3(0, 0.024f, -0.033f),
                    new Vector3(fullerViewmodel ? 0.014f : 0.009f, 0.064f, 0.005f), steel, false, bevel: 0.001f);
                if (fullerViewmodel)
                    foreach (int side in new[] { -1, 1 })
                    {
                        StreetBlock("Folded loading clip edge", new Vector3(side * 0.0065f, 0.024f, -0.028f),
                            new Vector3(0.003f, 0.064f, 0.014f), steel, false, bevel: 0.001f);
                        StreetBlock("Dark loading clip strip", new Vector3(side * 0.0068f, 0.0245f, 0.0075f),
                            new Vector3(0.0028f, 0.061f, 0.004f), steel, false, bevel: 0.0004f);
                        StreetBlock("Loading clip strip foot", new Vector3(side * 0.0068f, -0.004f, -0.008f),
                            new Vector3(0.0028f, 0.003f, 0.035f), steel, false, bevel: 0.0004f);
                    }
                Combine(geometry);
                if (!fullerViewmodel) serviceClipModel = CaptureModel(geometry);
            }
            Transform clip = geometry;
            ModelPart[] cartridgeModel = fullerViewmodel ? null : serviceCartridgeModel;
            Shader closeupMetal = fullerViewmodel ? Resources.Load<Shader>("FirstPersonCartridgeMetal") : null;
            if (fullerViewmodel && closeupMetal == null)
                throw new InvalidOperationException("The first-person cartridge metal shader is missing.");
            cartridges = new Transform[5];
            for (int i = 0; i < cartridges.Length; i++)
            {
                geometry = new GameObject("Rifle cartridge " + (i + 1)).transform;
                geometry.SetParent(clip, false);
                if (cartridgeModel != null) RestoreModel(geometry, cartridgeModel);
                else
                {
                    Material brass = fullerViewmodel
                        ? Solid("Rifle cartridge brass", new Color(0.79f, 0.57f, 0.28f), 0.51f, 0.73f)
                        : Solid("Rifle cartridge brass", new Color(0.43f, 0.29f, 0.12f), 0.8f, 0.38f);
                    Material copper = fullerViewmodel
                        ? Solid("Rifle bullet jacket", new Color(0.43f, 0.23f, 0.12f), 0.72f, 0.52f)
                        : Solid("Rifle bullet jacket", new Color(0.36f, 0.17f, 0.08f), 0.8f, 0.32f);
                    if (fullerViewmodel)
                    {
                        brass.shader = copper.shader = closeupMetal;
                        copper.SetFloat("_CloseupReflection", 0.42f);
                    }
                    RifleProfile("Formed brass cartridge", brass, new[]
                    {
                        (-0.032f, 0f, 0.006f, 0.006f), (-0.029f, 0f, 0.0057f, 0.0057f),
                        (0.017f, 0f, 0.0053f, 0.0053f), (0.024f, 0f, 0.004f, 0.004f),
                        (0.03f, 0f, 0.004f, 0.004f)
                    }, rows: 24, sides: fullerViewmodel ? 24 : 12, seamUnderneath: fullerViewmodel);
                    RifleProfile("Pointed copper jacket", copper, new[]
                    {
                        (0.028f, 0f, 0.0039f, 0.0039f), (0.04f, 0f, 0.0032f, 0.0032f),
                        (0.052f, 0f, 0.00015f, 0.00015f)
                    }, rows: 16, sides: fullerViewmodel ? 24 : 12, seamUnderneath: fullerViewmodel);
                    Combine(geometry);
                    cartridgeModel = CaptureModel(geometry);
                }
                geometry.localPosition = new Vector3(0, i * 0.012f, 0);
                geometry.localRotation = Quaternion.identity;
                cartridges[i] = geometry;
            }
            if (!fullerViewmodel) serviceCartridgeModel = cartridgeModel;
            clip.localPosition = new Vector3(0, 0.035f, -0.08f);
            foreach (Renderer renderer in clip.GetComponentsInChildren<Renderer>()) renderer.gameObject.layer = 8;
            geometry = previous;
            return clip;
        }

        private void RifleBand(string name, float z, float y, float width, float height, float length,
            float thickness, Material material, float exponent = 0.45f)
        {
            const int sides = 48;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int row = 0; row <= 4; row++)
                for (int col = 0; col <= sides; col++)
                {
                    int ring = row % 4;
                    float angle = col * Mathf.PI * 2 / sides;
                    float sx = Mathf.Sin(angle), sy = Mathf.Cos(angle);
                    float inset = ring >= 2 ? thickness : 0;
                    vertices.Add(new Vector3(Mathf.Sign(sx) * Mathf.Pow(Mathf.Abs(sx), exponent) * (width - inset),
                        y + Mathf.Sign(sy) * Mathf.Pow(Mathf.Abs(sy), exponent) * (height - inset),
                        z + (ring == 1 || ring == 2 ? length * 0.5f : -length * 0.5f)));
                    uv.Add(new Vector2(col / (float)sides, row / 4f));
                    if (row > 0 && col < sides)
                    {
                        int p = (row - 1) * (sides + 1) + col;
                        triangles.AddRange(new[] { p, p + sides + 1, p + 1, p + 1, p + sides + 1, p + sides + 2 });
                    }
                }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents();
            owned.Add(mesh);
            var part = new GameObject(name);
            part.transform.SetParent(geometry, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private Transform RifleProfile(string name, Material material, (float z, float y, float width, float height)[] profile,
            int rows = 64, int sides = 24, bool seamUnderneath = false)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int row = 0; row <= rows; row++)
            {
                float t = row / (float)rows;
                float z = Mathf.Lerp(profile[0].z, profile[profile.Length - 1].z, t);
                int section = 1;
                while (section < profile.Length - 1 && profile[section].z < z) section++;
                var a = profile[section - 1];
                var b = profile[section];
                float blend = Mathf.InverseLerp(a.z, b.z, z);
                for (int col = 0; col <= sides; col++)
                {
                    float angle = col * Mathf.PI * 2 / sides + (seamUnderneath ? Mathf.PI : 0);
                    vertices.Add(new Vector3(Mathf.Sin(angle) * Mathf.Lerp(a.width, b.width, blend),
                        Mathf.Lerp(a.y, b.y, blend) + Mathf.Cos(angle) * Mathf.Lerp(a.height, b.height, blend), z));
                    uv.Add(new Vector2(col / (float)sides, t));
                    if (row > 0 && col < sides)
                    {
                        int p = (row - 1) * (sides + 1) + col;
                        triangles.AddRange(new[] { p, p + sides + 1, p + 1, p + 1, p + sides + 1, p + sides + 2 });
                    }
                }
            }
            foreach (int end in new[] { 0, rows })
            {
                int center = vertices.Count;
                var section = profile[end == 0 ? 0 : profile.Length - 1];
                vertices.Add(new Vector3(0, section.y, section.z));
                uv.Add(new Vector2(0.5f, end / (float)rows));
                for (int col = 0; col < sides; col++)
                {
                    int p = end * (sides + 1) + col;
                    triangles.AddRange(end == 0 ? new[] { center, p, p + 1 } : new[] { center, p + 1, p });
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            if (seamUnderneath)
            {
                // Keep the normals continuous across the duplicated UV seam.
                Vector3[] normals = mesh.normals;
                for (int row = 0; row <= rows; row++)
                {
                    int first = row * (sides + 1), last = first + sides;
                    normals[first] = normals[last] = (normals[first] + normals[last]).normalized;
                }
                mesh.normals = normals;
            }
            mesh.RecalculateTangents();
            owned.Add(mesh);
            var part = new GameObject(name);
            part.transform.SetParent(geometry, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }
    }
}
