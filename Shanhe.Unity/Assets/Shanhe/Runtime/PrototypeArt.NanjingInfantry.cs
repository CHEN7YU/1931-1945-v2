using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        internal const float NanjingMachineGunSightOffset = 0.041f;
        private Material nanjingGunmetal, nanjingGunWood;
        private readonly ModelPart[][] nanjingWeapons = new ModelPart[5][];

        internal Transform NanjingAutomaticModel(Transform mount, NanjingInfantry kit)
        {
            PrepareNanjingWeapons();
            Transform previous = geometry;
            geometry = new GameObject(kit.Label).transform;
            geometry.SetParent(mount, false);
            bool assault = kit.Role == NanjingRole.Assault;
            int model = assault ? 0 : kit.Friendly ? 1 : 2;
            if (nanjingWeapons[model] == null) Generate();
            else RestoreModel(geometry, nanjingWeapons[model]);
            Transform result = geometry;
            geometry = previous;
            foreach (Transform child in result.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = mount.gameObject.layer;
            return result;

            void Generate()
            {
                RifleProfile("Worn shaped stock", nanjingGunWood, new[]
                {
                    (-0.42f, -0.055f, 0.021f, 0.054f), (-0.39f, -0.055f, 0.024f, 0.054f),
                    (-0.29f, -0.042f, 0.023f, 0.036f), (-0.19f, -0.025f, 0.017f, 0.019f),
                    (-0.09f, -0.01f, 0.021f, 0.023f), (0.03f, -0.01f, 0.026f, 0.021f)
                }, rows: 20, sides: 12);
                StreetBlock("Action housing", new Vector3(0, 0, 0.08f), new Vector3(0.058f, 0.065f, 0.29f),
                    nanjingGunmetal, false, bevel: 0.009f);
                StreetBlock("Fore-end", new Vector3(0, -0.032f, 0.27f), new Vector3(0.056f, 0.047f, 0.23f),
                    nanjingGunWood, false, bevel: 0.01f);
                Pipe(new Vector3(0, 0.01f, 0.17f), ServiceRifleMuzzle, assault ? 0.021f : 0.016f, nanjingGunmetal);
                Pipe(new Vector3(0, 0.01f, 0.61f), ServiceRifleMuzzle, 0.019f, nanjingGunmetal);
                if (assault)
                    StreetBlock("Side magazine", new Vector3(-0.09f, 0.004f, 0.075f), new Vector3(0.19f, 0.039f, 0.059f),
                        nanjingGunmetal, false, bevel: 0.005f);
                else
                {
                    if (kit.Friendly)
                        StreetBlock("Top magazine", new Vector3(0, 0.103f, 0.11f), new Vector3(0.048f, 0.16f, 0.065f),
                            nanjingGunmetal, false, bevel: 0.006f);
                    else
                        StreetBlock("Offset feed housing", new Vector3(-0.043f, 0.034f, 0.06f), new Vector3(0.078f, 0.075f, 0.12f),
                            nanjingGunmetal, false, bevel: 0.012f);
                    for (int side = -1; side <= 1; side += 2)
                        Pipe(new Vector3(0, 0, 0.52f), new Vector3(0.061f * side, -0.111f, 0.49f), 0.009f, nanjingGunmetal);
                }
                float sightX = !assault && kit.Friendly ? -NanjingMachineGunSightOffset : 0f;
                StreetBlock("Sight mount", new Vector3(sightX * 0.5f, 0.027f, 0.61f),
                    new Vector3(Mathf.Abs(sightX) + 0.017f, 0.018f, 0.029f), nanjingGunmetal, false, bevel: 0.004f);
                StreetBlock("Front sight", new Vector3(sightX, 0.045f, 0.61f), new Vector3(0.012f, 0.028f, 0.023f),
                    nanjingGunmetal, false, bevel: 0.003f);
                Combine(geometry);
                nanjingWeapons[model] = CaptureModel(geometry);
            }
        }

        internal Transform NanjingSupportModel(Transform parent, bool mortar)
        {
            PrepareNanjingWeapons();
            Transform previous = geometry;
            geometry = new GameObject(mortar ? "迫擊炮" : "擲彈筒").transform;
            geometry.SetParent(parent, false);
            int model = mortar ? 3 : 4;
            if (nanjingWeapons[model] == null)
            {
                float scale = mortar ? 1f : 0.62f;
                Vector3 foot = new Vector3(0, 0.09f, -0.19f) * scale;
                Vector3 tip = new Vector3(0, 0.80f, 0.17f) * scale;
                StreetBlock("Base", new Vector3(0, 0.045f, -0.22f) * scale,
                    new Vector3(0.43f, 0.08f, 0.35f) * scale, nanjingGunmetal, false, bevel: 0.035f * scale);
                Pipe(foot, tip, 0.055f * scale, nanjingGunmetal);
                if (mortar)
                    for (int side = -1; side <= 1; side += 2)
                        Pipe(Vector3.Lerp(foot, tip, 0.63f), new Vector3(0.22f * side, 0.045f, 0.22f), 0.018f, nanjingGunmetal);
                Combine(geometry);
                nanjingWeapons[model] = CaptureModel(geometry);
            }
            else RestoreModel(geometry, nanjingWeapons[model]);
            Transform result = geometry;
            geometry = previous;
            return result;
        }

        internal void NanjingSupportImpact(Transform parent, Vector3 point, float radius)
        {
            Burst(Airborne.Smoke, 18, radius * 0.45f, 1.65f, new Color(0.32f, 0.26f, 0.20f, 0.78f));
            Burst(Airborne.Ember, 22, 0.13f, 0.32f, new Color(1f, 0.66f, 0.25f, 0.95f));

            void Burst(Airborne kind, int count, float size, float life, Color color)
            {
                var source = new GameObject("Nanjing impact " + kind);
                source.transform.SetParent(parent, false);
                source.transform.SetPositionAndRotation(point, Quaternion.Euler(-90f, 0, 0));
                var particles = source.AddComponent<ParticleSystem>();
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main;
                main.playOnAwake = false;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.55f, life);
                main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.6f, radius * 1.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(size * 0.49f, size);
                main.startColor = color;
                if (kind == Airborne.Ember) main.gravityModifier = 0.65f;
                var emission = particles.emission;
                emission.rateOverTime = 0;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
                var shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 64;
                shape.radius = 0.28f;
                var growth = particles.sizeOverLifetime;
                growth.enabled = true;
                growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.7f));
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(1f, 0), new GradientAlphaKey(0, 1) });
                var tint = particles.colorOverLifetime;
                tint.enabled = true;
                tint.color = fade;
                source.GetComponent<ParticleSystemRenderer>().sharedMaterial = nanjingFireMaterials[(int)kind];
                particles.Play();
                Destroy(source, life + 0.2f);
            }
        }

        private void PrepareNanjingWeapons()
        {
            if (nanjingGunmetal != null) return;
            nanjingGunmetal = Solid("Nanjing worn equipment steel", new Color(0.11f, 0.12f, 0.105f), 0.62f, 0.36f);
            nanjingGunWood = Photo("RifleStock", 1);
        }
    }
}
