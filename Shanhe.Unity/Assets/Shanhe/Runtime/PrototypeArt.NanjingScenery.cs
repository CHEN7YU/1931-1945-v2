using UnityEngine;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private Material riverStone, avenueSetts, laneSetts, darkTimber, cinnabar, reed, fieldSoil, bronze, clothRed, clothBlue;
        private Material[] leafColors;

        private Material NanjingPhoto(string source, float scale, float r, float g, float b)
        {
            Material result = Photo(source, scale);
            result.SetColor("_BaseColor", new Color(r, g, b));
            result.SetFloat("_BumpScale", source == "StreetMud" ? 0.54f : 0.80f);
            result.SetFloat("_Smoothness", source == "StreetMud" ? 0.30f : 0.48f);
            return result;
        }

        private void PrepareNanjingMaterials()
        {
            riverStone = NanjingPhoto("StreetConcrete", 2.15f, 0.61f, 0.65f, 0.61f);
            avenueSetts = NanjingPhoto("Ground", 2.4f, 0.72f, 0.76f, 0.74f);
            laneSetts = NanjingPhoto("Ground", 2.4f, 0.81f, 0.75f, 0.63f);
            darkTimber = NanjingPhoto("StreetTimber", 1.65f, 0.41f, 0.40f, 0.37f);
            cinnabar = NanjingPhoto("StreetTimber", 1.65f, 0.63f, 0.30f, 0.20f);
            fieldSoil = NanjingPhoto("StreetMud", 2.15f, 0.66f, 0.54f, 0.40f);
            bronze = Solid("Dark patinated bronze", new Color(0.20f, 0.22f, 0.16f), 0.39f, 0.27f);
            reed = Solid("Dry reed stalks", new Color(0.45f, 0.39f, 0.21f), 0, 0.16f);
            clothRed = Uniform("Faded red dyed cotton", new Color(0.43f, 0.19f, 0.13f));
            clothBlue = Uniform("Faded indigo cotton", new Color(0.18f, 0.28f, 0.34f));
            leafColors = WillowMaterials();
        }

        internal void LightNanjing(Camera camera, Light sun)
        {
            LightWorld(camera, sun, winterSky: true);
            sun.transform.rotation = FromSource(Quaternion.Euler(38f, 142f, 0f));
            sun.color = new Color(1f, 0.80f, 0.62f);
            sun.intensity = 1.24f;
            sun.shadowStrength = 0.70f;
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.57f, 0.59f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.39f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.23f, 0.22f, 0.21f);
            RenderSettings.fogColor = new Color(0.54f, 0.53f, 0.50f);
            RenderSettings.fogDensity = 0.0071f;
            camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().antialiasing =
                UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        private static float NanjingValue(int seed, int salt)
        {
            unchecked
            {
                uint x = (uint)seed * 0x9E3779B9u + (uint)salt * 0x85EBCA6Bu + 1937;
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                return ((x ^ (x >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        private void NanjingBeam(string name, Vector3 a, Vector3 b, float radius, Material material) =>
            Cylinder(name, (a + b) * 0.5f, radius, Vector3.Distance(a, b), material).localRotation =
                Quaternion.FromToRotation(Vector3.up, b - a);

        private void BuildBridgeStonework(Material masonry)
        {
            var vaults = new NanjingSurface(520);
            foreach (float z in new[] { 42f, 52f, 62f })
            {
                const int segments = 14;
                for (int i = 0; i < segments; i++)
                {
                    Vector3 a = Arch(i, -4.7f), b = Arch(i + 1, -4.7f);
                    Vector3 c = Arch(i + 1, 4.7f), d = Arch(i, 4.7f);
                    vaults.Quad(a, d, c, b, 2.35f);
                    vaults.Quad(a, End(a), End(b), b, 2.35f);
                    vaults.Quad(d, c, End(c), End(d), 2.35f);
                }
                Vector3 Arch(int i, float x)
                {
                    float a = i * Mathf.PI / segments;
                    return new Vector3(BridgeX + x, -1.60f + 1.47f * Mathf.Sin(a), z + 4.95f * Mathf.Cos(a));
                }
                Vector3 End(Vector3 p) => new Vector3(p.x, -0.22f, p.z);
            }
            NanjingMesh("Three masonry spans under the bridge deck", vaults, masonry, false);
            const float breakStart = 47.15f, breakEnd = 53.55f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = BridgeX + side * 4.82f;
                bool damaged = side < 0;
                if (damaged)
                {
                    Rail(BridgeZ - 21.5f, breakStart);
                    Rail(breakEnd, BridgeZ + 21.5f);
                    for (int i = 0; i < 10; i++)
                    {
                        float shard = 0.14f + NanjingValue(i, 65) * 0.24f;
                        float z = i < 5 ? breakStart + (i + 0.4f) * 0.22f : breakEnd - (i - 4.6f) * 0.24f;
                        StreetBlock("Splintered bridge parapet masonry",
                            new Vector3(x + NanjingValue(i, 53) * 0.16f, BridgeDeck + shard * 0.55f, z),
                            new Vector3(0.36f, shard, 0.24f + NanjingValue(i, 54) * 0.20f),
                            i % 3 == 0 ? riverStone : masonry, false, Quaternion.Euler(0, i * 7f, 0), 0.032f);
                    }
                    NanjingDebris(new Vector3(x + 1.15f, BridgeDeck, 51.1f), 1.04f, 3.3f, masonry, 42);
                    StreetBlock("Dislodged bridge capstone", new Vector3(x + 1.42f, BridgeDeck + 0.14f, 49.2f),
                        new Vector3(0.49f, 0.22f, 0.94f), riverStone, false, Quaternion.Euler(7f, 41f, -12f), 0.04f);
                }
                else Rail(BridgeZ - 21.5f, BridgeZ + 21.5f);
                for (int i = 0; i <= 14; i++)
                {
                    float z = 31 + 3 * i;
                    if (damaged && z > breakStart - 0.25f && z < breakEnd + 0.25f) continue;
                    Cube("Bridge capstone", new Vector3(x, BridgeDeck + 0.79f, z),
                        new Vector3(0.5f, 0.24f, 0.42f), plaster);
                }
                for (int i = 0; i < 14; i++)
                {
                    float z = 32.5f + 3 * i;
                    if (damaged && z + 1.19f > breakStart && z - 1.19f < breakEnd) continue;
                    StreetBlock("Carved bridge rail inset", new Vector3(x - side * 0.184f, 0.43f, z),
                        new Vector3(0.07f, 0.33f, 2.37f), riverStone, false, bevel: 0.026f);
                }

                void Rail(float start, float end)
                {
                    float z = (start + end) / 2f;
                    Cube("Bridge stone rail", new Vector3(x, BridgeDeck + 0.36f, z),
                        new Vector3(0.36f, 0.72f, end - start), masonry, true);
                    Cube("Rounded rail cap band", new Vector3(x, BridgeDeck + 0.72f, z),
                        new Vector3(0.46f, 0.14f, end - start), riverStone);
                }
            }
        }

        private void DressEvacuationDamage(Material stone, Material tile)
        {
            Spill(-6.3f, 23.8f, 1.85f, 1.2f, 215);
            Spill(3.35f, -45.65f, 0.8f, 2.7f, 244);
            Spill(3.48f, -68.5f, 0.96f, 3.25f, 294);
            Spill(-3.9f, -76.15f, 1.07f, 1.9f, 317);
            Spill(-44.1f, -57.8f, 2.3f, 0.97f, 361);
            Spill(-102.6f, -90.1f, 0.96f, 2.8f, 407);
            Spill(-138.3f, -123.6f, 2.2f, 1.1f, 460);

            void Spill(float x, float z, float w, float d, int seed)
            {
                var p = new Vector3(x, 0.043f, z);
                NanjingSoot(p - Vector3.up * 0.013f, Vector3.right * (w * 1.17f), Vector3.forward * (d * 1.2f));
                NanjingDebris(p, w, d, stone, seed);
                for (int i = 0; i < 22; i++)
                {
                    int n = seed + i * 7;
                    float scale = 0.65f + NanjingValue(n, 6) * 0.73f;
                    Vector3 pos = p + new Vector3(w * (NanjingValue(n, 2) * 2 - 1), 0.029f + (i % 3) * 0.021f,
                        d * (NanjingValue(n, 3) * 2 - 1));
                    StreetBlock("Scattered broken clay roof tiles", pos, new Vector3(0.16f, 0.036f, 0.29f) * scale,
                        tile, false, Quaternion.Euler(i % 5 * 9f, NanjingValue(n, 7) * 360f, i % 6 * 5), 0.016f);
                }
                NanjingBeam("Fallen framing beside the walking lane", p + new Vector3(-w * 0.72f, 0.08f, -d * 0.60f),
                    p + new Vector3(w * 0.58f, 0.17f, d * 0.63f), 0.083f, charredWood);
            }
        }

        private bool BuildEvacuationRuin(Vector3 center, float width, float depth, int floors, Quaternion heading,
            Material stone, Material tile)
        {
            bool west = Mathf.Abs(center.x + 112.6f) < 0.02f && Mathf.Abs(center.z + 88.678f) < 0.02f;
            bool market = Mathf.Abs(center.x + 7.7f) < 0.02f && Mathf.Abs(center.z + 74f) < 0.02f;
            if (!west && !market) return false;
            if (west)
            {
                heading *= Quaternion.Euler(0, -90f, 0);
                (width, depth) = (depth, width);
            }
            float w = width * 0.5f, d = depth * 0.5f, shoulder = (floors - 1) * 2.65f;
            Vector3 P(float x, float y, float z) => center + heading * new Vector3(x, y, z);
            Part("Burnt dwelling rear wall", 0, (shoulder + 1.3f) * 0.5f, d - 0.13f, width, shoulder + 1.3f, 0.26f, stone);
            Part("Burnt dwelling side return", -w + 0.14f, (shoulder + 0.8f) * 0.5f, 0, 0.28f, shoulder + 0.8f, depth, stone);
            Part("Burnt dwelling side return", w - 0.14f, 0.83f, 0, 0.28f, 1.66f, depth, scorchedBrick);
            Part("Retained floor over ruined frontage", 0, shoulder - 0.12f, d * 0.35f, width - 0.34f, 0.23f, depth * 0.63f, charredWood);
            NanjingRoof(P(0, shoulder + 1.30f, d * 0.51f), width + 0.24f, depth * 0.59f, 0.84f, heading, tile);
            for (int i = 0; i < 12; i++)
            {
                float span = width / 12;
                float x = -w + (i + 0.5f) * span;
                float h = (shoulder + 0.74f) * Mathf.Pow(1 - i / 12f, 1.65f) + 0.22f * NanjingValue(i, 53);
                if (i is 7 or 8) h = 0.38f;
                Part("Broken masonry at the missing facade", x, h * 0.5f, -d + 0.15f, span + 0.012f, h, 0.31f,
                    i % 4 == 1 ? scorchedBrick : stone);
                if (i % 3 != 1)
                    NanjingBeam("Exposed and snapped ceiling timber", P(x, shoulder, d * 0.21f),
                        P(x + NanjingValue(i, 67) * 0.42f, shoulder - NanjingValue(i, 68) * 0.94f,
                            -d * (0.28f + NanjingValue(i, 36) * 0.94f)), 0.061f, charredWood);
            }
            NanjingBeam("Fallen roof ridge", P(-w * 0.69f, shoulder - 0.19f, d * 0.08f),
                P(w * 0.66f, 0.21f, -d - 0.22f), 0.092f, charredWood);
            NanjingDebris(P(0.27f, 0.031f, -d - 0.43f), west ? 0.84f : 1.08f, 1.35f, scorchedBrick, west ? 77 : 139);
            return true;

            void Part(string name, float x, float y, float z, float sx, float sy, float sz, Material material) =>
                NanjingLotBox(name, P(x, y, z), new Vector3(sx, sy, sz), material, true, heading);
        }

        private void DressBarbican(Material stone)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (float x in new[] { 5.2f, 12.2f, 19.2f, 34.8f })
                {
                    float p = side * x;
                    StreetBlock("Sloping stone foot of city wall", new Vector3(p, 0.34f, 21.29f),
                        new Vector3(3.2f, 0.69f, 0.58f), stone, false, bevel: 0.06f);
                    StreetBlock("Barbican plaque pilaster", new Vector3(p, 3.75f, 21.14f),
                        new Vector3(0.35f, 7.5f, 0.30f), stone, false, bevel: 0.038f);
                }
                Vector3 recess = new Vector3(side * 4.7f, 0, 23.9f);
                NanjingDebris(recess, 1.75f, 0.9f, stone, side + 5);
                Cylinder("Gate lantern stone mounting", new Vector3(side * 2.45f, 2.42f, 21.32f), 0.10f, 0.45f, metal);
                Lantern(new Vector3(side * 2.45f, 2.04f, 21.53f), metal);
            }
            ScannedProp("Crate", new Vector3(-7.3f, 0, -1.45f), -12);
            ScannedProp("Crate", new Vector3(-8.8f, 0, -1.23f), 5);
            NanjingDebris(new Vector3(7.7f, 0, 2.2f), 1.4f, 1.4f, stone, 38);
        }

        private void Lantern(Vector3 point, Material frame)
        {
            Sphere("Warm paper lantern", point, new Vector3(0.235f, 0.34f, 0.235f), lamp);
            foreach (float h in new[] { -0.16f, 0.16f })
                Cylinder("Lantern rim", point + Vector3.up * h, 0.092f, 0.034f, frame);
        }

        private void NanjingDebris(Vector3 center, float width, float depth, Material stone, int seed)
        {
            for (int i = 0; i < 34; i++)
            {
                int n = (seed + 11) * 41 + i;
                float x = NanjingValue(n, 1) * 2 - 1, z = NanjingValue(n, 2) * 2 - 1;
                float scale = 0.06f + 0.34f * (1 - 0.48f * (Mathf.Abs(x) + Mathf.Abs(z))) * NanjingValue(n, 3);
                StreetBlock("Chipped masonry fragments", center + new Vector3(x * width, scale * 0.36f, z * depth),
                    new Vector3(scale * 1.7f, scale * 0.85f, scale), i % 4 == 0 ? riverStone : stone, false,
                    Quaternion.Euler(NanjingValue(n, 5) * 31, NanjingValue(n, 6) * 360, NanjingValue(n, 7) * 63), 0.04f);
            }
        }

        private void NanjingWindow(Vector3 center, Quaternion rotation, bool shop, bool detailed, int variant)
        {
            float width = shop ? 1.16f : 0.82f, height = shop ? 1.35f : 1.03f;
            Frame("Deep window reveal", Vector3.zero, new Vector3(width + 0.12f, height + 0.15f, 0.15f), darkTimber);
            Material pane = (variant & 3) == 1 ? black : glass;
            Frame("Obscured old glass", new Vector3(0, 0, -0.088f), new Vector3(width, height, 0.03f), pane);
            Frame("Overhanging dressed stone sill", new Vector3(0, -height * 0.52f, -0.065f),
                new Vector3(width + 0.27f, 0.14f, 0.31f), riverStone);
            if (!detailed) return;
            bool shuttered = !shop && (variant & 3) < 2;
            if (shop)
                Frame("Carved masonry window lintel", new Vector3(0, height * 0.52f, -0.07f),
                    new Vector3(width + 0.29f, 0.17f, 0.27f), plaster);
            for (int side = -1; side <= 1; side += 2)
            {
                Frame("Window jamb", new Vector3(side * width * 0.50f, 0, -0.12f),
                    new Vector3(0.066f, height + 0.04f, 0.096f), wood);
                if (shuttered)
                {
                    float x = side * width * 0.79f;
                    Frame("Weathered casement shutter", new Vector3(x, 0, -0.13f),
                        new Vector3(width * 0.34f, height, 0.065f), variant % 2 == 0 ? darkTimber : cinnabar);
                    for (int i = -1; i <= 1; i += 2)
                        Frame("Shutter strap", new Vector3(x, i * height * 0.30f, -0.174f),
                            new Vector3(width * 0.34f, 0.047f, 0.028f), black);
                }
            }
            Frame("Glazing bars", new Vector3(0, 0, -0.124f), new Vector3(0.052f, height, 0.056f), wood);
            Frame("Window transom", new Vector3(0, 0.10f, -0.124f), new Vector3(width, 0.057f, 0.055f), wood);

            void Frame(string name, Vector3 at, Vector3 size, Material material) =>
                NanjingLotBox(name, center + rotation * at, size, material, false, rotation);
        }

        private void BuildNanjingShopfront(Vector3 center, Quaternion rotation, float width, float depth, bool detail,
            int variant)
        {
            float face = -depth * 0.5f;
            Material trim = variant % 3 == 0 ? cinnabar : darkTimber;
            float span = width * 0.84f;
            ShopBox("Full-height timber shopfront", P(0, 1.09f, -0.085f), new Vector3(span, 2.18f, 0.15f), trim);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * span * 0.326f;
                ShopBox("Shop display panels", P(x, 1.37f, -0.166f),
                    new Vector3(span * 0.30f, 1.10f, 0.043f), variant % 4 == 0 ? wood : black);
                if (!detail) continue;
                for (int i = -1; i <= 1; i++)
                    ShopBox("Slender shopfront mullion", P(x + i * span * 0.10f, 1.37f, -0.199f),
                        new Vector3(0.042f, 1.15f, 0.058f), trim);
                ShopBox("Shop display sill", P(x, 0.79f, -0.19f),
                    new Vector3(span * 0.32f, 0.09f, 0.19f), wood);
            }
            ShopBox("Raised shop threshold", P(0, 0.091f, -0.19f), new Vector3(span, 0.18f, 0.43f), riverStone);
            if (!detail) return;
            var names = new[] { "永和茶莊", "金陵布行", "同春藥號", "裕民米舖", "秦淮書社", "福順雜貨" };
            StreetSign(names[variant % names.Length], P(0, 2.47f, -0.22f), span * 0.76f, rotation, plaster);
            if (variant % 5 == 0)
            {
                NanjingRoof(P(0, 2.05f, -0.43f), span, 1.81f, 0.36f, rotation, riverStone, collision: false);
                return;
            }

            var awning = new NanjingSurface(120);
            for (int i = 0; i < 10; i++)
            {
                float a = (i / 10f - 0.5f) * span, b = ((i + 1f) / 10f - 0.5f) * span;
                float bow = Mathf.Cos((i + 0.5f - 5) * 0.26f) * 0.09f;
                Vector3 l = P(a, 2.43f, -0.14f), r = P(b, 2.43f, -0.14f);
                Vector3 m = P(a, 2.19f - bow, -0.68f), n = P(b, 2.19f - bow, -0.68f);
                Vector3 f = P(a, 2.07f, -1.2f), g = P(b, 2.07f, -1.2f);
                awning.Quad(f, m, n, g, 0.4f);
                awning.Quad(m, l, r, n, 0.4f);
                awning.Quad(g, n, m, f, 0.4f);
                awning.Quad(n, r, l, m, 0.4f);
                Vector3 h = P((a + b) * 0.5f, 1.93f, -1.21f);
                awning.Quad(f, g, h, h + rotation * Vector3.left * 0.012f, 0.4f);
            }
            NanjingMesh("Curved cotton shop canopy", awning, variant % 2 == 0 ? clothRed : clothBlue, false);
            for (int side = -1; side <= 1; side += 2)
                NanjingBeam("Shop canopy bracket", P(side * span * 0.48f, 1.74f, -0.12f),
                    P(side * span * 0.48f, 2.08f, -1.2f), 0.029f, wood);
            if ((variant & 3) == 1) Lantern(P(span * 0.40f, 1.75f, -0.91f), metal);

            Vector3 P(float x, float y, float z) => center + rotation * new Vector3(x, y, face + z);
            void ShopBox(string name, Vector3 at, Vector3 size, Material material) =>
                NanjingLotBox(name, at, size, material, false, rotation);
        }

        private static NanjingCityData.Lot FindNanjingTempleLot(NanjingCityData city)
        {
            NanjingCityData.Lot best = null;
            float nearest = float.PositiveInfinity;
            foreach (NanjingCityData.Lot lot in city.lots)
            {
                if (lot.commercial || lot.floors <= 1 || lot.x <= -51 || lot.x >= -24 ||
                    lot.z <= -68 || lot.z >= -28 || lot.width <= 5 || lot.depth <= 5) continue;
                float distance = (new Vector2(lot.x, lot.z) - new Vector2(-38, -47)).sqrMagnitude;
                if (distance >= nearest) continue;
                best = lot;
                nearest = distance;
            }
            return best ?? throw new System.InvalidOperationException("The city layout has no roadside temple parcel.");
        }

        private void BuildNanjingTemple(Vector3 c, float width, float depth, Quaternion q, Material stone, Material tile)
        {
            Cube("Temple masonry platform", P(0, 0.26f, 0), new Vector3(width, 0.52f, depth), riverStone, true, q);
            Cube("Temple raised threshold", P(0, 0.125f, -depth * 0.53f), new Vector3(2.6f, 0.25f, 0.61f), riverStone, true, q);
            Cube("Temple vestibule rear wall", P(0, 1.98f, depth * 0.13f), new Vector3(width * 0.89f, 2.9f, 0.35f), cinnabar, true, q);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= 1; i++)
                {
                    Vector3 p = P(side * width * (0.18f + i * 0.24f), 0.52f, -depth * 0.36f);
                    Cylinder("Red temple column", p + Vector3.up * 1.41f, 0.123f, 2.82f, cinnabar, true);
                    Cylinder("Temple stone column base", p + Vector3.up * 0.13f, 0.21f, 0.26f, stone);
                    Lantern(p + Vector3.up * 2.55f + q * new Vector3(side * 0.57f, 0, -0.11f), cinnabar);
                }
                Cube("Low temple side enclosure", P(side * width * 0.46f, 1.36f, 0.12f),
                    new Vector3(0.22f, 1.69f, depth * 0.76f), plaster, true, q);
            }
            StreetSign("城南小廟", P(0, 2.98f, -depth * 0.39f), 2.12f, q, plaster);
            NanjingRoof(P(0, 3.41f, -0.11f), width + 1.05f, depth + 0.85f, 1.30f, q, tile);
            Vector3 urn = P(0, 0.52f, -depth * 0.23f);
            Cylinder("Incense burner stand", urn + Vector3.up * 0.18f, 0.19f, 0.36f, bronze, true);
            Sphere("Rounded bronze incense bowl", urn + Vector3.up * 0.42f, new Vector3(0.65f, 0.41f, 0.60f), bronze);
            Cylinder("Incense burner rim", urn + Vector3.up * 0.59f, 0.34f, 0.07f, bronze);

            Vector3 P(float x, float y, float z) => c + q * new Vector3(x, y, z);
        }

        private void CrateTable(Vector3 c, bool withLantern = true)
        {
            StreetBlock("Timber ledger desk", c + Vector3.up * 0.86f, new Vector3(1.48f, 0.12f, 0.72f), wood, true);
            for (int side = -1; side <= 1; side += 2)
                Cube("Ledger desk trestle", c + new Vector3(side * 0.54f, 0.42f, 0), new Vector3(0.17f, 0.84f, 0.64f), wood, true);
            Cube("Red-bound evacuation register", c + new Vector3(-0.15f, 0.947f, 0.036f),
                new Vector3(0.39f, 0.055f, 0.28f), clothRed);
            Cube("Pale register pages", c + new Vector3(-0.15f, 0.951f, 0.058f),
                new Vector3(0.363f, 0.038f, 0.254f), plaster);
            if (withLantern) Lantern(c + new Vector3(0.52f, 1.093f, 0.087f), black);
        }

        private void MarketShelter(Vector3 p, Quaternion q, Material tile)
        {
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 foot = p + q * new Vector3(x * 1.85f, 0, z * 0.86f);
                    Cylinder("Market shelter post", foot + Vector3.up * 1.27f, 0.083f, 2.54f, darkTimber, true);
                    Cylinder("Market shelter granite foot", foot + Vector3.up * 0.12f, 0.14f, 0.24f, riverStone);
                }
            NanjingRoof(p + Vector3.up * 2.58f, 4.48f, 2.28f, 0.67f, q, tile);
            Cube("Market shelter bench top", p + Vector3.up * 0.43f, new Vector3(2.9f, 0.098f, 0.38f), wood, false, q);
            for (int side = -1; side <= 1; side += 2)
                Cube("Market shelter bench feet", p + q * new Vector3(side * 1.15f, 0.216f, 0),
                    new Vector3(0.13f, 0.43f, 0.35f), darkTimber, false, q);
        }

        private void DressNanjingDock(Material stone, Material tile)
        {
            RuinedDockShelter(new Vector3(-179.9f, DockDeck, DockZ - 6.05f), Quaternion.Euler(0, 90, 0), tile);
            MarketShelter(new Vector3(-179.0f, DockDeck, DockZ + 6.2f), Quaternion.Euler(0, 74, 0), tile);
            StreetSign("船期告示", new Vector3(-177.92f, DockDeck + 0.30f, DockZ - 6.05f),
                1.46f, Quaternion.Euler(0, -90, 35), charredWood);
            for (int i = 0; i < 6; i++)
                ScannedProp("Crate", new Vector3(-181.55f - 0.64f * (i % 3), DockDeck + i / 3 * 0.34f,
                    DockZ + 4.51f + i % 2 * 0.52f), i % 2 == 0 ? 9f : -13f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(-174.15f, DockDeck, DockZ + side * 2.55f);
                NanjingBeam("Braced dock entrance", p + Vector3.up * 2.1f, p + new Vector3(0, 3.22f, -side * 0.86f), 0.085f, darkTimber);
                Lantern(p + new Vector3(-0.11f, 2.44f, -side * 0.55f), darkTimber);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 mast = new Vector3(-187.1f - i * 2.65f, DockDeck, DockZ + side * 2.28f);
                    Cylinder("Mooring bollard", mast + Vector3.up * 0.28f, 0.105f, 0.56f, darkTimber);
                    Cylinder("Bollard iron cap", mast + Vector3.up * 0.56f, 0.12f, 0.065f, metal);
                    if (i < 3)
                    {
                        NanjingBeam("Hemp rope rail", mast + Vector3.up * 0.47f,
                            mast + new Vector3(-1.32f, 0.37f, 0), 0.025f, reed);
                        NanjingBeam("Hemp rope rail", mast + new Vector3(-1.32f, 0.37f, 0),
                            mast + new Vector3(-2.65f, 0.47f, 0), 0.025f, reed);
                    }
                }
                NanjingDebris(new Vector3(-182.2f, 0, DockZ + side * 11.6f), 3f, 1.2f, stone, 51 + side);
            }
            Transform root = geometry;
            foreach ((float x, float z, float y, float length) in new[]
            {
                (-189.0f, -144.3f, -6f, 3.1f), (-195.4f, -144.5f, 5f, 2.85f),
                (-189.3f, -135.6f, 5f, 3.15f), (-196.1f, -134.8f, -13f, 3.32f)
            })
            {
                geometry = new GameObject("Moored river sampan").transform;
                geometry.SetParent(root, false);
                geometry.SetLocalPositionAndRotation(new Vector3(x, -0.29f, z), Quaternion.Euler(0, y, 0));
                NanjingBoat(length, 0.96f, tile, false);
            }
            geometry = root;
        }

        private void RuinedDockShelter(Vector3 p, Quaternion q, Material tile)
        {
            Vector3 P(float x, float y, float z) => p + q * new Vector3(x, y, z);
            foreach (int side in new[] { -1, 1 })
            {
                float z = side * 0.87f;
                Cylinder("Surviving granite shelter footing", P(-1.85f, 0.12f, z), 0.14f, 0.24f, riverStone);
                Cylinder("Surviving granite shelter footing", P(1.85f, 0.12f, z), 0.14f, 0.24f, riverStone);
                Vector3 stump = P(-1.91f, side > 0 ? 0.64f : 1.22f, z + 0.08f);
                NanjingBeam("Snapped shelter post", P(-1.85f, 0.22f, z), stump, 0.105f, charredWood);
                NanjingBeam("Hanging split post", stump, stump + q * new Vector3(-0.15f, 0.31f, side * 0.07f), 0.039f, darkTimber);
                NanjingBeam("Leaning remaining post", P(1.85f, 0.22f, z), P(1.61f, 2.37f, z - 0.19f), 0.091f, charredWood);
                NanjingBeam("Twisted shelter eave beam", P(1.7f, 2.40f, z - 0.17f), P(-1.91f, 0.36f, z + 0.22f), 0.092f, charredWood);
            }
            NanjingBeam("Sagging shelter ridge", P(-2.01f, 0.52f, -0.14f), P(1.93f, 2.91f, -0.11f), 0.092f, charredWood);
            var roof = new NanjingSurface(544);
            var blackened = new NanjingSurface(260);
            for (int i = 0; i < 13; i++)
            {
                float x = -2f + i * 0.30f;
                for (int side = -1; side <= 1; side += 2)
                {
                    NanjingBeam("Collapsed tile roof rafters", Slab(x, side, 0), Slab(x, side, 1.0f), 0.040f, charredWood);
                    for (int row = 0; row < 5; row++)
                    {
                        float a = row / 5f, b = (row + 1f) / 5f;
                        if ((side > 0 && i > 2 && i < 9 && row > 1) || NanjingValue(i + row * 13, 61 + side) < 0.22f)
                            continue;
                        var material = (i + row) % 4 == 0 ? blackened : roof;
                        Vector3 p0 = Slab(x, side, a), p1 = Slab(x, side, b), p2 = Slab(x + 0.29f, side, b), p3 = Slab(x + 0.29f, side, a);
                        if (side > 0) material.Quad(p0, p1, p2, p3, 0.82f);
                        else material.Quad(p3, p2, p1, p0, 0.82f);
                    }
                }
            }
            NanjingMesh("Fallen canopy with torn-open courses of clay tiles", roof, tile, false);
            NanjingMesh("Sooted remnants of the collapsed canopy", blackened, sootTile, false);
            NanjingSoot(P(-0.23f, 0.045f, 0.32f), q * Vector3.right * 2.1f, q * Vector3.forward * 1.4f);
            NanjingDebris(P(-0.24f, 0.025f, 0.42f), 1.81f, 0.89f, scorchedBrick, 570);
            burningStructureVents.Add((P(-0.68f, 1.28f, 0.45f), 0.98f, 1.12f, true));
            burningStructureVents.Add((P(0.65f, 2.01f, 0.31f), 0.86f, 1.16f, false));

            Vector3 Slab(float x, int side, float t) =>
                P(x, 0.64f + (x + 2f) * 0.57f - t * (0.25f + (x + 2f) * 0.06f),
                    -0.12f + side * t * 1.17f);
        }

        private void NanjingBoat(float length, float beam, Material tile, bool playable)
        {
            var underside = new NanjingSurface(192);
            var hull = new NanjingSurface(192);
            var deck = new NanjingSurface(80);
            var ribs = new[] { (-1f, 0.08f), (-0.84f, 0.54f), (-0.59f, 0.83f), (-0.29f, 0.99f),
                (0.12f, 1f), (0.44f, 0.94f), (0.62f, 0.75f) };
            const float floor = 0.44f;
            for (int i = 1; i < ribs.Length; i++)
            {
                var (u, a) = ribs[i - 1];
                var (v, b) = ribs[i];
                float x = length * u, nx = length * v;
                Vector3 Line(float xx, float h, float w) => new Vector3(xx, h, w * beam);
                deck.Quad(Line(x, floor, -a), Line(x, floor, a), Line(nx, floor, b), Line(nx, floor, -b), 1.45f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float y = i == 1 ? 0.73f : 0.56f;
                    Vector3 keelA = Line(x, i == 1 ? 0.20f : -0.28f, a * side * 0.41f);
                    Vector3 keelB = Line(nx, -0.28f, b * side * 0.41f);
                    Vector3 waterA = Line(x, 0.063f, a * side * 0.83f), waterB = Line(nx, 0.063f, b * side * 0.83f);
                    Vector3 topA = Line(x, y, a * side), topB = Line(nx, 0.56f, b * side);
                    if (side > 0)
                    {
                        underside.Quad(keelA, keelB, waterB, waterA, 1.65f);
                        hull.Quad(waterA, waterB, topB, topA, 1.65f);
                    }
                    else
                    {
                        underside.Quad(keelB, keelA, waterA, waterB, 1.65f);
                        hull.Quad(waterB, waterA, topA, topB, 1.65f);
                    }
                    NanjingBeam("Bent gunwale", topA, topB, 0.056f, darkTimber);
                    if (i == ribs.Length - 1 && playable)
                        NanjingBeam("Boarding grip", topB, topB + Vector3.up * 0.53f, 0.06f, wood);
                }
            }
            float end = length * ribs[ribs.Length - 1].Item1;
            underside.Quad(new Vector3(end, -0.28f, -beam * 0.32f), new Vector3(end, 0.065f, -beam * 0.62f),
                new Vector3(end, 0.065f, beam * 0.62f), new Vector3(end, -0.28f, beam * 0.32f), 1.6f);
            hull.Quad(new Vector3(end, 0.065f, -beam * 0.62f), new Vector3(end, floor, -beam * 0.75f),
                new Vector3(end, floor, beam * 0.75f), new Vector3(end, 0.065f, beam * 0.62f), 1.6f);
            NanjingMesh("Tarred boat bottom", underside, darkTimber, false);
            NanjingMesh("Raked timber hull", hull, wood, false);
            NanjingMesh("Open deck planking", deck, wood, playable);
            NanjingBeam("Stem of the boat", new Vector3(-length, 0.42f, 0), new Vector3(-length - 0.13f, 0.79f, 0),
                0.072f, darkTimber);
            NanjingBeam("Joined stem cap", new Vector3(-length, 0.73f, -beam * 0.10f),
                new Vector3(-length, 0.73f, beam * 0.10f), 0.055f, darkTimber);
            for (int s = -1; s <= 1; s += 2)
                for (int i = -2; i < 2; i++)
                {
                    float x = (i + 0.25f) * length * 0.28f;
                    Vector3 p = new Vector3(x, floor + 0.19f, s * beam * 0.72f);
                    Cube("Boat side bench", p, new Vector3(length * 0.26f, 0.09f, beam * 0.27f), wood, playable);
                    NanjingBeam("Canopy bow", p + Vector3.down * 0.2f,
                        p + new Vector3(0, 1.31f, s * 0.09f), 0.041f, darkTimber);
                }
            float canopyLength = length * 0.92f;
            var canopy = new NanjingSurface(160);
            for (int i = 0; i < 14; i++)
            {
                Vector3 a = Canopy(i, -canopyLength * 0.7f), b = Canopy(i + 1, -canopyLength * 0.7f);
                Vector3 c = Canopy(i + 1, canopyLength * 0.3f), d = Canopy(i, canopyLength * 0.3f);
                canopy.Quad(a, b, c, d, 1.2f);
                canopy.Quad(d, c, b, a, 1.2f);
                NanjingBeam("Woven canopy end rim", a, b, 0.032f, wood);
                NanjingBeam("Woven canopy end rim", d, c, 0.032f, wood);
            }
            NanjingMesh("Rounded woven ferry shelter", canopy, playable ? clothBlue : canvas, false);
            if (playable)
                Lantern(new Vector3(canopyLength * 0.30f, 1.83f, -0.77f), darkTimber);
            else
                NanjingBeam("Sculling oar", new Vector3(length * 0.36f, 0.76f, 0.09f),
                    new Vector3(length * 1.03f, 0.14f, -beam * 0.63f), 0.032f, tile);

            Vector3 Canopy(int i, float x)
            {
                float t = i / 14f;
                return new Vector3(x, 1.55f + 0.68f * Mathf.Sin(t * Mathf.PI),
                    Mathf.Lerp(-beam * 0.93f, beam * 0.93f, t));
            }
        }
    }
}
