using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shanhe.Editor
{
    internal sealed partial class NraUniformMesh
    {
        private const float BootHeel = -0.084f;
        private const float BootToe = 0.194f;

        private static float Ease(float from, float to, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, value));

        private static float Bell(float distance, float width)
        {
            float t = distance / width;
            return Mathf.Exp(-t * t);
        }

        private static float Pleat(float distance, float width) =>
            Bell(distance, width) - 0.53f * Bell(distance - 1.15f * width, 0.75f * width);

        private float CoatDepth(float cosine, float y)
        {
            if (!IsStudy) return cosine;
            float squaredCut = 0.16f + 0.38f * (1 - Ease(0.90f, 1.07f, y));
            return cosine * (1 + squaredCut * (1 - Mathf.Abs(cosine)));
        }

        private Vector3 CoatSurface(float angle, float y)
        {
            Profile(y, out float width, out float depth);
            float fold = Fold(angle, y);
            return new Vector3(Mathf.Sin(angle) * (width + fold), y,
                CoatDepth(Mathf.Cos(angle), y) * (depth + fold) - 0.012f);
        }

        private float StudyCoatDrape(float angle, float y)
        {
            float lateral = Mathf.Sin(angle);
            float front = Mathf.Max(0, Mathf.Cos(angle));
            float back = Mathf.Max(0, -Mathf.Cos(angle));
            float left = Mathf.Max(0, -lateral), right = Mathf.Max(0, lateral);
            float belt = 0.009f * left * Pleat(y - (1.099f + left * 0.128f), 0.023f) +
                0.012f * right * Pleat(y - (1.113f + right * 0.093f), 0.020f);
            float skirt = (1 - Ease(0.86f, 1.05f, y)) *
                (0.008f * Pleat(lateral - 0.53f, 0.19f) + 0.006f * Pleat(lateral + 0.62f, 0.17f));
            float shoulder = 0.007f * Ease(0.10f, 0.70f, Mathf.Abs(lateral)) *
                Pleat(y - (1.33f - lateral * 0.055f), 0.045f);
            float untensioned = 1 - Bell(y - 1.07f, 0.026f);
            return (front * (belt + skirt) + back * (shoulder + skirt * 0.70f)) *
                untensioned * (officer ? 0.65f : 1);
        }

        private void TunicHem()
        {
            int first = vertices.Count;
            float[] heights = { 0.804f, 0.790f, 0.788f, 0.800f };
            float[] offsets = { 0.0007f, 0.0016f, -0.003f, -0.004f };
            for (int row = 0; row < heights.Length; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col / (float)Sides * 2 * Mathf.PI;
                    Vector3 point = CoatSurface(a, heights[row]) +
                        new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * offsets[row];
                    Vertex(point, new Vector2(col / (float)Sides, point.y * 1.2f), TorsoWeight(point.y));
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p, p + 1, p + Sides + 1, p + Sides + 2);
                    }
                }
        }

        private void StudyBelt()
        {
            float[] heights = { 1.050f, 1.047f, 1.048f, 1.051f, 1.061f, 1.083f, 1.093f, 1.096f, 1.097f, 1.094f };
            float[] offsets = { 0.002f, 0.006f, 0.008f, 0.010f, 0.012f, 0.012f, 0.010f, 0.008f, 0.006f, 0.002f };
            BoneWeight binding = TorsoWeight(1.07f);
            int first = vertices.Count;
            for (int row = 0; row < heights.Length; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float u = col / (float)Sides, angle = u * 2 * Mathf.PI;
                    Vector3 radial = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    float y = heights[row] - (infantryStudy ? 0.003f * Ease(1.07f, 1.097f, heights[row]) : 0);
                    Vertex(CoatSurface(angle, y) + radial * offsets[row], new Vector2(u * 3, (y - 1.047f) * 20), binding);
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }
        }

        private float SleeveDrape(float t, float angle, bool left)
        {
            float around = Mathf.Sin(angle + (left ? 0.33f : -0.20f));
            float elbow = 0.008f * Pleat(t - 0.50f + around * 0.12f, 0.052f) +
                0.006f * Pleat(t - 0.65f - around * 0.08f, 0.053f);
            float cuff = 0.0035f * Pleat(t - 0.856f + around * 0.052f, 0.042f);
            float seam = 0.005f * Bell(t - 0.26f, 0.24f) *
                (Bell(Mathf.Cos(angle) + 0.35f, 0.26f) - Bell(Mathf.Cos(angle) + 0.62f, 0.25f));
            return (elbow * (0.27f + 0.73f * Mathf.Abs(around)) + cuff + seam) * (officer ? 0.75f : 1);
        }

        private float TrouserDrape(float t, float angle, bool left, bool tailoredThighs)
        {
            float lean = Mathf.Sin(angle + (left ? -0.40f : 0.62f));
            float forward = Mathf.Cos(angle);
            float lengthwise = 0.008f * Bell(t - 0.35f, 0.27f) * Pleat(lean - 0.27f * (1 - t), 0.24f);
            float knee = 0.007f * Pleat(t - 0.65f + lean * 0.12f, 0.05f) *
                (0.30f + 0.70f * Mathf.Max(0, -forward));
            float ankle = 0.010f * Pleat(t - 0.88f - lean * 0.065f, 0.045f) +
                0.006f * Pleat(t - 0.96f + lean * 0.048f, 0.036f);
            if (tailoredThighs)
            {
                float bias = Mathf.Sin(angle) * (left ? -1 : 1);
                float slack = 0.007f * Pleat(t - 0.49f - bias * 0.072f, 0.036f) +
                    0.005f * Pleat(t - 0.58f + bias * 0.051f, 0.024f);
                knee += slack * Mathf.Max(0, forward);
            }
            return (lengthwise + knee + ankle) * (officer ? 0.74f : 1);
        }

        private Vector3 FoldedCollarPoint(int side, float across, float down)
        {
            float x = side * Mathf.Lerp(Mathf.Lerp(0.013f, 0.091f, across),
                Mathf.Lerp(0.022f, 0.106f, across), down);
            float top = Mathf.Lerp(officer ? 1.547f : 1.539f, 1.504f, across);
            float tip = Mathf.Lerp(1.491f, 1.477f, across) - 0.022f * Mathf.Sin(Mathf.PI * across);
            float y = Mathf.Lerp(top, tip, down);
            float turn = 0.006f + 0.012f * Mathf.Sin(Mathf.PI * across) * Mathf.Sin(Mathf.PI * down);
            return new Vector3(x, y, Front(x, y) + turn);
        }

        private Vector3 StudyRankTabPoint(int side, float across, float down)
        {
            float edge = 0.07f * (1 - Ease(0, 0.15f, Mathf.Min(down, 1 - down)));
            return FoldedCollarPoint(side,
                Mathf.Lerp(0.20f, 0.75f, Mathf.Lerp(edge, 1 - edge, across)),
                Mathf.Lerp(0.29f, 0.80f, down)) + Vector3.forward * 0.0016f;
        }

        private void StudyCollarPanel(Func<int, float, float, Vector3> point, float thickness)
        {
            const int steps = 14, stride = steps + 1, layerSize = stride * stride;
            BoneWeight binding = CollarWeight();
            foreach (int side in new[] { -1, 1 })
            {
                int first = vertices.Count;
                for (int layer = 0; layer < 2; layer++)
                    for (int row = 0; row <= steps; row++)
                        for (int col = 0; col <= steps; col++)
                        {
                            float u = col / (float)steps, v = row / (float)steps;
                            Vertex(point(side, u, v) - Vector3.forward * (thickness * layer),
                                new Vector2(u * 0.16f, (1 - v) * 0.12f), binding);
                            if (row > 0 && col < steps)
                            {
                                int p = first + layer * layerSize + (row - 1) * stride + col;
                                if ((side > 0) == (layer == 0)) Quad(p, p + 1, p + stride, p + stride + 1);
                                else Quad(p + 1, p, p + stride + 1, p + stride);
                            }
                        }
                for (int edge = 0; edge < 4; edge++)
                    for (int i = 0; i < steps; i++)
                    {
                        EdgePoint(edge, i / (float)steps, out float u, out float v);
                        EdgePoint(edge, (i + 1) / (float)steps, out float nextU, out float nextV);
                        int a = first + Mathf.RoundToInt(v * steps) * stride + Mathf.RoundToInt(u * steps);
                        int b = first + Mathf.RoundToInt(nextV * steps) * stride + Mathf.RoundToInt(nextU * steps);
                        if (side > 0) Quad(a, b, a + layerSize, b + layerSize);
                        else Quad(b, a, b + layerSize, a + layerSize);
                    }
            }
        }

        internal void StudyFoldedCollar() => StudyCollarPanel(FoldedCollarPoint, 0.0026f);

        internal void StudyRankTabs() => StudyCollarPanel(StudyRankTabPoint, 0.0012f);

        private void CollarLine(int side, Func<int, float, float, Vector3> sample, Vector2 start, Vector2 end, float radius)
        {
            var line = new List<Vector3>();
            for (int i = 0; i <= 12; i++)
            {
                Vector2 uv = Vector2.Lerp(start, end, i / 12f);
                line.Add(sample(side, uv.x, uv.y) + Vector3.forward * (radius * 0.65f));
            }
            BoneWeight binding = CollarWeight();
            Cord(line, radius, _ => binding);
        }

        internal void StudyCollarPiping()
        {
            foreach (int side in new[] { -1, 1 })
            {
                float radius = officer ? 0.0013f : 0.0007f;
                CollarLine(side, FoldedCollarPoint, new Vector2(0.04f, 0.08f), new Vector2(0.94f, 0.08f), radius);
                CollarLine(side, FoldedCollarPoint, new Vector2(0.04f, 0.08f), new Vector2(0.04f, 0.94f), radius);
                CollarLine(side, FoldedCollarPoint, new Vector2(0.04f, 0.94f), new Vector2(0.94f, 0.94f), radius);
            }
        }

        internal void StudyCollarEmbroidery(bool opposing)
        {
            foreach (int side in new[] { -1, 1 })
            {
                for (int edge = 0; edge < 4; edge++)
                {
                    EdgePoint(edge, 0, out float u, out float v);
                    EdgePoint(edge, 1, out float nextU, out float nextV);
                    CollarLine(side, StudyRankTabPoint, new Vector2(0.1f + u * 0.8f, 0.1f + v * 0.8f),
                        new Vector2(0.1f + nextU * 0.8f, 0.1f + nextV * 0.8f), 0.00065f);
                }
                for (int stripe = 0; stripe < (officer ? 3 : 2); stripe++)
                {
                    float row = 0.31f + 0.18f * stripe;
                    CollarLine(side, StudyRankTabPoint, new Vector2(0.25f, row),
                        new Vector2(0.75f, opposing ? row : row + 0.08f), 0.00092f);
                }
                if (!officer && opposing)
                    CollarLine(side, StudyRankTabPoint, new Vector2(0.51f, 0.25f), new Vector2(0.51f, 0.74f), 0.00086f);
            }
        }

        private static Vector2 StudyCalfSection(float t, float angle, float u, float inward)
        {
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            float knee = Ease(0.79f, 1f, t);
            float width = 0.041f + 0.023f * Bell(t - 0.66f, 0.275f) + 0.010f * knee;
            float shin = 0.039f + 0.012f * Bell(t - 0.65f, 0.33f) + 0.006f * knee;
            float rear = 0.043f + 0.035f * Bell(t - 0.69f, 0.25f) + 0.006f * knee;
            float signedAngle = angle * Mathf.Rad2Deg;
            float innerHead = 0.011f * Bell(t - 0.61f, 0.20f) * Bell(Mathf.DeltaAngle(180 - inward * 29, signedAngle), 31);
            float outerHead = 0.008f * Bell(t - 0.73f, 0.17f) * Bell(Mathf.DeltaAngle(180 + inward * 32, signedAngle), 30);
            float tibia = 0.003f * Bell(t - 0.53f, 0.32f) * Bell(Mathf.DeltaAngle(inward * 12, signedAngle), 22);
            float winding = Mathf.Repeat(t * 11 - 2 * u + Mathf.Sin(angle + t * 13f) * 0.15f, 1);
            float cloth = (1 - Ease(0.05f, 0.86f, winding)) * 0.0017f;
            float contour = innerHead + outerHead + tibia + cloth;
            return new Vector2(sin * (width + contour), cos * ((cos >= 0 ? shin : rear) + contour));
        }

        private static float BootHalfWidth(float z)
        {
            float envelope = Mathf.Sqrt(Mathf.Clamp01(Mathf.Min((z - BootHeel) / 0.054f, (BootToe - z) / 0.035f)));
            return envelope * (0.045f + 0.017f * Bell(z - 0.123f, 0.072f) - 0.005f * Bell(z - 0.018f, 0.045f));
        }

        private static float BootWelt(float z) => 0.031f + 0.004f * Bell(z - 0.017f, 0.055f);

        private static float BootUpperHeight(float x, float z)
        {
            float width = BootHalfWidth(z);
            float welt = BootWelt(z);
            if (width < 0.0001f) return welt;
            float crown = Mathf.Sqrt(Mathf.Clamp01(1 - x * x / (width * width)));
            float instep = Mathf.Lerp(0.080f, 0.030f, Ease(0.023f, 0.146f, z));
            float ends = Ease(BootHeel, BootHeel + 0.038f, z) * (1 - Ease(BootToe - 0.022f, BootToe, z));
            return welt + Mathf.Pow(crown, 0.70f) * instep * ends;
        }

        private BoneWeight BootWeight(string side, float z) =>
            Weight(side + " Foot", side + " Toe0", Mathf.InverseLerp(0.10f, 0.18f, z));

        internal void NraCanteen(bool cap)
        {
            float[] heights = cap
                ? new[] { 1.047f, 1.050f, 1.069f, 1.073f }
                : new[] { 0.851f, 0.856f, 0.873f, 0.902f, 0.972f, 1.005f, 1.027f, 1.043f, 1.052f };
            float[] scales = cap
                ? new[] { 0.83f, 1f, 1f, 0.83f }
                : new[] { 0.18f, 0.56f, 0.84f, 0.98f, 1f, 0.91f, 0.70f, 0.32f, 0.26f };
            float width = cap ? 0.016f : 0.053f;
            float depth = cap ? 0.015f : 0.038f;
            int first = vertices.Count;
            for (int row = 0; row < heights.Length; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float angle = col * Mathf.PI * 2 / Sides;
                    Vector3 point = new Vector3(0.220f + Mathf.Sin(angle) * width * scales[row],
                        heights[row], 0.048f + Mathf.Cos(angle) * depth * scales[row]);
                    Vertex(point, new Vector2(col / (float)Sides, row / (float)(heights.Length - 1)),
                        TorsoWeight(point.y));
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }
            foreach (int row in new[] { 0, heights.Length - 1 })
            {
                int center = vertices.Count;
                Vertex(new Vector3(0.220f, heights[row], 0.048f),
                    new Vector2(0.5f, row), TorsoWeight(heights[row]));
                for (int col = 0; col < Sides; col++)
                {
                    int p = first + row * (Sides + 1) + col;
                    triangles.Add(center);
                    triangles.Add(row == 0 ? p + 1 : p);
                    triangles.Add(row == 0 ? p : p + 1);
                }
            }
        }

        internal void NraCanteenSeams()
        {
            var seam = new List<Vector3>();
            float[] heights = { 0.856f, 0.873f, 0.902f, 0.972f, 1.005f, 1.027f, 1.043f };
            float[] scales = { 0.56f, 0.84f, 0.98f, 1f, 0.91f, 0.70f, 0.32f };
            for (int i = 0; i <= 20; i++)
            {
                float t = i / 20f;
                float y = Mathf.Lerp(0.869f, 1.033f, t);
                int segment = 0;
                while (segment < heights.Length - 2 && y > heights[segment + 1]) segment++;
                float scale = Mathf.Lerp(scales[segment], scales[segment + 1],
                    Mathf.InverseLerp(heights[segment], heights[segment + 1], y));
                seam.Add(new Vector3(0.220f + 0.003f * Mathf.Sin(t * Mathf.PI),
                    y, 0.049f + 0.038f * scale));
            }
            Cord(seam, 0.001f, p => TorsoWeight(p.y));
        }

        private static Vector3 M35StudySurface(float row, float angle)
        {
            int low = Mathf.Min(Mathf.FloorToInt(row), HelmetY.Length - 2);
            float t = row - low;
            Vector3 a = HelmetSurface(low, angle);
            Vector3 b = HelmetSurface(low + 1, angle);
            Vector3 before = low == 0 ? 2 * a - b : HelmetSurface(low - 1, angle);
            Vector3 after = low + 2 == HelmetY.Length ? 2 * b - a : HelmetSurface(low + 2, angle);
            Vector3 point = SmoothProfile(before, a, b, after, t);

            float fore = Mathf.Cos(angle);
            float skirt = Ease(6.1f, 9, row);
            float nape = Ease(-0.25f, 0.95f, -fore);
            float edgeHeight = 1.650f + 0.048f * Ease(0.30f, 0.59f, fore) +
                0.017f * Ease(0.56f, 1, fore) - 0.022f * nape;
            point.x += Mathf.Sin(angle) * ((0.002f + 0.006f * nape) * skirt - 0.006f * Bell(row - 6.7f, 0.95f));
            point.y += skirt * (edgeHeight - HelmetSurface(9, angle).y);
            point.z += skirt * 0.003f * nape;

            float tBrow = Mathf.InverseLerp(4.5f, 9, row);
            float brow = Ease(0.53f, 0.95f, fore);
            if (tBrow > 0 && brow > 0)
            {
                // Continue the dome's slope into a short curl without a flat shelf or a ridge at the join.
                Vector3 root = SmoothProfile(HelmetSurface(3, angle), HelmetSurface(4, angle),
                    HelmetSurface(5, angle), HelmetSurface(6, angle), 0.5f);
                Vector2 start = new Vector2(root.y, root.z);
                Vector2 shoulder = start + new Vector2(-0.015f, 0.003f * fore);
                Vector2 bend = new Vector2(edgeHeight + 0.007f, 0.004f + 0.132f * fore);
                Vector2 tip = new Vector2(edgeHeight, 0.004f + 0.145f * fore);
                float s = 1 - tBrow;
                Vector2 peak = s * s * s * start + 3 * s * s * tBrow * shoulder +
                    3 * s * tBrow * tBrow * bend + tBrow * tBrow * tBrow * tip;
                point.y = Mathf.Lerp(point.y, peak.x, brow);
                point.z = Mathf.Lerp(point.z, peak.y, brow);
            }
            point.x *= 1.08f;
            point.z = 0.004f + (point.z - 0.004f) * 1.05f;
            point.y += 0.003f;
            return point;
        }

        private static Vector3 SmoothProfile(Vector3 before, Vector3 start, Vector3 end, Vector3 after, float t)
        {
            Vector3 rise = end - start;
            Vector3 startTangent = 0.5f * (end - before) - rise;
            Vector3 endTangent = 0.5f * (after - start) - rise;
            return Vector3.Lerp(start, end, t) + t * (1 - t) * Vector3.Lerp(startTangent, -endTangent, t);
        }

        private void NraOfficerVisor()
        {
            float[] sweep = { 0, 0.28f, 0.63f, 0.93f, 1, 0.97f, 0.63f, 0 };
            float[] thickness = { 0, 0, 0, 0, 0.0014f, 0.0032f, 0.0036f, 0.0036f };
            BoneWeight binding = Weight("Head", "Head", 0);
            int first = vertices.Count;
            for (int row = 0; row < sweep.Length; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float u = col / (float)Sides;
                    float a = Mathf.Lerp(-1.52f, 1.52f, u);
                    float center = Mathf.Cos(a);
                    float t = sweep[row], lip = t * Mathf.Pow(center, 0.70f);
                    Vector3 join = NraCapPoint(1.11f + 0.29f * center, a) -
                        new Vector3(Mathf.Sin(a), 0, center) * 0.005f;
                    float x = join.x + Mathf.Sin(a) * (0.008f + 0.004f * center) * lip;
                    float y = join.y - 0.020f * lip + 0.008f * lip * center * center +
                        0.004f * Mathf.Sin(t * Mathf.PI) * center - thickness[row];
                    float z = join.z + 0.040f * lip;
                    Vertex(new Vector3(x, y, z), new Vector2(u, t), binding);
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p, p + 1, p + Sides + 1, p + Sides + 2);
                    }
                }
        }

        internal void InfantryHelmetBadge()
        {
            const int steps = 12;
            int first = vertices.Count;
            for (int row = 0; row <= steps; row++)
                for (int col = 0; col <= steps; col++)
                {
                    float u = col / (float)steps, v = row / (float)steps;
                    float shellRow = Mathf.Lerp(4.455f, 2.455f, v);
                    float halfWidth = M35StudySurface(shellRow, Mathf.PI * 0.5f).x;
                    float angle = Mathf.Asin((u - 0.5f) * 0.049f / halfWidth);
                    Vector3 p = M35StudySurface(shellRow, angle);
                    Vertex(p + Vector3.forward * 0.0009f, new Vector2(u, v), Weight("Head", "Head", 0));
                    if (row > 0 && col < steps)
                    {
                        int vertex = first + (row - 1) * (steps + 1) + col;
                        Quad(vertex + 1, vertex, vertex + steps + 2, vertex + steps + 1);
                    }
                }
        }

        internal void NraSleevePatch()
        {
            Vector3 shoulder = Bone("L UpperArm");
            float side = Mathf.Sign(shoulder.x);
            shoulder.x -= side * 0.035f;
            Vector3 arm = Bone("L Forearm") - shoulder;
            Vector3 along = arm.normalized;
            Vector3 across = Vector3.Cross(along, Vector3.forward).normalized;
            Vector3 front = Vector3.Cross(across, along);
            Vector3 outside = Vector3.ProjectOnPlane(side * Vector3.right + 0.22f * Vector3.forward, along);
            float centerAngle = Mathf.Atan2(Vector3.Dot(outside, front), Vector3.Dot(outside, across));

            int first = vertices.Count;
            const int steps = 12;
            for (int row = 0; row <= steps; row++)
                for (int col = 0; col <= steps; col++)
                {
                    float u = col / (float)steps, v = row / (float)steps;
                    float t = 0.266f + (0.5f - v) * 0.060f * 0.52f / arm.magnitude;
                    float radius = SleeveRadius(t);
                    float angle = centerAngle + (u - 0.5f) * 0.046f / radius;
                    Vector3 radial = across * Mathf.Cos(angle) + front * Mathf.Sin(angle);
                    float lift = radius + SleeveDrape(t, angle, true) + 0.0016f;
                    BoneWeight binding = t < 0.2f ?
                        Weight("Spine2", "L UpperArm", Mathf.SmoothStep(0, 1, t / 0.2f)) :
                        Weight("L UpperArm", "L Forearm", Ease(0.36f, 0.68f, t));
                    Vertex(shoulder + arm * (t / 0.52f) + radial * lift, new Vector2(u, v), binding);
                    if (row > 0 && col < steps)
                    {
                        int p = first + (row - 1) * (steps + 1) + col;
                        Quad(p + 1, p, p + steps + 2, p + steps + 1);
                    }
                }
        }

        private Vector3 PackPoint(float angle, float y, float swelling)
        {
            float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
            return new Vector3(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.60f) * 0.162f * swelling,
                y, Mathf.Lerp(-0.160f, -0.196f, Mathf.InverseLerp(1.13f, 1.46f, y)) +
                Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), 0.56f) * 0.075f * swelling);
        }

        internal void InfantryPack()
        {
            float[] heights = { 1.112f, 1.126f, 1.145f, 1.19f, 1.33f, 1.402f, 1.426f, 1.443f };
            float[] sizes = { 0, 0.86f, 0.97f, 1f, 0.975f, 0.927f, 0.862f, 0 };
            BoneWeight binding = TorsoWeight(1.27f);
            int first = vertices.Count;
            for (int row = 0; row < heights.Length; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float u = col / (float)Sides, a = u * 2 * Mathf.PI;
                    float swell = sizes[row] * (1 + 0.024f * Mathf.Sin(a * 3 + row * 0.7f));
                    Vertex(PackPoint(a, heights[row], swell), new Vector2(u, row / (float)(heights.Length - 1)), binding);
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }
            var seam = new List<Vector3>();
            for (int col = 0; col <= Sides; col++)
            {
                float a = col / (float)Sides * 2 * Mathf.PI;
                seam.Add(PackPoint(a, heights[5], sizes[5] * (1 + 0.024f * Mathf.Sin(a * 3 + 5 * 0.7f))));
            }
            Cord(seam, 0.0017f, _ => binding);
        }

        private Vector3 PackWebbingPoint(int side, float distance, float across)
        {
            float x = side * Mathf.Lerp(0.163f, 0.167f, Mathf.Clamp01(distance)) + across;
            const float shoulder = 1.410f;
            if (distance <= 1)
            {
                float y = Mathf.Lerp(1.065f, shoulder, distance);
                return new Vector3(x, y, Front(x, y) + 0.009f + PocketClearance(x, y));
            }
            float t = distance - 1;
            if (t <= 1)
            {
                float z = Mathf.Lerp(Front(x, shoulder) + 0.009f, Back(x, shoulder) - 0.014f, t);
                float low = shoulder, high = 1.515f;
                for (int i = 0; i < 10; i++)
                {
                    float sample = (low + high) * 0.5f;
                    Profile(sample, out float width, out _);
                    if (Mathf.Abs(x) <= width && Back(x, sample) <= z && Front(x, sample) >= z) low = sample;
                    else high = sample;
                }
                return new Vector3(x, low + 0.004f * Mathf.Sin(Mathf.PI * t), z);
            }
            float back = Mathf.InverseLerp(2, 3, distance);
            return new Vector3(Mathf.Lerp(x, side * 0.122f + across, back),
                Mathf.Lerp(shoulder, 1.28f, back), Mathf.Lerp(Back(x, shoulder) - 0.014f, -0.217f, back));
        }

        private static float PocketClearance(float x, float y)
        {
            float across = 1 - Ease(0.051f, 0.075f, Mathf.Abs(Mathf.Abs(x) - 0.117f));
            float body = Ease(1.207f, 1.251f, y) * (1 - Ease(1.313f, 1.361f, y));
            float flap = Ease(1.298f, 1.327f, y) * (1 - Ease(1.358f, 1.379f, y));
            return across * Mathf.Max(0.012f * body, 0.016f * flap);
        }

        internal void InfantryPackWebbing()
        {
            const int steps = 36, columns = 8;
            foreach (int side in new[] { -1, 1 })
            {
                int first = vertices.Count;
                for (int row = 0; row <= steps * 3; row++)
                    for (int col = 0; col <= columns; col++)
                    {
                        float t = row / (float)steps, u = col / (float)columns;
                        Vector3 p = PackWebbingPoint(side, t, (u - 0.5f) * 0.035f);
                        Vertex(p, new Vector2(u * 0.20f, t), TorsoWeight(p.y));
                        if (row > 0 && col < columns)
                        {
                            int previous = first + (row - 1) * (columns + 1) + col;
                            Quad(previous + 1, previous, previous + columns + 2, previous + columns + 1);
                        }
                    }
            }
        }

        internal void InfantryPackBuckles()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var loop = new List<Vector3>();
                foreach (Vector2 end in new[] { new Vector2(0.27f, -0.016f), new Vector2(0.27f, 0.016f),
                    new Vector2(0.38f, 0.016f), new Vector2(0.38f, -0.016f), new Vector2(0.27f, -0.016f) })
                    loop.Add(PackWebbingPoint(side, end.x, end.y) + Vector3.forward * 0.0035f);
                Cord(loop, 0.0025f, p => TorsoWeight(p.y));
            }
        }
    }
}
