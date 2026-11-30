using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private Material streetPlaster;
        private Material streetWood;
        private Material streetRoof;
        private Material streetConcrete;

        public static float StreetHeight(float x, float z)
        {
            float noise = (Mathf.PerlinNoise(x * 0.27f + 32, z * 0.27f + 71) - 0.5f) * 0.09f;
            float rut = Mathf.Exp(-Mathf.Pow((x + 5.3f) * 2.2f, 2)) +
                Mathf.Exp(-Mathf.Pow((x + 2.7f) * 2.2f, 2));
            float street = Mathf.Clamp01((-x - 0.2f) * 2) * Mathf.Clamp01((x + 8.4f) * 2);
            float gutter = Mathf.Exp(-Mathf.Pow((x + 7.55f) * 4, 2));
            return (noise - rut * 0.045f - gutter * 0.09f) * street;
        }

        public void BuildStreet(Transform root)
        {
            geometry = root;
            streetPlaster = Weathered(Photo("StreetPlaster", 1.85f));
            streetWood = Photo("StreetTimber", 1.8f);
            streetRoof = Photo("StreetRoof", 2);
            streetConcrete = Photo("StreetConcrete", 2);
            brick.SetColor("_BaseColor", new Color(0.85f, 0.87f, 0.86f));
            brick = Weathered(brick);
            GroundSurface();
            BuildWarehouse();
            BuildNeighbours();
            RuinedWall(new Vector3(8.1f, 0, -2.5f), 5, 0.65f, 2.8f);
            RuinedWall(new Vector3(14.4f, 0, -2.5f), 4, 1.5f, 0.45f);
            StreetRubble();
            StreetWater();
            StreetSign("\u5c71\u6cb3\u5009\u5eab", new Vector3(5.25f, 4.0f, 0.74f), 2.9f, Quaternion.identity, streetWood);
            ScannedProp("Barrel", new Vector3(8.7f, 0, -2.9f), 13);
            ScannedProp("Crate", new Vector3(7.7f, 0, -2.8f), -12);
            ScannedProp("Crate", new Vector3(7.72f, 0.35f, -2.8f), -5);
            ScannedProp("Crate", new Vector3(8.7f, 0, -1.2f), 8);
            for (int i = 0; i < 12; i++)
                ScannedProp("Crate", new Vector3(2 + (i % 3) * 0.9f, 0.15f + (i / 6) * 0.35f, 9 + (i % 2) * 0.6f + (i / 3 % 2) * 3), Range(-8, 8));
            for (int i = 0; i < 155; i++)
            {
                bool front = i < 100;
                float x = front ? Range(7.7f, 17.5f) : Range(-0.9f, 0.4f);
                float z = front ? Range(-4.2f, 0.9f) : Range(1, 21);
                if (front && x > 12.8f && x < 14.3f) continue;
                Vector3 size = new Vector3(Range(0.12f, 0.26f), Range(0.05f, 0.095f), Range(0.08f, 0.14f));
                StreetBlock("Fallen brick fragment", new Vector3(x, StreetHeight(x, z) + size.y * 0.5f, z),
                    size, i % 5 == 0 ? streetPlaster : brick, false,
                    Quaternion.Euler(Range(-18, 18), Range(0, 180), Range(-12, 12)), 0.009f);
            }
            for (int i = 0; i < 5; i++)
                ScannedProp("Crate", new Vector3(-9.2f, 0.16f + (i % 2) * 0.35f, 7 + i * 0.5f), 6);
            TelegraphPole(new Vector3(-8.2f, 0, -6));
            TelegraphPole(new Vector3(-8.2f, 0, 16));
            TelegraphPole(new Vector3(-8.2f, 0, 37));
            for (int wire = 0; wire < 3; wire++)
            {
                Wire(new Vector3(-8.85f + wire * 0.62f, 6.65f, -6), new Vector3(-8.85f + wire * 0.62f, 6.65f, 16), 0.4f);
                Wire(new Vector3(-8.85f + wire * 0.62f, 6.65f, 16), new Vector3(-8.85f + wire * 0.62f, 6.65f, 37), 0.45f);
            }
            Combine(geometry);
            FinishStreetWater();
        }

        public void LightStreet(Light sun)
        {
            sun.transform.rotation = Quaternion.Euler(48, -28, 0);
            sun.color = new Color(0.95f, 0.96f, 1);
            sun.intensity = 0.7f;
            sun.shadowStrength = 0.5f;
            sun.shadowNormalBias = 0.12f;
            sun.shadowBias = 0.025f;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.53f, 0.57f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.37f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.17f);
            RenderSettings.fogDensity = 0.004f;
            RenderSettings.skybox = RequiredMaterial("ShanheStreetSky");
            foreach (ReflectionProbe probe in GetComponentsInChildren<ReflectionProbe>())
            {
                probe.transform.position = new Vector3(-2, 2, 7);
                probe.RenderProbe();
            }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            owned.Add(profile);
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0.15f;
            color.contrast.value = 3;
            color.saturation.value = -18;
            foreach (VolumeComponent component in profile.components) owned.Add(component);
            GetComponent<Volume>().sharedProfile = profile;
        }

        private void GroundSurface()
        {
            const int columns = 88;
            const int rows = 132;
            var vertices = new Vector3[(columns + 1) * (rows + 1)];
            var uv = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var triangles = new int[columns * rows * 6];
            for (int z = 0; z <= rows; z++)
                for (int x = 0; x <= columns; x++)
                {
                    float wx = -20 + x * 0.5f;
                    float wz = -18 + z * 0.5f;
                    int index = z * (columns + 1) + x;
                    vertices[index] = new Vector3(wx, StreetHeight(wx, wz), wz);
                    uv[index] = new Vector2(wx, wz);
                    float patch = Mathf.PerlinNoise(wx * 0.43f + 18, wz * 0.43f + 73);
                    float ruts = Mathf.Exp(-Mathf.Pow((wx + 5.3f) * 1.5f, 2)) +
                        Mathf.Exp(-Mathf.Pow((wx + 2.7f) * 1.5f, 2));
                    float lane = Mathf.Clamp01((-wx - 0.6f) * 2) * Mathf.Clamp01((wx + 8) * 2);
                    float mud = Mathf.Clamp01(0.25f + patch * 0.7f + ruts * 0.6f) * lane;
                    colors[index] = new Color(mud, StreetWetness(wx, wz), 0, 1);
                    if (x == columns || z == rows) continue;
                    int t = (z * columns + x) * 6;
                    triangles[t] = index; triangles[t + 1] = index + columns + 1; triangles[t + 2] = index + 1;
                    triangles[t + 3] = index + 1; triangles[t + 4] = index + columns + 1; triangles[t + 5] = index + columns + 2;
                }
            MeshObject("Uneven mud and paving", vertices, uv, triangles, RequiredMaterial("ShanheStreetGround"));
            GameObject terrain = geometry.GetChild(geometry.childCount - 1).gameObject;
            Mesh mesh = terrain.GetComponent<MeshFilter>().sharedMesh;
            mesh.colors = colors;
            terrain.AddComponent<MeshCollider>().sharedMesh = mesh;
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < 100; i++)
                {
                    float z = -16 + i * 0.6f;
                    float x = side == 0 ? -8.1f : -0.5f;
                    StreetBlock("Worn curb stone", new Vector3(x, 0.065f, z),
                        new Vector3(0.26f, 0.19f, 0.58f), streetPlaster, true, Quaternion.identity, 0.02f);
                }
        }

        private void BuildWarehouse()
        {
            StreetBlock("Warehouse interior floor", new Vector3(6, -0.08f, 11), new Vector3(12, 0.4f, 20), streetConcrete);
            for (int floor = 0; floor < 2; floor++)
            {
                float y = 0.12f + floor * 3.45f;
                for (int bay = 0; bay < 5; bay++)
                    StreetBay(new Vector3(0, y, 3 + bay * 4), Vector3.forward, 4, 3.45f, 1.95f, 0.85f, 1.88f, true);
                for (int bay = 0; bay < 3; bay++)
                    StreetBay(new Vector3(12, y, 4.3f + bay * 6), Vector3.forward, 6, 3.45f, 1.8f, 0.9f, 1.8f, true);
                if (floor == 0)
                {
                    StreetBay(new Vector3(1.5f, y, 1), Vector3.right, 3, 3.45f, 1.25f, 0.85f, 1.9f, true);
                    StreetBay(new Vector3(5.25f, y, 1), Vector3.right, 4.5f, 3.45f, 3.7f, 0, 3.1f, false);
                    StreetBlock("Loading entrance right wall", new Vector3(9.75f, 1.845f, 1), new Vector3(4.5f, 3.45f, 0.42f), brick);
                    PlasterPatch(new Vector3(8, 0.3f, 0.777f), Vector3.right, 3.8f, 2.8f, 0.3f);
                }
                else
                {
                    for (int bay = 0; bay < 2; bay++)
                        StreetBay(new Vector3(1.8f + bay * 3.6f, y, 1), Vector3.right, 3.6f, 3.45f, 1.8f, 0.75f, 1.95f, true);
                    BrokenPanel(new Vector3(7.2f, y, 1), 4.8f, 2.95f, 0.45f);
                }
            }
            StreetBlock("Rear warehouse wall", new Vector3(6, 3.5f, 21), new Vector3(12, 7, 0.42f), brick);
            Gable(0, 12, 6.94f, 9.02f, 21, brick);
            for (int i = 0; i < 6; i++)
            {
                float z = 1 + i * 4;
                StreetBlock("Brick buttress", new Vector3(-0.22f, 3.5f, z), new Vector3(0.48f, 7, 0.6f), brick);
                StreetBlock("Buttress foundation", new Vector3(-0.3f, 0.3f, z), new Vector3(0.62f, 0.6f, 0.76f), plaster);
                StreetBlock("Timber floor joist", new Vector3(6, 3.48f, z), new Vector3(11.8f, 0.22f, 0.19f), streetWood);
                StreetBlock("Roof tie beam", new Vector3(6, 6.75f, z), new Vector3(12.1f, 0.22f, 0.22f), streetWood);
                Beam(new Vector3(-0.4f, 6.72f, z), new Vector3(6, 9.02f, z), 0.17f);
                Beam(new Vector3(6, 9.02f, z), new Vector3(12.4f, 6.72f, z), 0.17f);
                Beam(new Vector3(2, 6.75f, z), new Vector3(6, 9.02f, z), 0.12f);
                Beam(new Vector3(10, 6.75f, z), new Vector3(6, 9.02f, z), 0.12f);
            }
            for (int i = 0; i < 4; i++)
                for (int side = 0; side < 2; side++)
                    StreetBlock("Interior timber support", new Vector3(3.9f + side * 4.2f, 1.8f, 5 + i * 4.5f),
                        new Vector3(0.23f, 3.35f, 0.23f), streetWood);
            for (int side = 0; side < 2; side++)
                StreetBlock("Longitudinal floor girder", new Vector3(3.9f + side * 4.2f, 3.32f, 12.85f),
                    new Vector3(0.24f, 0.28f, 16.3f), streetWood);
            for (int i = 0; i < 17; i++)
                StreetBlock("Upper storey floorboards", new Vector3(6, 3.59f, 5.1f + i * 0.91f),
                    new Vector3(11.7f, 0.09f, 0.895f), streetWood);
            RoofSheet(-0.45f, 6, 0.55f, 21.45f);
            RoofSheet(6, 12.45f, 7.7f, 21.45f);
            RoofSheet(6, 8.2f, 0.55f, 7.7f);
            StreetSheet("Front brick gable", new[] { new Vector3(0, 6.95f, 1), new Vector3(6, 9.02f, 1),
                new Vector3(0, 6.94f, 1), new Vector3(6, 6.94f, 1) },
                new[] { new Vector2(0, 6.95f) / 1.5f, new Vector2(6, 9.02f) / 1.5f,
                    new Vector2(0, 6.94f) / 1.5f, new Vector2(6, 6.94f) / 1.5f }, brick);
            StreetSheet("Front surviving gable", new[] { new Vector3(6, 9.02f, 1), new Vector3(8.2f, 8.23f, 1),
                new Vector3(6, 6.94f, 1), new Vector3(8.2f, 6.94f, 1) },
                new[] { new Vector2(6, 9.02f) / 1.5f, new Vector2(8.2f, 8.23f) / 1.5f,
                    new Vector2(6, 6.94f) / 1.5f, new Vector2(8.2f, 6.94f) / 1.5f }, brick);
            StreetBlock("Stone front lintel", new Vector3(5.25f, 3.36f, 0.96f), new Vector3(4.65f, 0.34f, 0.58f), streetConcrete);
            StreetBlock("Loading threshold", new Vector3(5.25f, 0.065f, 0.9f), new Vector3(3.8f, 0.13f, 0.65f), streetConcrete);
            OpenLoadingDoor(new Vector3(7.15f, 0.14f, 0.83f));
            PlasterPatch(new Vector3(-0.23f, 0.18f, 4), Vector3.forward, 2.6f, 0.7f, 0.5f);
            PlasterPatch(new Vector3(-0.23f, 0.12f, 12), Vector3.forward, 3.1f, 0.7f, 1.4f);
            for (int i = 0; i < 4; i++)
                PlasterPatch(new Vector3(-0.232f, 0.16f, 4.1f + i * 4), Vector3.forward,
                    1.7f, i % 2 == 0 ? 2.6f : 1.45f, i + 2.7f);
            for (int i = 0; i < 3; i++)
                Pipe(new Vector3(-0.37f, 0.15f, 2 + i * 8), new Vector3(-0.37f, 6.9f, 2 + i * 8), 0.045f, metal);
            Pipe(new Vector3(5.3f, 3.65f, 0.7f), new Vector3(5.3f, 3.65f, 0.2f), 0.035f, black);
            Cylinder("Loading door light shade", new Vector3(5.3f, 3.58f, 0.2f), 0.22f, 0.07f, metal);
        }

        private void StreetBay(Vector3 bottom, Vector3 along, float width, float height, float openingWidth,
            float sill, float openingHeight, bool window, Material wallMaterial = null)
        {
            Material wall = wallMaterial != null ? wallMaterial : brick;
            Vector3 normal = Vector3.Cross(along, Vector3.up);
            Quaternion rotation = Quaternion.LookRotation(normal);
            float pier = (width - openingWidth) * 0.5f;
            for (int side = -1; side <= 1; side += 2)
                StreetBlock("Masonry opening pier", bottom + along * side * (width + openingWidth) * 0.25f + Vector3.up * height * 0.5f,
                    new Vector3(pier, height, 0.42f), wall, true, rotation);
            if (sill > 0)
                StreetBlock("Wall below window", bottom + Vector3.up * sill * 0.5f, new Vector3(openingWidth, sill, 0.42f), wall, true, rotation);
            float head = height - sill - openingHeight;
            StreetBlock("Wall above opening", bottom + Vector3.up * (height - head * 0.5f),
                new Vector3(openingWidth, head, 0.42f), wall, true, rotation);
            if (!window) return;
            Vector3 center = bottom + Vector3.up * (sill + openingHeight * 0.5f);
            for (int side = -1; side <= 1; side += 2)
            {
                StreetBlock("Recessed timber jamb", center + along * side * (openingWidth * 0.5f - 0.035f),
                    new Vector3(0.07f, openingHeight, 0.13f), streetWood, true, rotation);
                StreetBlock("Window top and bottom rail", center + Vector3.up * side * (openingHeight * 0.5f - 0.035f),
                    new Vector3(openingWidth, 0.07f, 0.13f), streetWood, true, rotation);
            }
            for (int i = 1; i < 3; i++)
            {
                StreetBlock("Slender window mullion", center + along * ((i / 3f - 0.5f) * openingWidth),
                    new Vector3(0.035f, openingHeight, 0.08f), streetWood, false, rotation);
                StreetBlock("Slender window crossbar", center + Vector3.up * ((i / 3f - 0.5f) * openingHeight),
                    new Vector3(openingWidth, 0.035f, 0.08f), streetWood, false, rotation);
            }
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                {
                    if (random.NextDouble() > 0.35) continue;
                    Vector3 pane = center + along * ((column - 1) * openingWidth / 3) +
                        Vector3.up * ((row - 1) * openingHeight / 3);
                    StreetBlock("Surviving glass pane", pane, new Vector3(openingWidth / 3 - 0.05f,
                        openingHeight / 3 - 0.05f, 0.012f), glass, false, rotation, 0);
                }
            StreetBlock("Deep stone window sill", bottom + Vector3.up * (sill - 0.035f),
                new Vector3(openingWidth + 0.18f, 0.1f, 0.64f), plaster, true, rotation);
        }

        private void RoofSheet(float x0, float x1, float z0, float z1)
        {
            Func<float, float> height = x => 9.05f - Mathf.Abs(x - 6) * 0.36f;
            Vector3[] vertices = { new Vector3(x0, height(x0), z0), new Vector3(x0, height(x0), z1),
                new Vector3(x1, height(x1), z0), new Vector3(x1, height(x1), z1) };
            StreetSheet("Tile roof section", vertices, new[] { new Vector2(x0, z0) / 2, new Vector2(x0, z1) / 2,
                new Vector2(x1, z0) / 2, new Vector2(x1, z1) / 2 }, streetRoof);
            for (float z = z0; z < z1; z += 1.1f)
                Beam(new Vector3(x0, height(x0) - 0.1f, z), new Vector3(x1, height(x1) - 0.1f, z), 0.09f);
        }

        private void OpenLoadingDoor(Vector3 edge)
        {
            for (int i = 0; i < 10; i++)
                StreetBlock("Loading door individual plank", edge + new Vector3(0.095f + i * 0.19f, 1.48f, -0.12f),
                    new Vector3(0.182f, 2.96f - (i == 8 ? 0.14f : 0), 0.075f), streetWood);
            for (int i = 0; i < 3; i++)
                StreetBlock("Door timber brace", edge + new Vector3(0.95f, 0.35f + i * 1.1f, -0.19f),
                    new Vector3(1.88f, 0.14f, 0.1f), streetWood, false);
            Beam(edge + new Vector3(1.75f, 0.45f, -0.22f), edge + new Vector3(0.2f, 2.45f, -0.22f), 0.12f);
            StreetBlock("Sliding door iron rail", edge + new Vector3(-0.65f, 3.12f, -0.14f),
                new Vector3(5.4f, 0.055f, 0.055f), black, false);
        }

        private void Beam(Vector3 a, Vector3 b, float width)
        {
            StreetBlock("Structural timber beam", (a + b) * 0.5f, new Vector3(width, Vector3.Distance(a, b), width),
                streetWood, true, Quaternion.FromToRotation(Vector3.up, b - a), 0.006f);
        }

        private void BrokenPanel(Vector3 start, float length, float leftHeight, float rightHeight)
        {
            int count = Mathf.CeilToInt(length / 0.24f);
            float step = length / count;
            for (int i = 0; i < count; i++)
            {
                float h = Mathf.Max(0.17f, Mathf.Round((Mathf.Lerp(leftHeight, rightHeight, i / (float)(count - 1)) + Range(-0.17f, 0.17f)) / 0.085f) * 0.085f);
                StreetBlock("Jagged standing masonry", start + new Vector3((i + 0.5f) * step, h * 0.5f, 0),
                    new Vector3(step, h, 0.38f), brick);
                if (i % 3 == 0)
                    StreetBlock("Exposed loose coping brick", start + new Vector3((i + 0.5f) * step, h + 0.035f, 0),
                        new Vector3(0.22f, 0.07f, 0.35f), brick, false, Quaternion.Euler(0, Range(-12, 12), Range(-8, 8)));
            }
        }

        private void RuinedWall(Vector3 start, float length, float leftHeight, float rightHeight)
        {
            BrokenPanel(start, length, leftHeight, rightHeight);
            PlasterPatch(start + new Vector3(length * 0.12f, 0.14f, -0.201f), Vector3.right,
                length * 0.75f, Mathf.Min(leftHeight, rightHeight) * 0.7f, 0.2f);
        }

        private void PlasterPatch(Vector3 start, Vector3 along, float width, float height, float seed)
        {
            const int count = 14;
            var points = new Vector3[(count + 1) * 2];
            var uv = new Vector2[points.Length];
            var triangles = new int[count * 6];
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;
                float h = height * (0.25f + Mathf.PerlinNoise(t * 5 + seed, seed + 8) * 0.85f);
                points[i * 2] = start + along * t * width;
                points[i * 2 + 1] = points[i * 2] + Vector3.up * h;
                uv[i * 2] = new Vector2(t * width / 1.85f, 0);
                uv[i * 2 + 1] = new Vector2(t * width / 1.85f, h / 1.85f);
                if (i == count) continue;
                int a = i * 2;
                int k = i * 6;
                triangles[k] = a; triangles[k + 1] = a + 1; triangles[k + 2] = a + 2;
                triangles[k + 3] = a + 2; triangles[k + 4] = a + 1; triangles[k + 5] = a + 3;
            }
            if (along.z > 0.5f)
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int first = triangles[i];
                    triangles[i] = triangles[i + 2];
                    triangles[i + 2] = first;
                }
            MeshObject("Irregular worn plaster", points, uv, triangles, streetPlaster);
        }

        private void BuildNeighbours()
        {
            for (int i = 0; i < 6; i++)
            {
                float z = -8 + i * 8.7f;
                float h = i == 1 || i == 4 ? 4.2f : 6.94f;
                Material wall = i % 3 == 2 ? brick : StreetTint(streetPlaster, "Neighbour plaster " + i,
                    i % 2 == 0 ? new Color(0.76f, 0.73f, 0.64f) : new Color(0.63f, 0.7f, 0.68f));
                StreetBlock("Neighbour rear wall", new Vector3(-15, h * 0.5f, z), new Vector3(0.4f, h, 8.4f), wall);
                for (int bay = -1; bay <= 1; bay++)
                    StreetBay(new Vector3(-8.85f, 0.14f, z + bay * 2.8f), Vector3.forward, 2.8f, 3.4f, 1.3f,
                        bay == 0 ? 0 : 0.9f, bay == 0 ? 2.35f : 1.35f, bay != 0, wall);
                StreetBlock("Neighbour closed timber door", new Vector3(-8.85f, 1.32f, z), new Vector3(0.16f, 2.35f, 1.28f), streetWood);
                for (int end = -1; end <= 1; end += 2)
                {
                    StreetBlock("Neighbour return wall", new Vector3(-12, h * 0.5f, z + end * 4.2f),
                        new Vector3(6.5f, h, 0.35f), wall);
                    Gable(-15.25f, -8.75f, h, h + 1.1f, z + end * 4.2f, wall);
                }
                if (h > 5)
                    for (int bay = 0; bay < 2; bay++)
                        StreetBay(new Vector3(-8.85f, 3.54f, z - 2.1f + bay * 4.2f), Vector3.forward, 4.2f, h - 3.54f, 1.5f, 0.55f, 1.45f, true, wall);
                else
                    StreetBlock("Neighbour eaves wall", new Vector3(-8.85f, (3.54f + h) * 0.5f, z), new Vector3(0.42f, h - 3.54f, 8.4f), wall);
                NeighbourDetails(z, i, h, wall);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3[] roof = { new Vector3(-12, h + 1.1f, z - 4.5f), new Vector3(-12, h + 1.1f, z + 4.5f),
                        new Vector3(-12 + side * 3.7f, h, z - 4.5f), new Vector3(-12 + side * 3.7f, h, z + 4.5f) };
                    StreetSheet("Neighbour tiled roof", roof, new[] { Vector2.zero, new Vector2(0, 4.5f), new Vector2(1.85f, 0), new Vector2(1.85f, 4.5f) }, streetRoof);
                }
            }
            StreetEndBuilding();
            StreetBlock("Study east enclosure", new Vector3(21, 1.7f, 12), new Vector3(0.4f, 3.4f, 60), brick);
            StreetBlock("Study rear enclosure", new Vector3(6, 1.7f, 44), new Vector3(30, 3.4f, 0.4f), brick);
            StreetBlock("Study south enclosure", new Vector3(6, 1.5f, -16.7f), new Vector3(30, 3, 0.4f), brick);
        }

        private void Gable(float left, float right, float bottom, float top, float z, Material material)
        {
            Vector3 a = new Vector3(left, bottom, z);
            Vector3 b = new Vector3((left + right) * 0.5f, top, z);
            Vector3 c = new Vector3(right, bottom, z);
            Vector2 uvA = new Vector2(a.x, a.y) / tiles[material];
            Vector2 uvB = new Vector2(b.x, b.y) / tiles[material];
            Vector2 uvC = new Vector2(c.x, c.y) / tiles[material];
            MeshObject("Enclosed masonry gable", new[] { a, b, c, a, c, b },
                new[] { uvA, uvB, uvC, uvA, uvC, uvB }, new[] { 0, 1, 2, 3, 4, 5 }, material);
        }

        private void TelegraphPole(Vector3 foot)
        {
            StreetBlock("Timber telegraph pole", foot + Vector3.up * 3.4f, new Vector3(0.16f, 6.8f, 0.16f), streetWood);
            StreetBlock("Telegraph crossarm", foot + Vector3.up * 6.45f, new Vector3(1.8f, 0.12f, 0.14f), streetWood);
            for (int i = 0; i < 3; i++)
                Cylinder("Porcelain insulator", foot + new Vector3(-0.65f + i * 0.62f, 6.62f, 0), 0.055f, 0.16f, plaster);
        }

        private void StreetSheet(string name, Vector3[] front, Vector2[] frontUv, Material material)
        {
            var vertices = new Vector3[8];
            var uv = new Vector2[8];
            for (int i = 0; i < 8; i++) { vertices[i] = front[i % 4]; uv[i] = frontUv[i % 4]; }
            MeshObject(name, vertices, uv, new[] { 0, 1, 2, 2, 1, 3, 6, 5, 4, 7, 5, 6 }, material);
        }

        private void ScannedProp(string resource, Vector3 position, float yaw)
        {
            GameObject prefab = Resources.Load<GameObject>("StreetProps/" + resource);
            if (prefab == null) throw new InvalidOperationException("Missing scanned prop: " + resource + ". Run Prepare prototype.");
            GameObject instance = Instantiate(prefab, geometry);
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        private static Material RequiredMaterial(string resource)
        {
            Material material = Resources.Load<Material>(resource);
            if (material == null) throw new InvalidOperationException("Missing street material: " + resource);
            return material;
        }

        private void StreetBlock(string partName, Vector3 center, Vector3 size, Material material,
            bool collider = true, Quaternion? orientation = null, float bevel = 0.012f)
        {
            Quaternion rotation = orientation ?? Quaternion.identity;
            float radius = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.2f);
            Vector3 half = size * 0.5f;
            var vertices = new List<Vector3>(96);
            var normals = new List<Vector3>(96);
            var uv = new List<Vector2>(96);
            var triangles = new List<int>(324);
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = Vector3.zero; n[axis] = sign;
                    Vector3 u = axis == 0 ? Vector3.forward : Vector3.right;
                    Vector3 v = Vector3.Cross(n, u);
                    float hu = Vector3.Dot(new Vector3(Mathf.Abs(u.x), Mathf.Abs(u.y), Mathf.Abs(u.z)), half);
                    float hv = Vector3.Dot(new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)), half);
                    float[] a = { -hu, -hu + radius, hu - radius, hu };
                    float[] b = { -hv, -hv + radius, hv - radius, hv };
                    int first = vertices.Count;
                    for (int y = 0; y < 4; y++)
                        for (int x = 0; x < 4; x++)
                        {
                            Vector3 p = n * half[axis] + u * a[x] + v * b[y];
                            Vector3 inner = new Vector3(Mathf.Clamp(p.x, -half.x + radius, half.x - radius),
                                Mathf.Clamp(p.y, -half.y + radius, half.y - radius), Mathf.Clamp(p.z, -half.z + radius, half.z - radius));
                            Vector3 direction = radius > 0 ? (p - inner).normalized : n;
                            p = radius > 0 ? inner + direction * radius : p;
                            vertices.Add(p);
                            normals.Add(direction);
                            Vector3 world = center + rotation * p;
                            Vector3 worldNormal = rotation * n;
                            Vector2 coordinates = Mathf.Abs(worldNormal.y) > 0.5f ? new Vector2(world.x, world.z) :
                                Mathf.Abs(worldNormal.x) > 0.5f ? new Vector2(world.z, world.y) : new Vector2(world.x, world.y);
                            uv.Add(coordinates / tiles[material]);
                            if (x == 3 || y == 3) continue;
                            int i = first + y * 4 + x;
                            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 4);
                            triangles.Add(i + 1); triangles.Add(i + 5); triangles.Add(i + 4);
                        }
                }
            var mesh = new Mesh { name = partName };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            owned.Add(mesh);
            var part = new GameObject(partName);
            part.transform.SetParent(geometry, false);
            part.transform.localPosition = center;
            part.transform.localRotation = rotation;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider) part.AddComponent<BoxCollider>().size = size;
        }
    }
}
