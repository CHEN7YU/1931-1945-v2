using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private static readonly (Vector4 Area, float Level)[] streetWater =
        {
            (new Vector4(-5.3f, -3.2f, 0.65f, 2.15f), -0.027f),
            (new Vector4(-2.7f, 2.1f, 0.65f, 1.75f), -0.027f),
            (new Vector4(-5.3f, 9.3f, 0.6f, 1.8f), -0.027f),
            (new Vector4(-2.7f, 18, 0.6f, 2.2f), -0.027f),
            (new Vector4(-7.55f, -1.5f, 0.34f, 2.9f), -0.052f)
        };

        private Material Weathered(Material source)
        {
            var material = new Material(RequiredMaterial("ShanheStreetMasonry"));
            material.CopyPropertiesFromMaterial(source);
            material.name = "Weathered " + source.name;
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            owned.Add(material);
            tiles.Add(material, tiles[source]);
            return material;
        }

        private Material StreetTint(Material source, string name, Color tint)
        {
            var material = new Material(source) { name = name };
            material.SetColor("_BaseColor", tint);
            owned.Add(material);
            tiles.Add(material, tiles[source]);
            return material;
        }

        private static float StreetWetness(float x, float z)
        {
            float wet = 0;
            foreach (var patch in streetWater)
            {
                Vector4 a = patch.Area;
                float distance = new Vector2((x - a.x) / (a.z + 0.3f), (z - a.y) / (a.w + 0.3f)).magnitude;
                wet = Mathf.Max(wet, 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.65f, 1.25f, distance)));
            }
            return wet;
        }

        private void StreetWater()
        {
            foreach (var patch in streetWater)
            {
                Material water = RainwaterMaterial(patch.Area, patch.Level);
                var vertices = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                Vector4 a = patch.Area;
                float left = Mathf.Floor((a.x - a.z) * 2) * 0.5f;
                float bottom = Mathf.Floor((a.y - a.w) * 2) * 0.5f;
                for (float z = bottom; z < a.y + a.w; z += 0.5f)
                    for (float x = left; x < a.x + a.z; x += 0.5f)
                    {
                        Vector3 p00 = new Vector3(x, StreetHeight(x, z), z);
                        Vector3 p10 = new Vector3(x + 0.5f, StreetHeight(x + 0.5f, z), z);
                        Vector3 p01 = new Vector3(x, StreetHeight(x, z + 0.5f), z + 0.5f);
                        Vector3 p11 = new Vector3(x + 0.5f, StreetHeight(x + 0.5f, z + 0.5f), z + 0.5f);
                        AddTriangle(p00, p01, p10);
                        AddTriangle(p10, p01, p11);
                    }
                if (triangles.Count > 0)
                    MeshObject("Settled rainwater", vertices.ToArray(), uv.ToArray(), triangles.ToArray(), water);

                void AddTriangle(Vector3 p0, Vector3 p1, Vector3 p2)
                {
                    // Clip the actual terrain triangles at a level surface, not a floating ellipse.
                    var polygon = ClipStreetPolygon(new List<Vector3> { p0, p1, p2 }, p => patch.Level - p.y);
                    for (int side = 0; side < 20 && polygon.Count > 0; side++)
                    {
                        float angle = side * Mathf.PI * 2 / 20;
                        Vector2 normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        polygon = ClipStreetPolygon(polygon, p =>
                            1 - Vector2.Dot(new Vector2((p.x - a.x) / a.z, (p.z - a.y) / a.w), normal));
                    }
                    int first = vertices.Count;
                    foreach (Vector3 p in polygon)
                    {
                        vertices.Add(new Vector3(p.x, patch.Level + 0.002f, p.z));
                        uv.Add(new Vector2((p.x - a.x) / a.z, (p.z - a.y) / a.w) * 0.5f + Vector2.one * 0.5f);
                    }
                    for (int i = 1; i < polygon.Count - 1; i++)
                    {
                        triangles.Add(first);
                        triangles.Add(first + i);
                        triangles.Add(first + i + 1);
                    }
                }
            }
            for (int i = 0; i < 8; i++)
                StreetBlock("Gutter grate bar", new Vector3(-7.55f, -0.026f, -4.7f + i * 0.07f),
                    new Vector3(0.36f, 0.025f, 0.026f), black, false);
        }

        private Material RainwaterMaterial(Vector4 area, float level)
        {
            const int size = 128;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2 - 1;
                    float nz = (y + 0.5f) / size * 2 - 1;
                    float wx = area.x + nx * area.z;
                    float wz = area.y + nz * area.w;
                    float gx = Mathf.Floor(wx * 2) * 0.5f, gz = Mathf.Floor(wz * 2) * 0.5f;
                    float tx = (wx - gx) * 2, tz = (wz - gz) * 2;
                    float h00 = StreetHeight(gx, gz), h10 = StreetHeight(gx + 0.5f, gz);
                    float h01 = StreetHeight(gx, gz + 0.5f), h11 = StreetHeight(gx + 0.5f, gz + 0.5f);
                    float ground = tx + tz <= 1 ? h00 + (h10 - h00) * tx + (h01 - h00) * tz :
                        h11 + (h01 - h11) * (1 - tx) + (h10 - h11) * (1 - tz);
                    float depthFade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, 0.017f, level - ground));
                    float edgeFade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.02f, 0.76f, Mathf.Sqrt(nx * nx + nz * nz)));
                    pixels[y * size + x] = new Color(0.16f, 0.19f, 0.17f, depthFade * edgeFade * 0.56f);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Rainwater shoreline opacity", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            owned.Add(texture);
            var material = new Material(RequiredMaterial("ShanheStreetWater")) { name = "Depth-faded rainwater" };
            material.SetTexture("_BaseMap", texture);
            owned.Add(material);
            tiles.Add(material, 1);
            return material;
        }

        private void FinishStreetWater()
        {
            foreach (MeshRenderer renderer in geometry.GetComponentsInChildren<MeshRenderer>())
                if (renderer.sharedMaterial.HasProperty("_Surface") && renderer.sharedMaterial.GetFloat("_Surface") > 0.5f)
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static List<Vector3> ClipStreetPolygon(List<Vector3> polygon, Func<Vector3, float> distance)
        {
            var result = new List<Vector3>();
            if (polygon.Count == 0) return result;
            Vector3 previous = polygon[polygon.Count - 1];
            float before = distance(previous);
            foreach (Vector3 current in polygon)
            {
                float after = distance(current);
                if ((before >= 0) != (after >= 0))
                    result.Add(Vector3.Lerp(previous, current, before / (before - after)));
                if (after >= 0) result.Add(current);
                previous = current;
                before = after;
            }
            return result;
        }

        private void StreetRubble()
        {
            Material fill = Photo("StreetMud", 1.3f);
            Pile(new Vector3(10.3f, 0, -3.1f), new Vector2(1.25f, 1.25f), 0.56f);
            Pile(new Vector3(15.7f, 0, -3.1f), new Vector2(1.1f, 1.15f), 0.43f);
            Beam(new Vector3(9.3f, 0.08f, -2.1f), new Vector3(10.6f, 0.56f, -3.5f), 0.14f);
            Beam(new Vector3(15, 0.16f, -3.9f), new Vector3(16.4f, 0.43f, -2.6f), 0.12f);

            void Pile(Vector3 center, Vector2 radius, float height)
            {
                const int sides = 18;
                var vertices = new Vector3[1 + sides * 2];
                var uv = new Vector2[vertices.Length];
                var triangles = new int[sides * 9];
                vertices[0] = center + new Vector3(0.12f, height, -0.08f);
                uv[0] = new Vector2(vertices[0].x, vertices[0].z) / 1.3f;
                for (int ring = 0; ring < 2; ring++)
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = i * Mathf.PI * 2 / sides;
                        float r = (ring == 0 ? 0.55f : 1) * Range(0.86f, 1.08f);
                        int index = 1 + ring * sides + i;
                        vertices[index] = center + new Vector3(Mathf.Cos(angle) * radius.x * r,
                            ring == 0 ? height * Range(0.47f, 0.72f) : 0.004f, Mathf.Sin(angle) * radius.y * r);
                        uv[index] = new Vector2(vertices[index].x, vertices[index].z) / 1.3f;
                        if (ring != 0) continue;
                        int next = (i + 1) % sides;
                        int t = i * 9;
                        triangles[t] = 0; triangles[t + 1] = 1 + next; triangles[t + 2] = 1 + i;
                        triangles[t + 3] = 1 + i; triangles[t + 4] = 1 + next; triangles[t + 5] = 1 + sides + i;
                        triangles[t + 6] = 1 + sides + i; triangles[t + 7] = 1 + next; triangles[t + 8] = 1 + sides + next;
                    }
                MeshObject("Collapsed masonry heap", vertices, uv, triangles, fill);
                GameObject heap = geometry.GetChild(geometry.childCount - 1).gameObject;
                heap.AddComponent<MeshCollider>().sharedMesh = heap.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < 100; i++)
                {
                    float angle = Range(0, Mathf.PI * 2);
                    float r = Mathf.Sqrt(Range(0, 1)) * 0.94f;
                    float x = center.x + Mathf.Cos(angle) * radius.x * r;
                    float z = center.z + Mathf.Sin(angle) * radius.y * r;
                    float y = 0;
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                        float denominator = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                        float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / denominator;
                        float v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / denominator;
                        if (u < 0 || v < 0 || u + v > 1) continue;
                        y = u * a.y + v * b.y + (1 - u - v) * c.y;
                        break;
                    }
                    Vector3 size = new Vector3(Range(0.14f, 0.33f), Range(0.055f, 0.11f), Range(0.09f, 0.18f));
                    StreetBlock("Heaped broken masonry", new Vector3(x, y + size.y * 0.28f, z), size,
                        i % 4 == 0 ? streetPlaster : brick, false,
                        Quaternion.Euler(Range(-26, 26), Range(0, 180), Range(-20, 20)), 0.008f);
                }
            }
        }

        private void NeighbourDetails(float z, int index, float height, Material wall)
        {
            StreetBlock("Shop stone plinth", new Vector3(-8.59f, 0.24f, z),
                new Vector3(0.15f, 0.35f, 8.4f), streetConcrete);
            StreetBlock("Projecting shop cornice", new Vector3(-8.62f, height - 0.08f, z),
                new Vector3(0.5f, 0.18f, 8.7f), streetConcrete);
            for (int end = -1; end <= 1; end += 2)
                StreetBlock("Painted corner pier", new Vector3(-8.6f, height * 0.5f, z + end * 4.06f),
                    new Vector3(0.2f, height, 0.24f), wall);
            if (height > 5)
                StreetBlock("Shop storey string course", new Vector3(-8.61f, 3.52f, z),
                    new Vector3(0.2f, 0.13f, 8.4f), streetConcrete);
            if (index < 3)
            {
                string[] names = { "\u6c38\u660c\u7c73\u884c", "\u4e94\u91d1\u4fee\u7406", "\u5357\u5317\u96dc\u8ca8" };
                StreetSign(names[index], new Vector3(-8.54f, 3.08f, z), 2.4f,
                    Quaternion.Euler(0, -90, 0), streetWood);
            }
            if (index % 3 != 2)
            {
                float depth = index % 2 == 0 ? 0.85f : 0.65f;
                StreetSheet("Sloping shop canvas canopy", new[]
                {
                    new Vector3(-8.55f, 2.68f, z - 1.06f), new Vector3(-8.55f, 2.68f, z + 1.06f),
                    new Vector3(-8.55f + depth, 2.42f, z - 1.06f), new Vector3(-8.55f + depth, 2.42f, z + 1.06f)
                }, new[] { Vector2.zero, Vector2.right * 2.12f, Vector2.up * depth, new Vector2(2.12f, depth) }, canvas);
                for (int end = -1; end <= 1; end += 2)
                    Beam(new Vector3(-8.55f, 2.04f, z + end),
                        new Vector3(-8.55f + depth, 2.4f, z + end), 0.055f);
            }
            Material shutter = StreetTint(streetWood, "Faded shop shutter " + index,
                index % 2 == 0 ? new Color(0.44f, 0.51f, 0.46f) : new Color(0.64f, 0.59f, 0.48f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 hinge = new Vector3(-8.58f, 1.72f, z + 2.8f + side * 0.68f);
                Quaternion rotation = Quaternion.Euler(0, side < 0 ? 38 : -27, 0);
                Vector3 along = rotation * Vector3.forward * -side;
                for (int slat = 0; slat < 10; slat++)
                    StreetBlock("Weathered shutter slat", hinge + along * 0.25f + Vector3.up * (-0.59f + slat * 0.13f),
                        new Vector3(0.045f, 0.113f, 0.5f), shutter, false, rotation);
                for (int edge = -1; edge <= 1; edge += 2)
                    StreetBlock("Shutter vertical stile", hinge + along * (0.25f + edge * 0.235f),
                        new Vector3(0.065f, 1.3f, 0.045f), shutter, false, rotation);
            }
        }

        private void StreetEndBuilding()
        {
            Material wall = StreetTint(streetPlaster, "Distant faded ochre plaster", new Color(0.76f, 0.7f, 0.57f));
            for (int floor = 0; floor < 2; floor++)
                for (int bay = 0; bay < 3; bay++)
                {
                    bool window = floor != 0 || bay != 1;
                    StreetBay(new Vector3(-7.3333f + bay * 3.3333f, 0.14f + floor * 3.4f, 39.5f),
                        Vector3.right, 3.3333f, 3.4f, window ? 1.4f : 1.6f,
                        window ? 0.8f : 0, window ? 1.65f : 2.45f, window, wall);
                }
            StreetBlock("Distant closed loading door", new Vector3(-4, 1.365f, 39.5f),
                new Vector3(1.57f, 2.45f, 0.13f), streetWood);
            StreetBlock("Distant rear wall", new Vector3(-4, 3.47f, 46.5f), new Vector3(10, 6.94f, 0.4f), wall);
            for (int side = -1; side <= 1; side += 2)
                StreetBlock("Distant building return", new Vector3(-4 + side * 5, 3.47f, 43),
                    new Vector3(0.4f, 6.94f, 7), wall);
            Gable(-9, 1, 6.94f, 8.8f, 39.5f, wall);
            Gable(-9, 1, 6.94f, 8.8f, 46.5f, wall);
            for (int side = -1; side <= 1; side += 2)
                StreetSheet("Distant tiled roof", new[]
                {
                    new Vector3(-4, 8.8f, 39.2f), new Vector3(-4, 8.8f, 46.8f),
                    new Vector3(-4 + side * 5.3f, 6.94f, 39.2f), new Vector3(-4 + side * 5.3f, 6.94f, 46.8f)
                }, new[] { Vector2.zero, new Vector2(0, 3.8f), new Vector2(2.65f, 0), new Vector2(2.65f, 3.8f) }, streetRoof);
            StreetBlock("Distant facade cornice", new Vector3(-4, 6.9f, 39.38f), new Vector3(10.3f, 0.18f, 0.45f), streetConcrete);
            StreetBlock("Distant chimney", new Vector3(-7, 8.25f, 44.6f), new Vector3(0.6f, 2, 0.65f), brick);
        }

        private void StreetSign(string content, Vector3 center, float width, Quaternion rotation, Material board,
            Color? lettering = null)
        {
            StreetBlock("Merchant sign board", center, new Vector3(width, 0.56f, 0.085f), board, false, rotation);
            var sign = new GameObject("Merchant lettering");
            sign.transform.SetParent(geometry, false);
            sign.transform.localPosition = center + rotation * Vector3.back * 0.049f;
            sign.transform.localRotation = rotation;
            if (signFont == null)
            {
                signFont = Resources.Load<Font>("Fonts/NotoSerifCJKtc-Regular");
                if (signFont == null) throw new InvalidOperationException("The bundled OFL sign font is missing.");
                signMaterial = new Material(RequiredMaterial("ShanheWorldText"));
                owned.Add(signMaterial);
                Font.textureRebuilt += RefreshSignAtlas;
            }
            var text = sign.AddComponent<TextMesh>();
            text.font = signFont;
            text.fontSize = 64;
            text.characterSize = 0.048f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.text = content;
            text.color = lettering ?? new Color(0.27f, 0.25f, 0.19f);
            text.GetComponent<Renderer>().sharedMaterial = signMaterial;
            signFont.RequestCharactersInTexture(content, text.fontSize, FontStyle.Normal);
            RefreshSignAtlas(signFont);
        }
    }
}
