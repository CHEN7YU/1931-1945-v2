using UnityEngine;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private void BuildNanjingLandscape(Material earth)
        {
            var south = new NanjingSurface(320);
            var north = new NanjingSurface(320);
            for (int i = 0; i < 80; i++)
            {
                float a = Mathf.Lerp(ShoreX + 3, MaxX, i / 80f);
                float b = Mathf.Lerp(ShoreX + 3, MaxX, (i + 1) / 80f);
                Bank(south, a, b, 1);
                Bank(north, a, b, -1);
            }
            NanjingMesh("Qinhuai south masonry revetment", south, brick, false);
            NanjingMesh("Qinhuai north masonry revetment", north, brick, false);

            var near = new[] { -174f, -154f, -136f, -117f, -91f, -76f, -59f, -45f, -35f, -12f, -5f,
                16f, 22f, 45f, 53f, 71f, 86f, 103f, 127f, 155f, 168f, 189f, 207f };
            foreach (float x in near)
            {
                int n = (int)x + 200;
                float z = QinhuaiZ(x);
                Willow(new Vector3(x, 0, z + 14.3f + NanjingValue(n, 5) * 0.6f),
                    0.69f + NanjingValue(n, 1) * 0.57f, n);
                if (Mathf.Abs(x - BridgeX) > 10 && n % 3 != 0)
                    Willow(new Vector3(x + 2.4f, 0, z - 14.45f), 0.67f + NanjingValue(n, 2) * 0.59f, n + 4);
            }
            var reedbed = new NanjingSurface(4200);
            for (int i = 0; i < 185; i++)
            {
                float x = Mathf.Lerp(ShoreX + 1, MaxX, NanjingValue(i, 8));
                if (Mathf.Abs(x - BridgeX) < 6.7f) continue;
                float side = i % 2 == 0 ? 1f : -1f;
                float z = QinhuaiZ(x) + side * (13.05f + NanjingValue(i, 4) * 1.03f);
                AddReeds(reedbed, new Vector3(x, 0, z), 0.34f + NanjingValue(i, 7) * 0.52f, i);
            }
            for (int i = 0; i < 84; i++)
            {
                float z = Mathf.Lerp(MinZ + 0.5f, MaxZ - 0.5f, NanjingValue(i, 23));
                if (Mathf.Abs(z - DockZ) < 12f || Mathf.Abs(z - QinhuaiZ(ShoreX)) < 14f) continue;
                AddReeds(reedbed, new Vector3(ShoreX + 0.2f + NanjingValue(i, 41), 0, z),
                    0.35f + NanjingValue(i, 29) * 0.63f, i + 290);
            }
            NanjingMesh("Irregular stands of river reeds", reedbed, reed, false);
            var outskirts = new NanjingSurface(16);
            float northEdge = MinZ - NanjingVistaPadding, southEdge = MaxZ + NanjingVistaPadding;
            float eastEdge = MaxX + NanjingVistaPadding, riverZ = QinhuaiZ(MaxX);
            Ground(ShoreX, northEdge, MinZ, MaxX, northEdge, MinZ);
            Ground(ShoreX, MaxZ, southEdge, MaxX, MaxZ, southEdge);
            Ground(MaxX, northEdge, riverZ - QinhuaiHalfWidth, eastEdge, northEdge, riverZ - OuterQinhuaiHalfWidth);
            Ground(MaxX, riverZ + QinhuaiHalfWidth, southEdge, eastEdge, riverZ + OuterQinhuaiHalfWidth, southEdge);
            NanjingMesh("Continuous land behind the navigable map", outskirts, earth, false);
            VistaRidge(new Vector3(-461f, -0.5f, -8f), Quaternion.Euler(0, 90, 0), 960, 49, 62, 16);
            VistaRidge(new Vector3(-551f, 5f, -73f), Quaternion.Euler(0, 94, 0), 1010, 61, 110, 30);
            VistaRidge(new Vector3(26, -0.7f, -198), Quaternion.identity, 550, 32, 63, 23);
            VistaRidge(new Vector3(258, -0.7f, 18), Quaternion.Euler(0, -90, 0), 405, 38, 63, 9);
            VistaRidge(new Vector3(16, -0.7f, 177), Quaternion.Euler(0, 180, 0), 550, 22, 52, 33);

            void Ground(float x, float northZ, float southZ, float ex, float eastNorthZ, float eastSouthZ)
            {
                outskirts.Quad(new Vector3(x, 0, northZ), new Vector3(x, 0, southZ),
                    new Vector3(ex, 0, eastSouthZ), new Vector3(ex, 0, eastNorthZ), tiles[earth]);
            }

            void Bank(NanjingSurface surface, float a, float b, float side)
            {
                Vector3 p = new Vector3(a, 0.014f, QinhuaiZ(a) + side * QinhuaiHalfWidth);
                Vector3 q = new Vector3(b, 0.014f, QinhuaiZ(b) + side * QinhuaiHalfWidth);
                var drop = new Vector3(0, -0.54f, -side * 0.24f);
                if (side > 0) surface.Quad(p, q, q + drop, p + drop, 1.5f);
                else surface.Quad(q, p, p + drop, q + drop, 1.5f);
            }
        }

        private void VistaRidge(Vector3 center, Quaternion heading, float length, float height, float depth, int seed)
        {
            var ridge = new NanjingSurface(1200);
            Vector3 P(int column, int row)
            {
                float t = column / 56f, d = row / 5f;
                float profile = Mathf.PerlinNoise(t * 5.2f + seed, 0.83f) * 0.75f +
                    Mathf.PerlinNoise(t * 14.9f + 5.91f, seed + 0.5f) * 0.25f;
                float shoulder = Mathf.SmoothStep(0f, 1f, 8f * Mathf.Min(t, 1f - t));
                float y = height * (0.18f + profile) * Mathf.Sin(Mathf.PI * d) * shoulder;
                return center + heading * new Vector3((t - 0.5f) * length, y, -d * depth);
            }
            for (int x = 0; x < 56; x++)
                for (int row = 0; row < 5; row++)
                    ridge.Quad(P(x, row), P(x + 1, row), P(x + 1, row + 1), P(x, row + 1), 8);
            Material hillside = Solid("Hazy wooded ridgeline " + seed, new Color(0.35f, 0.43f, 0.40f), 0, 0.12f);
            NanjingMesh("Layered distant landscape", ridge, hillside, false);
        }

        private void Willow(Vector3 p, float scale, int seed)
        {
            Vector3 fork = p + new Vector3(0.66f, 2.79f, 0.25f) * scale;
            Vector3 knot = Vector3.Lerp(p, fork, 0.45f) + Vector3.left * scale * 0.22f;
            NanjingBeam("Willow flared trunk", p - Vector3.up * 0.12f, knot, 0.22f * scale, darkTimber);
            NanjingBeam("Willow crooked trunk", knot, fork, 0.15f * scale, darkTimber);
            var foliage = new[] { new NanjingSurface(1200), new NanjingSurface(1200), new NanjingSurface(1000) };
            for (int b = 0; b < 8; b++)
            {
                float a = b * 2.399963f + seed;
                var r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 elbow = fork + (r * (0.71f + NanjingValue(b + seed, 11) * 0.8f) + Vector3.up * (0.8f + NanjingValue(b, seed) * 1.62f)) * scale;
                Vector3 tip = elbow + (r * 0.72f + Vector3.up * 0.18f) * scale;
                NanjingBeam("Willow curving limb", fork, elbow, 0.09f * scale, darkTimber);
                NanjingBeam("Willow fine branch", elbow, tip, 0.052f * scale, darkTimber);
                for (int i = 0; i < 26; i++)
                {
                    int n = seed * 23 + b * 67 + i;
                    float angle = NanjingValue(n, 3) * Mathf.PI * 2;
                    Vector3 drift = new Vector3(Mathf.Cos(angle), (NanjingValue(n, 5) - 0.57f) * 0.78f, Mathf.Sin(angle));
                    Vector3 top = Vector3.Lerp(elbow, tip, NanjingValue(n, 4)) + drift * (0.10f + NanjingValue(n, 8) * 0.91f) * scale;
                    float length = (0.54f + NanjingValue(n, 7) * 1.59f) * scale;
                    Vector3 bottom = top - Vector3.up * length + drift * (0.27f * scale);
                    Vector3 cross = Vector3.Cross(drift, Vector3.up) * length * 0.29f;
                    foliage[n % foliage.Length].Card(top - cross, bottom - cross, bottom + cross, top + cross);
                    if ((i & 1) == 0)
                    {
                        cross = Vector3.Cross(Vector3.up, cross) * 0.86f;
                        foliage[(n + 1) % foliage.Length].Card(top - cross, bottom - cross, bottom + cross, top + cross);
                    }
                }
            }
            for (int i = 0; i < foliage.Length; i++)
                NanjingMesh("Hanging willow foliage", foliage[i], leafColors[i], false);
        }

        private Material[] WillowMaterials()
        {
            Shader shader = Resources.Load<Shader>("NanjingWillow");
            if (shader == null || !shader.isSupported)
                throw new System.InvalidOperationException("The Nanjing foliage shader is missing or unsupported.");
            const int w = 96, h = 192;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = new Color32(143, 154, 107, 0);
            for (int vein = 0; vein < 13; vein++)
            {
                float at = vein * 0.064f + 0.10f;
                float side = vein % 2 == 0 ? -1 : 1;
                Vector2 a = new Vector2(0.50f + Mathf.Sin(at * 5.2f) * 0.075f, 1 - at);
                Vector2 b = a + new Vector2(side * (0.22f + NanjingValue(vein, 32) * 0.13f), -0.07f - 0.12f * NanjingValue(vein, 52));
                DrawBlade(a, b, 0.024f + 0.016f * NanjingValue(vein, 45), vein);
            }
            DrawBlade(new Vector2(0.52f, 0.99f), new Vector2(0.47f, 0.11f), 0.013f, 15);
            var atlas = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Slender willow leaves and midribs",
                wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            owned.Add(atlas);
            var tints = new[] { new Color(0.26f, 0.39f, 0.16f), new Color(0.37f, 0.44f, 0.20f), new Color(0.50f, 0.48f, 0.22f) };
            var materials = new Material[tints.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = new Material(shader) { name = "Willow leaf tints " + i };
                materials[i].SetTexture("_BaseMap", atlas);
                materials[i].SetColor("_BaseColor", tints[i]);
                owned.Add(materials[i]);
            }
            return materials;

            void DrawBlade(Vector2 a, Vector2 b, float width, int seed)
            {
                Vector2 axis = b - a;
                Vector2 across = new Vector2(-axis.y, axis.x).normalized;
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        Vector2 p = new Vector2((x + 0.5f) / w, (y + 0.5f) / h) - a;
                        float t = Vector2.Dot(p, axis) / axis.sqrMagnitude;
                        if (t <= 0 || t >= 1) continue;
                        float profile = Mathf.Sin(t * Mathf.PI);
                        float curve = profile * (seed % 2 == 0 ? 0.034f : -0.028f);
                        float r = Mathf.Abs(Vector2.Dot(p, across) - curve) / (width * profile);
                        if (r >= 1) continue;
                        var old = pixels[y * w + x];
                        byte alpha = (byte)Mathf.Min(255, (1 - r) * 670f);
                        if (alpha < old.a) continue;
                        byte value = (byte)Mathf.Clamp(149 + (r < 0.16f ? 65 : 28 * (1 - r)) +
                            12 * Mathf.Sin(t * 72 + r * 9), 0, 255);
                        pixels[y * w + x] = new Color32(value, value, (byte)(value * 0.83f), alpha);
                    }
            }
        }

        private static void AddReeds(NanjingSurface surface, Vector3 p, float height, int n)
        {
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.399963f + n;
                Vector3 r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 w = Vector3.Cross(r, Vector3.up) * 0.028f;
                Vector3 foot = p + r * NanjingValue(n, i + 18) * 0.25f;
                Vector3 knee = foot + Vector3.up * (height * (0.24f + NanjingValue(n + i, 5) * 0.32f)) + r * 0.08f;
                Vector3 tip = foot + Vector3.up * (height * (0.45f + NanjingValue(n + i, 17) * 0.55f)) + r * (height * 0.29f);
                surface.Quad(foot - w, knee - w, knee + w, foot + w, 1);
                surface.Quad(foot + w, knee + w, knee - w, foot - w, 1);
                surface.Quad(knee - w, tip, tip + w * 0.10f, knee + w, 1);
                surface.Quad(knee + w, tip + w * 0.10f, tip, knee - w, 1);
            }
        }

        private void Reeds(Vector3 p, float height, int seed)
        {
            var surface = new NanjingSurface(144);
            AddReeds(surface, p, height, seed);
            NanjingMesh("Tuft at masonry edge", surface, reed, false);
        }

        private void BuildNanjingFurrows(NanjingCityData.Field field)
        {
            var rows = new NanjingSurface(1000);
            var plants = new NanjingSurface(2200);
            int count = Mathf.Clamp(Mathf.FloorToInt(field.width / 0.84f), 3, 32);
            float z = field.z - field.depth * 0.47f;
            for (int i = 0; i < count; i++)
            {
                float x = field.x + (i / (float)(count - 1) - 0.5f) * field.width * 0.91f;
                float end = z + field.depth * (0.92f - 0.036f * NanjingValue(i, 25));
                Vector3 a = new Vector3(x, 0.104f, z), b = new Vector3(x, 0.104f, end);
                Vector3 r = new Vector3(0.24f, -0.086f, 0);
                Vector3 l = new Vector3(-0.25f, -0.086f, 0);
                rows.Quad(a + l, b + l, b, a, 1.4f);
                rows.Quad(a, b, b + r, a + r, 1.4f);
                for (int k = 0; k < 8; k++)
                    AddReeds(plants, new Vector3(x, 0.095f, Mathf.Lerp(z, end, (k + 0.65f) / 9f)),
                        0.14f + NanjingValue(i, k) * 0.26f, i * 17 + k);
            }
            NanjingMesh("Sown field ridges", rows, fieldSoil, false);
            NanjingMesh("Autumn field stubble", plants, reed, false);
        }
    }
}
