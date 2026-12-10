using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shanhe.Editor
{
    internal sealed class NraUniformMesh
    {
        private readonly Transform root;
        private readonly Transform[] bones;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<BoneWeight> weights = new List<BoneWeight>();
        private readonly List<int> triangles = new List<int>();
        private const int Sides = 48;
        private const float CuffBack = 0.055f;
        private static readonly float[] Heights = { 0.79f, 0.805f, 0.85f, 0.9f, 0.96f, 1.02f, 1.07f,
            1.12f, 1.18f, 1.24f, 1.3f, 1.36f, 1.41f, 1.45f, 1.49f, 1.515f };
        private static readonly float[] Widths = { 0.205f, 0.208f, 0.203f, 0.197f, 0.187f, 0.179f, 0.178f,
            0.184f, 0.197f, 0.216f, 0.23f, 0.238f, 0.235f, 0.225f, 0.145f, 0.077f };
        private static readonly float[] Depths = { 0.125f, 0.126f, 0.127f, 0.13f, 0.127f, 0.12f, 0.115f,
            0.122f, 0.137f, 0.144f, 0.147f, 0.138f, 0.119f, 0.099f, 0.078f, 0.068f };
        private static readonly float[] HelmetY = { 1.819f, 1.813f, 1.799f, 1.779f, 1.755f, 1.729f, 1.703f, 1.681f, 1.664f, 1.66f };
        private static readonly float[] HelmetX = { 0.001f, 0.038f, 0.068f, 0.087f, 0.096f, 0.1f, 0.101f, 0.102f, 0.107f, 0.115f };
        private static readonly float[] HelmetZ = { 0.002f, 0.048f, 0.083f, 0.105f, 0.118f, 0.123f, 0.123f, 0.124f, 0.135f, 0.143f };

        internal NraUniformMesh(Transform root, Transform[] bones)
        {
            this.root = root;
            this.bones = bones;
        }

        internal Vector3 Bone(string name) => root.InverseTransformPoint(bones[Index(name)].position);

        private int Index(string name)
        {
            int index = Array.FindIndex(bones, b => b.name.EndsWith(" " + name));
            if (index < 0) throw new InvalidOperationException("Missing garment binding bone: " + name);
            return index;
        }

        private BoneWeight Weight(string a, string b, float t)
        {
            return new BoneWeight { boneIndex0 = Index(a), boneIndex1 = Index(b),
                weight0 = 1 - Mathf.Clamp01(t), weight1 = Mathf.Clamp01(t) };
        }

        private BoneWeight TorsoWeight(float y)
        {
            if (y < 1.02f) return Weight("Pelvis", "Spine", Mathf.InverseLerp(0.88f, 1.02f, y));
            if (y < 1.17f) return Weight("Spine", "Spine1", Mathf.InverseLerp(1.02f, 1.17f, y));
            return Weight("Spine1", "Spine2", Mathf.InverseLerp(1.17f, 1.34f, y));
        }

        private void Vertex(Vector3 p, Vector2 texcoord, BoneWeight weight)
        {
            vertices.Add(p);
            uv.Add(texcoord);
            weights.Add(weight);
        }

        private void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(c); triangles.Add(b);
            triangles.Add(b); triangles.Add(c); triangles.Add(d);
        }

        internal void Tunic()
        {
            int first = vertices.Count;
            for (int row = 0; row <= 96; row++)
            {
                float y = Mathf.Lerp(Heights[0], Heights[Heights.Length - 1], row / 96f);
                Profile(y, out float width, out float depth);
                for (int side = 0; side <= Sides; side++)
                {
                    float angle = side * Mathf.PI * 2 / Sides;
                    float fold = Fold(angle, y);
                    float x = Mathf.Sin(angle) * (width + fold);
                    float z = Mathf.Cos(angle) * (depth + fold) - 0.012f;
                    Vertex(new Vector3(x, y, z), new Vector2(side / (float)Sides, y * 1.2f), TorsoWeight(y));
                    if (row > 0 && side < Sides)
                    {
                        int a = first + (row - 1) * (Sides + 1) + side;
                        Quad(a + 1, a, a + Sides + 2, a + Sides + 1);
                    }
                }
            }
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 shoulder = Bone(side + " UpperArm");
                Vector3 elbow = Bone(side + " Forearm");
                Vector3 wrist = Bone(side + " Hand");
                Sleeve(shoulder, elbow, wrist, side);
            }
        }

        private void Sleeve(Vector3 shoulder, Vector3 elbow, Vector3 wrist, string side)
        {
            shoulder.x -= Mathf.Sign(shoulder.x) * 0.035f;
            Vector3 sleeveEnd = wrist - (wrist - elbow).normalized * (CuffBack - 0.003f);
            int first = vertices.Count;
            for (int row = 0; row <= 40; row++)
            {
                float t = row / 40f;
                Vector3 center = t < 0.52f ? Vector3.Lerp(shoulder, elbow, t / 0.52f) :
                    Vector3.Lerp(elbow, sleeveEnd, (t - 0.52f) / 0.48f);
                Vector3 along = (t < 0.52f ? elbow - shoulder : wrist - elbow).normalized;
                Vector3 across = Vector3.Cross(along, Vector3.forward).normalized;
                Vector3 front = Vector3.Cross(across, along).normalized;
                float radius = Mathf.Lerp(0.069f, 0.038f, t);
                radius *= Mathf.Lerp(0.65f, 1, Mathf.SmoothStep(0, 1, t / 0.15f));
                radius += 0.004f * Mathf.Exp(-Mathf.Pow((t - 0.42f) / 0.25f, 2));
                float elbowFold = Mathf.Exp(-Mathf.Pow((t - 0.56f) / 0.22f, 2));
                float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.36f, 0.68f, t));
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col * Mathf.PI * 2 / Sides;
                    float crease = Mathf.Sin(a * 7 + t * 38) * 0.0015f +
                        Mathf.Sin(t * 48 + Mathf.Sin(a) * 2.4f) * 0.005f * elbowFold *
                        (0.35f + 0.65f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(a)), 2));
                    BoneWeight binding = Weight(side + " UpperArm", side + " Forearm", blend);
                    if (t < 0.2f) binding = Weight("Spine2", side + " UpperArm", Mathf.SmoothStep(0, 1, t / 0.2f));
                    Vertex(center + (across * Mathf.Cos(a) + front * Mathf.Sin(a)) * (radius + crease),
                        new Vector2(col / (float)Sides * 0.6f, t),
                        binding);
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p, p + 1, p + Sides + 1, p + Sides + 2);
                    }
                }
            }
        }

        internal void Trousers()
        {
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 hip = Bone(side + " Thigh");
                Vector3 knee = Bone(side + " Calf");
                Vector3 ankle = Bone(side + " Foot");
                Vector3 cuff = Vector3.Lerp(ankle, knee, Mathf.InverseLerp(ankle.y, knee.y, 0.44f));
                int first = vertices.Count;
                for (int row = 0; row <= 22; row++)
                {
                    float t = row / 22f;
                    Vector3 center = t < 0.58f ? Vector3.Lerp(hip + Vector3.up * 0.08f, knee, t / 0.58f) :
                        Vector3.Lerp(knee, cuff, (t - 0.58f) / 0.42f);
                    float width = Mathf.Lerp(0.115f, 0.058f, t);
                    float depth = Mathf.Lerp(0.133f, 0.055f, t);
                    float wave = Mathf.Sin(t * 57) * 0.004f * Mathf.Sin(t * Mathf.PI);
                    BoneWeight binding = t < 0.25f ?
                        Weight("Pelvis", side + " Thigh", Mathf.SmoothStep(0, 1, t / 0.25f)) :
                        Weight(side + " Thigh", side + " Calf", Mathf.InverseLerp(0.44f, 0.69f, t));
                    for (int col = 0; col <= Sides; col++)
                    {
                        float angle = col * Mathf.PI * 2 / Sides;
                        float fold = Mathf.Cos(angle * 7 + t * 25) * 0.004f;
                        Vertex(center + new Vector3(Mathf.Sin(angle) * (width + wave + fold), 0,
                            Mathf.Cos(angle) * (depth + wave + fold)),
                            new Vector2(col / (float)Sides * 0.7f, center.y * 1.7f),
                            binding);
                        if (row > 0 && col < Sides)
                        {
                            int p = first + (row - 1) * (Sides + 1) + col;
                            Quad(p, p + 1, p + Sides + 1, p + Sides + 2);
                        }
                    }
                }
            }
        }

        internal void Puttees()
        {
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 ankle = Bone(side + " Foot");
                Vector3 knee = Bone(side + " Calf");
                int first = vertices.Count;
                for (int row = 0; row <= 36; row++)
                {
                    float t = row / 36f;
                    float y = Mathf.Lerp(0.09f, 0.455f, t);
                    Vector3 center = Vector3.Lerp(ankle, knee, Mathf.InverseLerp(ankle.y, knee.y, y));
                    center.y = y;
                    float radius = Mathf.Lerp(0.05f, 0.066f, Mathf.Sin(t * Mathf.PI * 0.65f));
                    for (int col = 0; col <= Sides; col++)
                    {
                        float u = col / (float)Sides;
                        float a = u * Mathf.PI * 2;
                        float ridge = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((t * 10 - u) * Mathf.PI * 2), 8) * 0.002f;
                        Vertex(center + new Vector3(Mathf.Sin(a) * (radius + ridge), 0, Mathf.Cos(a) * (radius + ridge)),
                            new Vector2(u, t * 1.5f), Weight(side + " Foot", side + " Calf", Mathf.InverseLerp(0.1f, 0.22f, y)));
                        if (row > 0 && col < Sides)
                        {
                            int p = first + (row - 1) * (Sides + 1) + col;
                            Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                        }
                    }
                }
            }
        }

        internal void Shoes(bool sole)
        {
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 ankle = Bone(side + " Foot");
                Vector3 forward = Bone(side + " Toe0") - ankle;
                forward.y = 0; forward.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                int first = vertices.Count;
                for (int row = 0; row <= 16; row++)
                {
                    float t = row / 16f;
                    float z = Mathf.Lerp(-0.085f, 0.205f, t);
                    float width = Mathf.Sin(Mathf.Lerp(0.18f, Mathf.PI - 0.1f, t)) * 0.052f + 0.007f;
                    float top = Mathf.Lerp(0.09f, 0.045f, Mathf.SmoothStep(0, 1, t));
                    for (int col = 0; col <= Sides; col++)
                    {
                        float a = col * Mathf.PI * 2 / Sides;
                        float height = sole ? 0.012f : top * 0.5f;
                        Vector3 p = ankle + forward * z + right * Mathf.Sin(a) * width;
                        p.y = (sole ? 0.014f : 0.025f + height) + Mathf.Cos(a) * height;
                        Vertex(p, new Vector2(col / (float)Sides, t), Weight(side + " Foot", side + " Foot", 0));
                        if (row > 0 && col < Sides)
                        {
                            int p0 = first + (row - 1) * (Sides + 1) + col;
                            Quad(p0, p0 + 1, p0 + Sides + 1, p0 + Sides + 2);
                        }
                    }
                }
            }
        }

        internal void Helmet(bool type90 = false)
        {
            int first = vertices.Count;
            for (int row = 0; row < HelmetY.Length; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col * Mathf.PI * 2 / Sides;
                    Vertex(HelmetSurface(row, a, type90),
                        new Vector2(col / (float)Sides, row / (float)(HelmetY.Length - 1)), Weight("Head", "Head", 0));
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p, p + 1, p + Sides + 1, p + Sides + 2);
                    }
                }
            int crown = vertices.Count;
            Vertex(new Vector3(0, HelmetY[0], 0.004f), new Vector2(0.5f, 0), Weight("Head", "Head", 0));
            for (int col = 0; col < Sides; col++)
            {
                triangles.Add(crown); triangles.Add(first + col); triangles.Add(first + col + 1);
            }
            int outerCount = vertices.Count;
            for (int i = first; i < outerCount; i++)
                Vertex(vertices[i] + (new Vector3(0, 1.73f, 0.009f) - vertices[i]).normalized * 0.002f, uv[i], weights[i]);
            int indexCount = triangles.Count;
            for (int i = 0; i < indexCount; i += 3)
            {
                triangles.Add(triangles[i] + outerCount);
                triangles.Add(triangles[i + 2] + outerCount);
                triangles.Add(triangles[i + 1] + outerCount);
            }
            for (int col = 0; col < Sides; col++)
            {
                int p = first + (HelmetY.Length - 1) * (Sides + 1) + col;
                Quad(p, p + outerCount, p + 1, p + outerCount + 1);
            }
            var rim = new List<Vector3>();
            for (int col = 0; col <= Sides; col++)
                rim.Add(HelmetSurface(HelmetY.Length - 1, col * Mathf.PI * 2 / Sides, type90));
            Cord(rim, 0.0016f, p => Weight("Head", "Head", 0));
        }

        internal static Vector3 HelmetSurface(float row, float angle, bool type90 = false)
        {
            if (type90)
            {
                float dome = Mathf.Clamp01(row / (HelmetY.Length - 1)) * Mathf.PI * 0.5f;
                float rim = Mathf.SmoothStep(0, 0.006f, Mathf.InverseLerp(6, 9, row));
                float brow = Mathf.Pow(Mathf.Max(0, Mathf.Cos(angle)), 2) *
                    Mathf.SmoothStep(0, 0.03f, Mathf.InverseLerp(6, 9, row));
                return new Vector3(Mathf.Sin(angle) * (0.001f + 0.116f * Mathf.Sin(dome) + rim),
                    1.675f + 0.144f * Mathf.Cos(dome) + brow,
                    Mathf.Cos(angle) * (0.001f + 0.135f * Mathf.Sin(dome) + rim) + 0.004f);
            }
            int lower = Mathf.Clamp(Mathf.FloorToInt(row), 0, HelmetY.Length - 2);
            float t = Mathf.Clamp01(row - lower);
            float y = Mathf.Lerp(HelmetY[lower], HelmetY[lower + 1], t);
            float x = Mathf.Lerp(HelmetX[lower], HelmetX[lower + 1], t);
            float z = Mathf.Lerp(HelmetZ[lower], HelmetZ[lower + 1], t);
            float visor = Mathf.Pow(Mathf.Max(0, Mathf.Cos(angle)), 2) *
                Mathf.SmoothStep(0, 0.053f, Mathf.InverseLerp(5, 9, row));
            return new Vector3(Mathf.Sin(angle) * x, y + visor, Mathf.Cos(angle) * z + 0.004f);
        }

        internal void Type90Star()
        {
            int first = vertices.Count;
            Vector3 center = HelmetSurface(5.4f, 0, true) + Vector3.forward * 0.001f;
            Vertex(center, new Vector2(0.5f, 0.5f), Weight("Head", "Head", 0));
            for (int point = 0; point <= 10; point++)
            {
                float angle = point * Mathf.PI / 5;
                float radius = point % 2 == 0 ? 0.018f : 0.008f;
                float x = Mathf.Sin(angle) * radius, y = center.y + Mathf.Cos(angle) * radius;
                float row = Mathf.Acos(Mathf.Clamp01((y - 1.675f) / 0.144f)) * 18 / Mathf.PI;
                Vector3 edge = HelmetSurface(row, Mathf.Asin(x / 0.12f), true);
                edge.x = x;
                edge.z += 0.001f;
                Vertex(edge, new Vector2(x, y), Weight("Head", "Head", 0));
                if (point > 0)
                {
                    triangles.Add(first);
                    triangles.Add(first + point + 1);
                    triangles.Add(first + point);
                }
            }
        }

        internal void NeckSkin()
        {
            const int rows = 16;
            int first = vertices.Count;
            for (int row = 0; row <= rows; row++)
            {
                float t = row / (float)rows;
                float y = Mathf.Lerp(1.515f, 1.6f, t);
                float blend = Mathf.SmoothStep(0, 1, t);
                var binding = new BoneWeight {
                    boneIndex0 = Index("Spine2"), weight0 = 0.75f * (1 - blend),
                    boneIndex1 = Index("Neck"), weight1 = 0.25f * (1 - blend) + 0.1f * blend,
                    boneIndex2 = Index("Head"), weight2 = 0.9f * blend
                };
                for (int col = 0; col <= Sides; col++)
                {
                    float u = col / (float)Sides;
                    float angle = (u - 0.5f) * Mathf.PI * 2;
                    Vector3 point = new Vector3(Mathf.Sin(angle) * Mathf.Lerp(0.058f, 0.064f, t), y,
                        Mathf.Cos(angle) * Mathf.Lerp(0.05f, 0.051f, t) - 0.012f);
                    Vertex(point, new Vector2(u, Mathf.Lerp(0.475f, 0.525f, t)), binding);
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }
            }
        }

        internal void Collar()
        {
            int first = vertices.Count;
            const int rows = 4;
            int layerSize = (rows + 1) * (Sides + 1);
            for (int layer = 0; layer < 2; layer++)
                for (int row = 0; row <= rows; row++)
                    for (int col = 0; col <= Sides; col++)
                    {
                        float a = col * Mathf.PI * 2 / Sides;
                        Vector3 p = CollarSurface(a, row / (float)rows, -layer * 0.0015f);
                        Vertex(p, new Vector2(col / (float)Sides * 0.38f, p.y * 1.2f), CollarWeight());
                        if (row > 0 && col < Sides)
                        {
                            int previous = first + layer * layerSize + (row - 1) * (Sides + 1) + col;
                            if (layer == 0) Quad(previous + 1, previous, previous + Sides + 2, previous + Sides + 1);
                            else Quad(previous, previous + 1, previous + Sides + 1, previous + Sides + 2);
                        }
                        if (layer == 1 && row == rows && col < Sides)
                        {
                            int outer = first + rows * (Sides + 1) + col;
                            int inner = outer + layerSize;
                            Quad(outer, outer + 1, inner, inner + 1);
                        }
                    }
            var turnedEdge = new List<Vector3>();
            for (int i = 0; i <= Sides * 2; i++)
                turnedEdge.Add(CollarSurface(i * Mathf.PI / Sides, 1, -0.0007f) + Vector3.up * 0.0003f);
            Cord(turnedEdge, 0.00085f, p => CollarWeight());
        }

        private BoneWeight CollarWeight() => Weight("Spine2", "Neck", 0.25f);

        private static Vector3 CollarSurface(float angle, float height, float offset = 0)
        {
            float frontDip = Mathf.Pow(Mathf.Max(0, Mathf.Cos(angle)), 8) * 0.004f * height;
            return new Vector3(Mathf.Sin(angle) * (0.081f - height * 0.002f + offset),
                1.495f + height * 0.037f - frontDip,
                Mathf.Cos(angle) * (0.074f - height * 0.001f + offset) - 0.012f);
        }

        private static Vector3 CollarTabPoint(int side, float u, float v)
        {
            float corner = Mathf.Max(0, 0.12f - Mathf.Min(v, 1 - v)) * 0.36f;
            float angle = side * Mathf.Lerp(0.3f, 0.87f, Mathf.Lerp(corner, 1 - corner, u));
            return CollarSurface(angle, Mathf.Lerp(0.18f, 0.81f, v), 0.0008f);
        }

        internal void CollarTabs()
        {
            foreach (int side in new[] { -1, 1 })
            {
                int first = vertices.Count;
                const int steps = 8;
                for (int row = 0; row <= steps; row++)
                    for (int col = 0; col <= steps; col++)
                    {
                        float u = col / (float)steps, v = row / (float)steps;
                        Vertex(CollarTabPoint(side, u, v), new Vector2(u * 0.04f, v * 0.025f), CollarWeight());
                        if (row > 0 && col < steps)
                        {
                            int p = first + (row - 1) * (steps + 1) + col;
                            if (side > 0) Quad(p + 1, p, p + steps + 2, p + steps + 1);
                            else Quad(p, p + 1, p + steps + 1, p + steps + 2);
                        }
                    }
            }
        }

        internal void CollarTabStitches()
        {
            foreach (int side in new[] { -1, 1 })
                for (int edge = 0; edge < 4; edge++)
                {
                    var line = new List<Vector3>();
                    for (int i = 0; i <= 16; i++)
                    {
                        EdgePoint(edge, i / 16f, out float u, out float v);
                        Vector3 p = CollarTabPoint(side, Mathf.Lerp(0.04f, 0.96f, u), Mathf.Lerp(0.06f, 0.94f, v));
                        line.Add(p + new Vector3(p.x, 0, p.z + 0.012f).normalized * 0.00025f);
                    }
                    Stitches(line, p => CollarWeight());
                }
        }

        internal void Belt()
        {
            int first = vertices.Count;
            for (int row = 0; row < 2; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col * Mathf.PI * 2 / Sides;
                    Vertex(new Vector3(Mathf.Sin(a) * 0.184f, 1.047f + row * 0.047f,
                        Mathf.Cos(a) * 0.127f - 0.012f), new Vector2(col / (float)Sides * 3, row),
                        TorsoWeight(1.07f));
                    if (row > 0 && col < Sides)
                    {
                        int p = first + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }

        }

        private static Vector3 ShoulderStrapFront(float t, float u)
        {
            float across = (u - 0.5f) * 0.038f;
            float x = Mathf.Lerp(0.13f, -0.15f, t) + across * 0.75f;
            float y = Mathf.Lerp(1.115f, 1.43f, t) + across * 0.66f;
            float pocketX = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.073f, 0.05f, Mathf.Abs(x + 0.113f)));
            float pocketY = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.22f, 1.24f, y)) *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.38f, 1.35f, y));
            return new Vector3(x, y, Front(x, y) + 0.005f + pocketX * pocketY * 0.008f);
        }

        private static Vector3 ShoulderStrapPoint(float distance, float u)
        {
            if (distance <= 1) return ShoulderStrapFront(distance, u);
            float across = (u - 0.5f) * 0.038f;
            if (distance <= 2)
            {
                float t = distance - 1;
                Vector3 front = ShoulderStrapFront(1, u);
                float back = Back(front.x, front.y) - 0.005f;
                float z = Mathf.Lerp(front.z, back, t);
                float lower = front.y, upper = Heights[Heights.Length - 1];
                for (int i = 0; i < 12; i++)
                {
                    float sampleY = (lower + upper) * 0.5f;
                    Profile(sampleY, out float width, out _);
                    if (Mathf.Abs(front.x) < width && z >= Back(front.x, sampleY) && z <= Front(front.x, sampleY))
                        lower = sampleY;
                    else upper = sampleY;
                }
                float lift = 0.003f * Mathf.Sin(t * Mathf.PI);
                return new Vector3(front.x, lower + lift, z);
            }
            float along = 3 - distance;
            float x = Mathf.Lerp(0.13f, -0.15f, along) + across * 0.75f;
            float y = Mathf.Lerp(1.115f, 1.43f, along) + across * 0.66f;
            return new Vector3(x, y, Back(x, y) - 0.005f);
        }

        internal void ShoulderStrap()
        {
            const int rowsPerSide = 32, columns = 8;
            int first = vertices.Count;
            for (int row = 0; row <= rowsPerSide * 3; row++)
                for (int col = 0; col <= columns; col++)
                {
                    float distance = row / (float)rowsPerSide;
                    float u = col / (float)columns;
                    Vector3 point = ShoulderStrapPoint(distance, u);
                    Vertex(point, new Vector2(u, distance), TorsoWeight(point.y));
                    if (row > 0 && col < columns)
                    {
                        int p = first + (row - 1) * (columns + 1) + col;
                        Quad(p + 1, p, p + columns + 2, p + columns + 1);
                    }
                }
        }

        internal void ShoulderStrapBuckle()
        {
            void Bar(float from, float to, float left, float right)
            {
                int first = vertices.Count;
                foreach (float t in new[] { from, to })
                    foreach (float u in new[] { left, right })
                    {
                        Vector3 point = ShoulderStrapFront(t, u) + Vector3.forward * 0.0015f;
                        Vertex(point, new Vector2(u, t), TorsoWeight(point.y));
                    }
                Quad(first + 1, first, first + 3, first + 2);
            }
            Bar(0.7f, 0.77f, 0.02f, 0.1f);
            Bar(0.7f, 0.77f, 0.9f, 0.98f);
            Bar(0.7f, 0.707f, 0.02f, 0.98f);
            Bar(0.763f, 0.77f, 0.02f, 0.98f);
        }

        internal void ShoulderStrapSeams()
        {
            foreach (float u in new[] { 0.08f, 0.92f })
            {
                var line = new List<Vector3>();
                for (int row = 0; row <= 96; row++)
                {
                    float distance = row / 32f;
                    Vector3 point = ShoulderStrapPoint(distance, u);
                    Vector3 outward = distance <= 1 ? Vector3.forward : distance >= 2 ? Vector3.back : Vector3.up;
                    line.Add(point + outward * 0.00035f);
                }
                Stitches(line, p => TorsoWeight(p.y));
            }
        }

        internal void Chinstrap()
        {
            for (int row = 0; row <= 32; row++)
            {
                float t = row / 32f * 2 - 1;
                float y = 1.563f + t * t * 0.125f;
                float z = 0.118f - Mathf.Abs(t) * 0.071f;
                for (int edge = 0; edge < 2; edge++)
                    Vertex(new Vector3(t * 0.116f, y + (edge - 0.5f) * 0.012f, z),
                        new Vector2(row / 8f, edge), Weight("Head", "Head", 0));
                if (row > 0) Quad(row * 2 - 2, row * 2 - 1, row * 2, row * 2 + 1);
            }
        }

        private static Vector3 PouchPoint(int side, int cell, Vector3 local)
        {
            float angle = side * (22 + cell * 15) * Mathf.Deg2Rad;
            Vector3 center = new Vector3(Mathf.Sin(angle) * 0.188f, 1.055f,
                Mathf.Cos(angle) * 0.131f - 0.012f);
            local.z += 0.006f;
            return center + Quaternion.Euler(0, angle * Mathf.Rad2Deg, 0) * local;
        }

        private void PouchVertex(int side, int cell, Vector3 local, Vector2 texcoord)
        {
            Vector3 point = PouchPoint(side, cell, local);
            Vertex(point, texcoord, TorsoWeight(point.y));
        }

        internal void CartridgePouches()
        {
            foreach (int side in new[] { -1, 1 })
                for (int cell = 0; cell < 3; cell++)
                {
                    int first = vertices.Count;
                    const int sides = 32;
                    float[] heights = { -0.046f, -0.045f, -0.042f, 0.039f, 0.043f, 0.044f };
                    float[] scales = { 0.76f, 0.92f, 1, 1, 0.94f, 0.8f };
                    for (int row = 0; row < heights.Length; row++)
                        for (int col = 0; col <= sides; col++)
                        {
                            float angle = col * Mathf.PI * 2 / sides;
                            float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
                            Vector3 local = new Vector3(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.38f) * 0.0185f * scales[row],
                                heights[row], 0.018f + Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), 0.38f) * 0.018f * scales[row]);
                            PouchVertex(side, cell, local, new Vector2(col / (float)sides, row / 5f));
                            if (row > 0 && col < sides)
                            {
                                int p = first + (row - 1) * (sides + 1) + col;
                                Quad(p + 1, p, p + sides + 2, p + sides + 1);
                            }
                        }
                    foreach (int row in new[] { 0, heights.Length - 1 })
                    {
                        int center = vertices.Count;
                        PouchVertex(side, cell, new Vector3(0, heights[row], 0.018f), new Vector2(0.5f, row / 5f));
                        for (int col = 0; col < sides; col++)
                        {
                            int p = first + row * (sides + 1) + col;
                            triangles.Add(center);
                            triangles.Add(row == 0 ? p + 1 : p);
                            triangles.Add(row == 0 ? p : p + 1);
                        }
                    }
                    PouchPanel(side, cell, false);
                    PouchPanel(side, cell, true);
                }
        }

        private static Vector3 PouchPanelPoint(bool strap, float u, float v)
        {
            float x = (u - 0.5f) * (strap ? 0.009f : 0.039f);
            if (strap) return new Vector3(x, Mathf.Lerp(-0.027f, 0.022f, v),
                0.0415f + Mathf.Sin(v * Mathf.PI) * 0.0007f);
            float y, z;
            if (v < 0.7f)
            {
                y = Mathf.Lerp(0.007f + Mathf.Abs(u - 0.5f) * 0.007f, 0.043f, v / 0.7f);
                z = 0.039f;
            }
            else
            {
                float a = (v - 0.7f) / 0.3f * Mathf.PI * 0.5f;
                y = 0.043f + Mathf.Sin(a) * 0.002f;
                z = 0.035f + Mathf.Cos(a) * 0.004f - Mathf.Sin(a) * 0.03f;
            }
            return new Vector3(x, y, z + Mathf.Sin(u * Mathf.PI) * 0.001f);
        }

        private static Vector3 PouchPanelNormal(bool strap, float u, float v)
        {
            Vector3 across = PouchPanelPoint(strap, Mathf.Min(1, u + 0.001f), v) -
                PouchPanelPoint(strap, Mathf.Max(0, u - 0.001f), v);
            Vector3 along = PouchPanelPoint(strap, u, Mathf.Min(1, v + 0.001f)) -
                PouchPanelPoint(strap, u, Mathf.Max(0, v - 0.001f));
            return Vector3.Cross(across, along).normalized;
        }

        private void PouchPanel(int side, int cell, bool strap)
        {
            int first = vertices.Count;
            const int columns = 8, rows = 16, layerSize = (columns + 1) * (rows + 1);
            for (int layer = 0; layer < 2; layer++)
                for (int row = 0; row <= rows; row++)
                    for (int col = 0; col <= columns; col++)
                    {
                        float u = col / (float)columns, v = row / (float)rows;
                        Vector3 local = PouchPanelPoint(strap, u, v) - PouchPanelNormal(strap, u, v) * (layer * 0.0012f);
                        PouchVertex(side, cell, local, new Vector2(col / (float)columns, row / (float)rows));
                        if (row > 0 && col < columns)
                        {
                            int p = first + layer * layerSize + (row - 1) * (columns + 1) + col;
                            if (layer == 0) Quad(p + 1, p, p + columns + 2, p + columns + 1);
                            else Quad(p, p + 1, p + columns + 1, p + columns + 2);
                        }
                    }
            for (int edge = 0; edge < 4; edge++)
            {
                int count = edge % 2 == 0 ? columns : rows;
                for (int i = 0; i < count; i++)
                {
                    EdgePoint(edge, i / (float)count, out float u, out float v);
                    EdgePoint(edge, (i + 1) / (float)count, out float nextU, out float nextV);
                    int a = first + Mathf.RoundToInt(v * rows) * (columns + 1) + Mathf.RoundToInt(u * columns);
                    int b = first + Mathf.RoundToInt(nextV * rows) * (columns + 1) + Mathf.RoundToInt(nextU * columns);
                    Quad(a, b, a + layerSize, b + layerSize);
                }
            }
        }

        internal void CartridgeSeams()
        {
            foreach (int side in new[] { -1, 1 })
                for (int cell = 0; cell < 3; cell++)
                    foreach (bool strap in new[] { false, true })
                        for (int edge = 0; edge < 3; edge++)
                        {
                            var line = new List<Vector3>();
                            for (int i = 0; i <= 32; i++)
                            {
                                EdgePoint(edge, i / 32f, out float u, out float v);
                                u = Mathf.Lerp(0.08f, 0.92f, u);
                                v = Mathf.Lerp(0.05f, 0.95f, v);
                                Vector3 local = PouchPanelPoint(strap, u, v) + PouchPanelNormal(strap, u, v) * 0.0003f;
                                line.Add(PouchPoint(side, cell, local));
                            }
                            Stitches(line, p => TorsoWeight(p.y));
                        }
        }

        internal void CartridgeStuds()
        {
            foreach (int side in new[] { -1, 1 })
                for (int cell = 0; cell < 3; cell++)
                {
                    int first = vertices.Count;
                    const int sides = 16;
                    for (int row = 0; row <= 4; row++)
                        for (int col = 0; col <= sides; col++)
                        {
                            float a = col * Mathf.PI * 2 / sides, t = row / 4f * Mathf.PI * 0.5f;
                            Vector3 local = new Vector3(Mathf.Cos(a) * Mathf.Cos(t) * 0.0026f,
                                -0.015f + Mathf.Sin(a) * Mathf.Cos(t) * 0.0026f, 0.043f + Mathf.Sin(t) * 0.0018f);
                            PouchVertex(side, cell, local, new Vector2(col / (float)sides, row / 4f));
                            if (row > 0 && col < sides)
                            {
                                int p = first + (row - 1) * (sides + 1) + col;
                                Quad(p + 1, p, p + sides + 2, p + sides + 1);
                            }
                        }
                }
        }

        private static void Profile(float y, out float width, out float depth)
        {
            int row = 1;
            while (row < Heights.Length - 1 && Heights[row] < y) row++;
            float t = Mathf.InverseLerp(Heights[row - 1], Heights[row], y);
            width = Mathf.Lerp(Widths[row - 1], Widths[row], t);
            depth = Mathf.Lerp(Depths[row - 1], Depths[row], t);
        }

        private static float Fold(float angle, float y)
        {
            float beltGather = Mathf.Exp(-Mathf.Pow((y - 1.115f) / 0.035f, 2));
            float x = Mathf.Sin(angle) * 0.23f;
            float diagonal = y - (x < 0 ? 1.155f + Mathf.Abs(x) * 0.85f : 1.135f + x * 1.03f);
            float tension = 0.003f * Mathf.Exp(-Mathf.Pow((diagonal - 0.012f) / 0.013f, 2)) -
                0.0035f * Mathf.Exp(-Mathf.Pow(diagonal / 0.008f, 2));
            float skirt = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.98f, 1.05f, y));
            float drape = skirt * 0.004f * (Mathf.Sin(angle * 5 + Mathf.Sin(y * 13) * 0.5f) +
                0.45f * Mathf.Sin(angle * 11 - y * 9));
            return Mathf.Sin(angle * 9 + y * 18) * 0.0012f +
                Mathf.Sin(angle * 15 + y * 92) * beltGather * 0.0045f +
                tension * Mathf.Pow(Mathf.Max(0, Mathf.Cos(angle)), 4) + drape;
        }

        internal static float Front(float x, float y)
        {
            Profile(y, out float width, out float depth);
            float angle = Mathf.Asin(Mathf.Clamp(x / width, -1, 1));
            for (int i = 0; i < 3; i++)
                angle = Mathf.Asin(Mathf.Clamp(x / (width + Fold(angle, y)), -1, 1));
            float fold = Fold(angle, y);
            return Mathf.Sqrt(Mathf.Max(0, 1 - x * x / ((width + fold) * (width + fold)))) * (depth + fold) - 0.012f;
        }

        private static float Back(float x, float y)
        {
            Profile(y, out float width, out float depth);
            float angle = Mathf.PI - Mathf.Asin(Mathf.Clamp(x / width, -1, 1));
            for (int i = 0; i < 3; i++)
                angle = Mathf.PI - Mathf.Asin(Mathf.Clamp(x / (width + Fold(angle, y)), -1, 1));
            float fold = Fold(angle, y);
            return -Mathf.Sqrt(Mathf.Max(0, 1 - x * x / ((width + fold) * (width + fold)))) * (depth + fold) - 0.012f;
        }

        internal void Pockets()
        {
            foreach (int side in new[] { -1, 1 })
                foreach (float center in new[] { 1.283f, 0.92f })
                    for (int flap = 0; flap < 2; flap++)
                    {
                        int first = vertices.Count;
                        const int steps = 8;
                        int layerSize = (steps + 1) * (steps + 1);
                        for (int layer = 0; layer < 2; layer++)
                            for (int row = 0; row <= steps; row++)
                                for (int col = 0; col <= steps; col++)
                                {
                                    Vector3 p = PocketPoint(side, center, flap != 0, col / (float)steps, row / (float)steps);
                                    if (layer == 1) p.z = flap == 0 ? Front(p.x, p.y) + 0.0007f : p.z - 0.0012f;
                                    Vertex(p, ClothUv(p.x, p.y), TorsoWeight(p.y));
                                    if (row > 0 && col < steps)
                                    {
                                        int previous = first + layer * layerSize + (row - 1) * (steps + 1) + col;
                                        if (layer == 0) Quad(previous + 1, previous, previous + steps + 2, previous + steps + 1);
                                        else Quad(previous, previous + 1, previous + steps + 1, previous + steps + 2);
                                    }
                                }
                        for (int edge = 0; edge < 4; edge++)
                            for (int i = 0; i < steps; i++)
                            {
                                EdgePoint(edge, i / (float)steps, out float u, out float v);
                                EdgePoint(edge, (i + 1) / (float)steps, out float nextU, out float nextV);
                                int a = first + Mathf.RoundToInt(v * steps) * (steps + 1) + Mathf.RoundToInt(u * steps);
                                int b = first + Mathf.RoundToInt(nextV * steps) * (steps + 1) + Mathf.RoundToInt(nextU * steps);
                                Quad(a, b, a + layerSize, b + layerSize);
                            }
                    }
        }

        private static Vector3 PocketPoint(int side, float center, bool flap, float u, float v)
        {
            float corner = flap ? 0 : Mathf.Max(0, 0.08f - v) * 0.35f;
            float x = side * 0.113f + (Mathf.Lerp(corner, 1 - corner, u) - 0.5f) * (flap ? 0.112f : 0.106f);
            float y = center + (v - 0.5f) * (flap ? 0.045f : 0.12f) +
                (flap ? 0.052f + (1 - v) * Mathf.Abs(u - 0.5f) * 0.022f : 0);
            float lift = flap ? Mathf.Lerp(0.009f, 0.0045f, v) : 0.002f;
            float bulge = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) * (flap ? 0.002f : 0.005f);
            return new Vector3(x, y, Front(x, y) + lift + bulge);
        }

        private static Vector2 ClothUv(float x, float y)
        {
            Profile(y, out float width, out _);
            return new Vector2(Mathf.Asin(Mathf.Clamp(x / width, -1, 1)) / (Mathf.PI * 2), y * 1.2f);
        }

        private static void EdgePoint(int edge, float t, out float u, out float v)
        {
            u = edge == 0 ? t : edge == 1 ? 1 : edge == 2 ? 1 - t : 0;
            v = edge == 0 ? 0 : edge == 1 ? t : edge == 2 ? 1 : 1 - t;
        }

        internal void Fasteners()
        {
            foreach (int side in new[] { -1, 1 })
                foreach (float center in new[] { 1.283f, 0.92f })
                    Button(PocketPoint(side, center, true, 0.5f, 0.45f));
            for (int i = 0; i < 5; i++)
            {
                float y = 1.43f - i * 0.123f;
                Button(new Vector3(0, y, Front(0, y) + 0.0045f));
            }
        }

        private void Button(Vector3 center)
        {
            int first = vertices.Count;
            float[] radius = { 0.0051f, 0.0057f, 0.0045f, 0 };
            float[] height = { 0, 0.001f, 0.002f, 0.0027f };
            const int sides = 20;
            for (int row = 0; row < radius.Length; row++)
                for (int col = 0; col <= sides; col++)
                {
                    float angle = col * Mathf.PI * 2 / sides;
                    Vertex(center + new Vector3(Mathf.Cos(angle) * radius[row], Mathf.Sin(angle) * radius[row], height[row]),
                        new Vector2(col / (float)sides, row / 3f), TorsoWeight(center.y));
                    if (row > 0 && col < sides)
                    {
                        int p = first + (row - 1) * (sides + 1) + col;
                        Quad(p + 1, p, p + sides + 2, p + sides + 1);
                    }
                }
        }

        internal void Construction()
        {
            for (int row = 0; row <= 80; row++)
            {
                float y = Mathf.Lerp(0.802f, 1.493f, row / 80f);
                for (int edge = 0; edge < 3; edge++)
                {
                    float x = (edge - 1) * 0.012f;
                    Vertex(new Vector3(x, y, Front(x, y) + 0.003f + (edge == 1 ? 0.001f : 0)),
                        ClothUv(x, y), TorsoWeight(y));
                    if (row > 0 && edge < 2)
                    {
                        int p = (row - 1) * 3 + edge;
                        Quad(p + 1, p, p + 4, p + 3);
                    }
                }
            }
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 wrist = Bone(side + " Hand"), elbow = Bone(side + " Forearm");
                Vector3 along = (wrist - elbow).normalized;
                Vector3 handForward = (Bone(side + " Finger2") - wrist).normalized;
                int first = vertices.Count;
                for (int row = 0; row <= 4; row++)
                {
                    float t = row / 4f;
                    Vector3 direction = Vector3.Slerp(along, handForward, t).normalized;
                    Vector3 across = Vector3.Cross(direction, Vector3.forward).normalized;
                    Vector3 front = Vector3.Cross(across, direction).normalized;
                    Vector3 center = wrist + direction * Mathf.Lerp(-CuffBack, 0.008f, t);
                    for (int col = 0; col <= Sides; col++)
                    {
                        float angle = col * Mathf.PI * 2 / Sides;
                        Vector3 p = center + (across * Mathf.Cos(angle) + front * Mathf.Sin(angle)) * Mathf.Lerp(0.042f, 0.036f, t);
                        Vertex(p, new Vector2(col / (float)Sides, t * 0.16f),
                            Weight(side + " Forearm", side + " Hand", Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.4f, 1, t))));
                        if (row > 0 && col < Sides)
                        {
                            int previous = first + (row - 1) * (Sides + 1) + col;
                            Quad(previous, previous + 1, previous + Sides + 1, previous + Sides + 2);
                        }
                    }
                }
            }
        }

        internal void Seams()
        {
            foreach (float x in new[] { -0.009f, 0.009f })
            {
                var line = new List<Vector3>();
                for (int i = 0; i <= 80; i++)
                {
                    float y = Mathf.Lerp(0.81f, 1.49f, i / 80f);
                    line.Add(new Vector3(x, y, Front(x, y) + 0.0045f));
                }
                Stitches(line, p => TorsoWeight(p.y));
            }
            foreach (int side in new[] { -1, 1 })
                foreach (float center in new[] { 1.283f, 0.92f })
                    for (int flap = 0; flap < 2; flap++)
                        foreach (float inset in new[] { 0.03f, 0.055f })
                            for (int edge = 0; edge < 4; edge++)
                            {
                                if (flap == 0 && edge == 2) continue;
                                var line = new List<Vector3>();
                                for (int i = 0; i <= 24; i++)
                                {
                                    EdgePoint(edge, i / 24f, out float u, out float v);
                                    Vector3 p = PocketPoint(side, center, flap != 0,
                                        Mathf.Lerp(inset, 1 - inset, u), Mathf.Lerp(inset, 1 - inset, v));
                                    line.Add(p + Vector3.forward * 0.00035f);
                                }
                                Stitches(line, p => TorsoWeight(p.y));
                            }
            var hem = new List<Vector3>();
            for (int i = 0; i <= Sides; i++)
            {
                float a = i * Mathf.PI * 2 / Sides;
                float fold = Fold(a, 0.806f);
                Profile(0.806f, out float width, out float depth);
                hem.Add(new Vector3(Mathf.Sin(a) * (width + fold + 0.001f), 0.806f,
                    Mathf.Cos(a) * (depth + fold + 0.001f) - 0.012f));
            }
            Stitches(hem, p => TorsoWeight(p.y));
            var collar = new List<Vector3>();
            for (int i = 0; i <= Sides * 2; i++)
                collar.Add(CollarSurface(i * Mathf.PI / Sides, 0.91f, 0.0003f));
            Stitches(collar, p => CollarWeight());
        }

        private void Stitches(List<Vector3> line, Func<Vector3, BoneWeight> binding)
        {
            var distances = new float[line.Count];
            for (int i = 1; i < line.Count; i++)
                distances[i] = distances[i - 1] + Vector3.Distance(line[i - 1], line[i]);
            Vector3 PointAt(float distance)
            {
                int i = 1;
                while (i < line.Count - 1 && distances[i] < distance) i++;
                return Vector3.Lerp(line[i - 1], line[i],
                    Mathf.InverseLerp(distances[i - 1], distances[i], distance));
            }
            const float spacing = 0.003f, length = 0.0017f;
            for (float distance = 0; distance + length <= distances[distances.Length - 1]; distance += spacing)
            {
                Vector3 a = PointAt(distance), b = PointAt(distance + length);
                Cord(new List<Vector3> { a, PointAt(distance + length * 0.5f) + Vector3.forward * 0.00008f, b },
                    0.00022f, binding);
            }
        }

        private void Cord(List<Vector3> line, float radius, Func<Vector3, BoneWeight> binding)
        {
            int first = vertices.Count;
            const int segments = 6;
            for (int row = 0; row < line.Count; row++)
            {
                Vector3 along = (line[Mathf.Min(row + 1, line.Count - 1)] - line[Mathf.Max(0, row - 1)]).normalized;
                Vector3 across = Vector3.Cross(along, Mathf.Abs(along.z) > 0.95f ? Vector3.up : Vector3.forward).normalized;
                Vector3 up = Vector3.Cross(along, across);
                for (int col = 0; col <= segments; col++)
                {
                    float angle = col * Mathf.PI * 2 / segments;
                    Vertex(line[row] + (across * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius,
                        new Vector2(col / (float)segments, row * 0.1f), binding(line[row]));
                    if (row > 0 && col < segments)
                    {
                        int p = first + (row - 1) * (segments + 1) + col;
                        Quad(p + 1, p, p + segments + 2, p + segments + 1);
                    }
                }
            }
        }

        internal Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.boneWeights = weights.ToArray();
            var bindposes = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                bindposes[i] = bones[i].worldToLocalMatrix * root.localToWorldMatrix;
            mesh.bindposes = bindposes;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
