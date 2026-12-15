using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private enum Airborne { Smoke, Flame, Ember, Soot }

        private readonly List<(Vector3 vent, float size, float width, bool plume)> burningStructureVents =
            new List<(Vector3, float, float, bool)>();
        private readonly List<Light> nanjingFireLights = new List<Light>();
        private Material[] nanjingFireMaterials;
        private Material charredWood, scorchedBrick;

        private void PrepareNanjingAtmosphere()
        {
            Shader shader = Resources.Load<Shader>("NanjingAtmosphere");
            if (shader == null || !shader.isSupported)
                throw new System.InvalidOperationException("The Nanjing atmosphere shader is missing or unsupported.");

            const int resolution = 128;
            var noise = new Color[resolution * resolution];
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    float u = (float)x / resolution, v = (float)y / resolution;
                    float cloud = Noise(u, v, 4) * 0.54f + Noise(u, v, 9) * 0.25f +
                        Noise(u, v, 19) * 0.15f + Noise(u, v, 43) * 0.06f;
                    noise[y * resolution + x] = new Color(cloud, cloud, cloud, 1);
                }
            Texture2D map = Texture("Cloud and flame turbulence", noise, resolution, true);
            nanjingFireMaterials = new Material[4];
            foreach (Airborne kind in System.Enum.GetValues(typeof(Airborne)))
            {
                var material = new Material(shader) { name = "Nanjing " + kind };
                material.SetTexture("_Noise", map);
                material.SetFloat("_Kind", (int)kind);
                nanjingFireMaterials[(int)kind] = material;
                owned.Add(material);
            }

            charredWood = NanjingPhoto("StreetTimber", 1.4f, 0.24f, 0.19f, 0.16f);
            scorchedBrick = NanjingPhoto("Brick", 1.65f, 0.43f, 0.32f, 0.28f);
        }

        private void BuildNanjingAtmosphere()
        {
            for (int i = 0; i < burningStructureVents.Count; i++)
            {
                var (vent, size, width, plume) = burningStructureVents[i];
                int seed = i + 53;
                CreateNanjingParticles(vent, size, seed, Airborne.Flame, width);
                CreateNanjingParticles(vent, size, seed, Airborne.Ember, width);
                if (!plume) continue;
                CreateNanjingParticles(vent + Vector3.up * (0.28f * size), size, seed, Airborne.Smoke, width);
                var source = new GameObject("Firelight inside the damaged structure");
                source.transform.SetParent(geometry, false);
                source.transform.localPosition = vent + Vector3.up * (0.48f * size);
                Light light = source.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 5.2f * size;
                light.color = new Color(1f, 0.44f, 0.19f);
                light.intensity = 4.1f;
                nanjingFireLights.Add(light);
            }
            // Roof smoke marks districts without putting flames or collisions across the evacuation corridor.
            RoofSmoke(9.4f, -31.5f, 5.9f, 1.02f, 21);
            RoofSmoke(-30.321f, -24.433f, 3.0f, 0.75f, 22);
            RoofSmoke(9.4f, -84.2f, 5.7f, 1.42f, 24);
            RoofSmoke(-92.462f, -102.572f, 3.0f, 1.18f, 26);
            RoofSmoke(-113.47f, -143.203f, 8.3f, 1.30f, 27);
            RoofSmoke(33.11f, -117.155f, 5.6f, 1.73f, 28);
            RoofSmoke(77.482f, -120.455f, 3.0f, 2.30f, 29);
            RoofSmoke(-40.538f, -150.337f, 8.3f, 1.98f, 30);
            RoofSmoke(145.064f, -81.037f, 8.3f, 1.96f, 31);
            CreateNanjingParticles(new Vector3(-29.4f, 0.66f, 51.8f), 1.10f, 181, Airborne.Smoke, 1.25f, groundDrift: true);
            CreateNanjingParticles(new Vector3(-3.9f, 0.74f, -74.3f), 1.48f, 182, Airborne.Smoke, 1.45f, groundDrift: true);
            CreateNanjingParticles(new Vector3(-46.2f, 0.92f, -58.3f), 1.08f, 183, Airborne.Smoke, 1.1f, groundDrift: true);

            void RoofSmoke(float x, float z, float roof, float size, int seed) =>
                CreateNanjingParticles(new Vector3(x, roof, z), size, seed, Airborne.Smoke);
        }

        private void NanjingSoot(Vector3 center, Vector3 across, Vector3 up)
        {
            var stain = new NanjingSurface(4);
            stain.Card(center - across + up, center - across - up, center + across - up, center + across + up);
            NanjingMesh("Irregular soot on damaged masonry or boards", stain, nanjingFireMaterials[(int)Airborne.Soot], false);
        }

        private void CreateNanjingParticles(Vector3 point, float scale, int seed, Airborne kind, float spread = 1f,
            bool groundDrift = false)
        {
            bool smoke = kind == Airborne.Smoke, ember = kind == Airborne.Ember;
            var source = new GameObject(groundDrift ? "Smoke sweeping across the street" :
                kind == Airborne.Flame ? "Flames venting from damaged structures" :
                ember ? "Windblown embers" : "Drifting fire smoke");
            source.transform.SetParent(geometry, false);
            source.transform.localPosition = point;
            var particles = source.AddComponent<ParticleSystem>();
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.useAutoRandomSeed = false;
            particles.randomSeed = (uint)(seed * 341 + (int)kind);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = smoke ? 17f : 5f;
            main.prewarm = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = smoke ? 56 : ember ? 42 : 53;
            float lifetime = 0.85f + NanjingValue(seed, 65) * 0.29f;
            main.startLifetime = groundDrift ? new ParticleSystem.MinMaxCurve(4.5f, 7.3f) :
                smoke ? new ParticleSystem.MinMaxCurve(9.2f * lifetime, 14.5f * lifetime) :
                ember ? new ParticleSystem.MinMaxCurve(1.8f, 3.4f) : new ParticleSystem.MinMaxCurve(0.47f, 0.89f);
            main.startSpeed = 0;
            main.startSize3D = groundDrift || !smoke;
            if (groundDrift)
            {
                main.startSizeX = new ParticleSystem.MinMaxCurve(2.8f * scale, 4.8f * scale);
                main.startSizeY = new ParticleSystem.MinMaxCurve(0.9f * scale, 1.8f * scale);
                main.startSizeZ = 1;
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            }
            else if (smoke)
            {
                main.startSize = new ParticleSystem.MinMaxCurve(1.8f * scale, 3.0f * scale);
                main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            }
            else
            {
                main.startSizeX = new ParticleSystem.MinMaxCurve((ember ? 0.023f : 0.50f) * scale, (ember ? 0.058f : 1.12f) * scale);
                main.startSizeY = new ParticleSystem.MinMaxCurve((ember ? 0.044f : 0.77f) * scale, (ember ? 0.114f : 1.98f) * scale);
                main.startSizeZ = 1;
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);
            }
            main.startColor = groundDrift
                ? new ParticleSystem.MinMaxGradient(new Color(0.36f, 0.32f, 0.27f, 0.37f), new Color(0.54f, 0.49f, 0.42f, 0.57f))
                : smoke
                ? new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.14f, 0.13f, 0.72f), new Color(0.32f, 0.29f, 0.25f, 0.84f))
                : new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.48f, 0.22f), new Color(1.0f, 0.89f, 0.66f));
            var emission = particles.emission;
            emission.rateOverTime = smoke ? 3.5f + NanjingValue(seed, 4) * 1.3f : ember ? 10f : 27f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = (smoke ? 0.92f : ember ? 0.72f : 0.55f) * scale;
            shape.scale = new Vector3(spread, smoke ? 0.34f : 0.23f, smoke ? 0.74f : 0.38f);
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            float wind = 0.80f + 0.42f * NanjingValue(seed, 31);
            velocity.x = smoke ? new ParticleSystem.MinMaxCurve(wind, AnimationCurve.EaseInOut(0, -0.42f, 1, -3.35f)) :
                ember ? new ParticleSystem.MinMaxCurve(-1.3f, 0.24f) : new ParticleSystem.MinMaxCurve(-0.46f, 0.17f);
            velocity.y = groundDrift ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.06f, 1, 0.23f)) :
                smoke ? new ParticleSystem.MinMaxCurve(scale, AnimationCurve.Linear(0, 3.2f, 1, 1.16f)) :
                ember ? new ParticleSystem.MinMaxCurve(0.88f, 2.35f) : new ParticleSystem.MinMaxCurve(0.14f, 0.53f);
            velocity.z = smoke ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, -0.38f, 1, -1.13f)) :
                ember ? new ParticleSystem.MinMaxCurve(-0.65f, 0.48f) : new ParticleSystem.MinMaxCurve(-0.25f, 0.15f);
            if (smoke)
            {
                var turbulence = particles.noise;
                turbulence.enabled = true;
                turbulence.strength = groundDrift ? new ParticleSystem.MinMaxCurve(0.15f, 0.34f) :
                    new ParticleSystem.MinMaxCurve(0.36f, 0.94f);
                turbulence.frequency = 0.25f;
                turbulence.scrollSpeed = 0.53f;
                turbulence.quality = ParticleSystemNoiseQuality.Medium;
                var roll = particles.rotationOverLifetime;
                roll.enabled = !groundDrift;
                roll.z = new ParticleSystem.MinMaxCurve(-0.19f, 0.17f);
            }
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, groundDrift ? AnimationCurve.EaseInOut(0, 0.66f, 1, 1.82f) :
                smoke ? AnimationCurve.EaseInOut(0, 0.64f, 1, 3.6f) :
                new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.24f, 1f), new Keyframe(1, ember ? 0.42f : 0.26f)));
            var tint = particles.colorOverLifetime;
            tint.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, smoke ? 0.11f : 0.13f),
                    new GradientAlphaKey(smoke ? 0.52f : 0.88f, 0.68f), new GradientAlphaKey(0, 1) });
            tint.color = fade;

            var renderer = source.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = nanjingFireMaterials[(int)kind];
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = smoke ? 0.5f : 0.23f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Update()
        {
            for (int i = 0; i < nanjingFireLights.Count; i++)
            {
                float t = Time.time + i * 3.71f;
                nanjingFireLights[i].intensity = 2.9f + 2.1f * Mathf.PerlinNoise(t * 4.2f, i * 0.28f) +
                    0.44f * Mathf.Sin(t * 22f);
            }
        }
    }
}
