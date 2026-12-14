using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shanhe.Editor
{
    internal sealed partial class NraUniformMesh
    {
        private readonly Transform root;
        private readonly Transform[] bones;
        private readonly bool officer;
        private readonly bool infantryStudy;
        private bool IsStudy => officer || infantryStudy;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<BoneWeight> weights = new List<BoneWeight>();
        private readonly List<int> triangles = new List<int>();
        private const int Sides = 48;
        private const float CuffBack = 0.055f;
        private const float ChestPocketCenterY = 1.283f;
        private static readonly float[] Heights = { 0.79f, 0.805f, 0.85f, 0.9f, 0.96f, 1.02f, 1.07f,
            1.12f, 1.18f, 1.24f, 1.3f, 1.36f, 1.41f, 1.45f, 1.49f, 1.515f };
        private static readonly float[] Widths = { 0.205f, 0.208f, 0.203f, 0.197f, 0.187f, 0.179f, 0.178f,
            0.184f, 0.197f, 0.216f, 0.23f, 0.238f, 0.235f, 0.225f, 0.145f, 0.077f };
        private static readonly float[] Depths = { 0.125f, 0.126f, 0.127f, 0.13f, 0.127f, 0.12f, 0.115f,
            0.122f, 0.137f, 0.144f, 0.147f, 0.138f, 0.119f, 0.099f, 0.078f, 0.068f };
        private static readonly float[] HelmetY = { 1.819f, 1.813f, 1.799f, 1.779f, 1.755f, 1.729f, 1.703f, 1.681f, 1.664f, 1.66f };
        private static readonly float[] HelmetX = { 0.001f, 0.038f, 0.068f, 0.087f, 0.096f, 0.1f, 0.101f, 0.102f, 0.107f, 0.115f };
        private static readonly float[] HelmetZ = { 0.002f, 0.048f, 0.083f, 0.105f, 0.118f, 0.123f, 0.123f, 0.124f, 0.135f, 0.143f };
        private static readonly float[] CapY = { 1.699f, 1.705f, 1.737f, 1.749f, 1.785f, 1.798f, 1.801f, 1.801f };
        private static readonly float[] CapX = { 0.096f, 0.101f, 0.103f, 0.109f, 0.125f, 0.120f, 0.100f, 0 };
        private static readonly float[] CapZ = { 0.104f, 0.111f, 0.114f, 0.122f, 0.137f, 0.130f, 0.112f, 0 };
        private static readonly Vector3[] NraCapProfile =
        {
            new Vector3(0.096f, 1.699f, 0.104f), new Vector3(0.101f, 1.705f, 0.111f),
            new Vector3(0.102f, 1.735f, 0.114f), new Vector3(0.110f, 1.749f, 0.121f),
            new Vector3(0.125f, 1.761f, 0.132f), new Vector3(0.131f, 1.773f, 0.139f),
            new Vector3(0.127f, 1.786f, 0.137f), new Vector3(0.112f, 1.797f, 0.123f),
            new Vector3(0.088f, 1.809f, 0.098f), new Vector3(0.052f, 1.816f, 0.057f)
        };

        internal NraUniformMesh(Transform root, Transform[] bones, bool officer = false, bool infantryStudy = false)
        {
            this.root = root;
            this.bones = bones;
            this.officer = officer;
            this.infantryStudy = infantryStudy;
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
                for (int side = 0; side <= Sides; side++)
                {
                    float angle = side * Mathf.PI * 2 / Sides;
                    Vertex(CoatSurface(angle, y), new Vector2(side / (float)Sides, y * 1.2f), TorsoWeight(y));
                    if (row > 0 && side < Sides)
                    {
                        int a = first + (row - 1) * (Sides + 1) + side;
                        Quad(a + 1, a, a + Sides + 2, a + Sides + 1);
                    }
                }
            }
            if (IsStudy) TunicHem();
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
                float radius = SleeveRadius(t);
                float elbowFold = Mathf.Exp(-Mathf.Pow((t - 0.56f) / 0.22f, 2));
                float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.36f, 0.68f, t));
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col * Mathf.PI * 2 / Sides;
                    float crease = Mathf.Sin(a * 7 + t * 38) * 0.0015f +
                        Mathf.Sin(t * 48 + Mathf.Sin(a) * 2.4f) * 0.005f * elbowFold *
                        (0.35f + 0.65f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(a)), 2));
                    if (IsStudy) crease = SleeveDrape(t, a, side == "L");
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

        private static float SleeveRadius(float t) =>
            Mathf.Lerp(0.069f, 0.038f, t) * Mathf.Lerp(0.65f, 1, Mathf.SmoothStep(0, 1, t / 0.15f)) +
            0.004f * Mathf.Exp(-Mathf.Pow((t - 0.42f) / 0.25f, 2));

        internal void Trousers(bool tailoredThighs = false)
        {
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 hip = Bone(side + " Thigh");
                Vector3 knee = Bone(side + " Calf");
                Vector3 ankle = Bone(side + " Foot");
                Vector3 cuff = Vector3.Lerp(ankle, knee, Mathf.InverseLerp(ankle.y, knee.y, 0.44f));
                int first = vertices.Count;
                int rows = IsStudy ? 64 : 22;
                for (int row = 0; row <= rows; row++)
                {
                    float t = row / (float)rows;
                    Vector3 center = t < 0.58f ? Vector3.Lerp(hip + Vector3.up * 0.08f, knee, t / 0.58f) :
                        Vector3.Lerp(knee, cuff, (t - 0.58f) / 0.42f);
                    float width = Mathf.Lerp(0.115f, 0.058f, t);
                    float depth = Mathf.Lerp(0.133f, 0.055f, t);
                    if (officer)
                    {
                        float fullness = Bell(t - 0.31f, 0.24f);
                        width += (tailoredThighs ? 0.015f : 0.028f) * fullness;
                        depth += (tailoredThighs ? 0.006f : 0.012f) * fullness;
                        center.x += Mathf.Sign(hip.x) * (tailoredThighs ? 0.006f : 0.010f) * fullness;
                    }
                    else if (infantryStudy)
                    {
                        float fullness = Mathf.Exp(-Mathf.Pow((t - 0.48f) / 0.23f, 2));
                        width += (tailoredThighs ? 0.005f : 0.012f) * fullness;
                        depth += (tailoredThighs ? 0.004f : 0.008f) * fullness;
                    }
                    if (tailoredThighs)
                    {
                        float taper = Ease(0.09f, 0.26f, t) * (1 - Ease(0.55f, 0.73f, t));
                        float kneeTaper = Bell(t - 0.53f, 0.085f);
                        width -= taper * (officer ? 0.013f : 0.011f) + 0.005f * kneeTaper;
                        depth -= taper * (officer ? 0.017f : 0.013f) + 0.004f * kneeTaper;
                        if (officer)
                        {
                            float breechTaper = Bell(t - 0.47f, 0.093f);
                            width -= 0.010f * breechTaper;
                            depth -= 0.007f * breechTaper;
                        }
                    }
                    float wave = Mathf.Sin(t * 57) * 0.004f * Mathf.Sin(t * Mathf.PI);
                    BoneWeight binding = t < 0.25f ?
                        Weight("Pelvis", side + " Thigh", Mathf.SmoothStep(0, 1, t / 0.25f)) :
                        Weight(side + " Thigh", side + " Calf", Mathf.InverseLerp(0.44f, 0.69f, t));
                    for (int col = 0; col <= Sides; col++)
                    {
                        float angle = col * Mathf.PI * 2 / Sides;
                        float fold = Mathf.Cos(angle * 7 + t * 25) * 0.004f;
                        float drape = IsStudy ? TrouserDrape(t, angle, side == "L", tailoredThighs) : wave + fold;
                        Vector3 point = center + new Vector3(Mathf.Sin(angle) * (width + drape), 0,
                            Mathf.Cos(angle) * (depth + drape));
                        if (IsStudy)
                        {
                            float inside = Ease(0.745f, 0.789f, point.y);
                            if (inside > 0)
                            {
                                Profile(point.y, out float coatWidth, out _);
                                Vector3 covered = point;
                                covered.x = Mathf.Clamp(covered.x, -coatWidth + 0.008f, coatWidth - 0.008f);
                                covered.z = Mathf.Clamp(covered.z, Back(covered.x, point.y) + 0.008f,
                                    Front(covered.x, point.y) - 0.008f);
                                point = Vector3.Lerp(point, covered, inside);
                            }
                        }
                        Vertex(point,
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
                Vector3 forward = infantryStudy
                    ? Vector3.ProjectOnPlane(Bone(side + " Toe0") - ankle, Vector3.up).normalized
                    : Vector3.forward;
                Vector3 across = Vector3.Cross(Vector3.up, forward);
                float inward = -Mathf.Sign(ankle.x);
                int first = vertices.Count;
                int rows = infantryStudy ? 108 : 36;
                for (int row = 0; row <= rows; row++)
                {
                    float t = row / (float)rows;
                    float y = Mathf.Lerp(0.09f, 0.455f, t);
                    Vector3 center = Vector3.Lerp(ankle, knee, Mathf.InverseLerp(ankle.y, knee.y, y));
                    center.y = y;
                    float radius = Mathf.Lerp(0.05f, 0.066f, Mathf.Sin(t * Mathf.PI * 0.65f));
                    BoneWeight binding = Weight(side + " Foot", side + " Calf", Mathf.InverseLerp(0.1f, 0.22f, y));
                    for (int col = 0; col <= Sides; col++)
                    {
                        float u = col / (float)Sides;
                        float a = u * Mathf.PI * 2;
                        Vector2 section;
                        if (infantryStudy)
                            section = StudyCalfSection(t, a, u, inward);
                        else
                        {
                            float ridge = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((t * 10 - u) * Mathf.PI * 2), 8) * 0.002f;
                            section = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (radius + ridge);
                        }
                        Vertex(center + across * section.x + forward * section.y, new Vector2(u, t * 1.5f), binding);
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

        internal void OfficerBootFeet(bool sole)
        {
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 ankle = Bone(side + " Foot");
                Vector3 forward = Vector3.ProjectOnPlane(Bone(side + " Toe0") - ankle, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                int first = vertices.Count;
                const int upperRows = 36, soleRows = 4;
                for (int row = 0; row <= (sole ? soleRows : upperRows); row++)
                    for (int col = 0; col <= Sides; col++)
                    {
                        float u = col / (float)Sides, t = row / (float)(sole ? soleRows : upperRows);
                        float z, x, y;
                        if (sole)
                        {
                            float a = u * 2 * Mathf.PI;
                            z = Mathf.Lerp(BootHeel, BootToe, 0.5f + 0.5f * Mathf.Cos(a));
                            float outline = row == 0 ? 0.97f : row == soleRows ? 1f : 1.06f;
                            x = Mathf.Sign(Mathf.Sin(a)) * BootHalfWidth(z) * outline;
                            float arch = Bell(z - 0.012f, 0.037f) * 0.012f;
                            y = Mathf.Lerp(0.010f + arch, BootWelt(z) + 0.001f, t);
                        }
                        else
                        {
                            z = Mathf.Lerp(BootHeel, BootToe, t);
                            x = Mathf.Cos(u * Mathf.PI) * BootHalfWidth(z);
                            y = BootUpperHeight(x, z);
                        }
                        Vector3 p = ankle + forward * z + right * x;
                        p.y = y;
                        Vertex(p, new Vector2(u, t), BootWeight(side, z));
                        if (row > 0 && col < Sides)
                        {
                            int previous = first + (row - 1) * (Sides + 1) + col;
                            Quad(previous + 1, previous, previous + Sides + 2, previous + Sides + 1);
                        }
                    }
                if (sole)
                {
                    int center = vertices.Count;
                    Vector3 bottom = ankle + forward * 0.02f;
                    bottom.y = 0.022f;
                    Vertex(bottom, new Vector2(0.5f, 0), BootWeight(side, 0.02f));
                    for (int col = 0; col < Sides; col++)
                    {
                        triangles.Add(center);
                        triangles.Add(first + col + 1);
                        triangles.Add(first + col);
                    }
                }
            }
        }

        internal void OfficerBootShafts()
        {
            const int shaftRows = 48;
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 ankle = Bone(side + " Foot");
                Vector3 knee = Bone(side + " Calf");
                int first = vertices.Count;
                for (int row = 0; row <= shaftRows + 2; row++)
                    for (int col = 0; col <= Sides; col++)
                    {
                        float t = Mathf.Clamp01(row / (float)shaftRows);
                        float y = Mathf.Lerp(0.086f, 0.47f, t) - (row == shaftRows + 2 ? 0.011f : 0);
                        Vector3 center = Vector3.Lerp(ankle, knee, Mathf.InverseLerp(ankle.y, knee.y, y));
                        center.y = y;
                        float a = col / (float)Sides * (2 * Mathf.PI);
                        float front = 0.22f + 0.78f * Bell(Mathf.DeltaAngle(0, a * Mathf.Rad2Deg), 83f);
                        float crease = t - Mathf.Sin(a + (side == "L" ? 0.3f : -0.3f)) * 0.06f;
                        float ankleFold = front * (0.008f * Pleat(crease - 0.055f, 0.035f) +
                            0.006f * Pleat(crease - 0.16f, 0.044f) + 0.004f * Pleat(crease - 0.25f, 0.057f));
                        float cuff = 0.003f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.94f, 1, t)) -
                            (row > shaftRows ? 0.004f : 0);
                        float width = Mathf.Lerp(0.048f, 0.068f, Mathf.SmoothStep(0, 1, t)) + ankleFold + cuff;
                        float depth = width + Mathf.Lerp(0.011f, 0.002f, t);
                        Vertex(center + new Vector3(Mathf.Sin(a) * width, 0, Mathf.Cos(a) * depth),
                            new Vector2(col / (float)Sides, t),
                            Weight(side + " Foot", side + " Calf", Mathf.InverseLerp(0.1f, 0.22f, y)));
                        if (row > 0 && col < Sides)
                        {
                            int p = first + (row - 1) * (Sides + 1) + col;
                            Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                        }
                    }
            }
        }

        internal void InfantryBootDetails()
        {
            foreach (string side in new[] { "L", "R" })
            {
                Vector3 ankle = Bone(side + " Foot");
                Vector3 forward = Vector3.ProjectOnPlane(Bone(side + " Toe0") - ankle, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 LacePoint(float x, float z)
                {
                    Vector3 point = ankle + right * x + forward * z;
                    point.y = BootUpperHeight(x, z) + 0.0022f;
                    return point;
                }
                BoneWeight FootBinding(Vector3 point)
                {
                    float z = Vector3.Dot(point - ankle, forward);
                    return BootWeight(side, z);
                }
                var lace = new List<Vector3>();
                for (int i = 0; i < 6; i++)
                {
                    float z = Mathf.Lerp(0.015f, 0.115f, i / 5f);
                    float width = Mathf.Lerp(0.018f, 0.022f, i / 5f);
                    lace.Add(LacePoint((i % 2 == 0 ? -1 : 1) * width, z));
                    lace.Add(LacePoint((i % 2 == 0 ? 1 : -1) * width, z + 0.008f));
                }
                Cord(lace, 0.0015f, FootBinding);
                var toeSeam = new List<Vector3>();
                for (int i = 0; i <= 16; i++)
                {
                    float u = Mathf.Lerp(-1, 1, i / 16f);
                    toeSeam.Add(LacePoint(u * 0.035f, 0.134f + 0.006f * u * u));
                }
                Cord(toeSeam, 0.0008f, FootBinding);
            }
        }

        private static float CapHalfWidth(int row, bool opposing) =>
            opposing ? CapX[row] * 0.94f : NraCapProfile[row].x;

        private static Vector3 CapPoint(int row, float angle, bool opposing)
        {
            float front = Mathf.Cos(angle);
            float forehead = Mathf.Max(0, front);
            float clearance = forehead * forehead * Mathf.Lerp(0.027f, 0, Mathf.InverseLerp(2, 4, row));
            if (opposing)
                return new Vector3(Mathf.Sin(angle) * CapHalfWidth(row, true),
                    CapY[row] + Mathf.InverseLerp(2, 5, row) * (front * 0.014f + 0.007f),
                    0.004f + front * CapZ[row] + clearance);
            return NraCapPoint(row, angle);
        }

        private static Vector3 NraCapRing(float row)
        {
            int low = Mathf.Min(Mathf.FloorToInt(row), NraCapProfile.Length - 2);
            return SmoothProfile(NraCapProfile[Mathf.Max(0, low - 1)], NraCapProfile[low],
                NraCapProfile[low + 1], NraCapProfile[Mathf.Min(low + 2, NraCapProfile.Length - 1)], row - low);
        }

        private static Vector3 NraCapPoint(float row, float angle)
        {
            Vector3 ring = NraCapRing(row);
            float front = Mathf.Cos(angle), side = Mathf.Abs(Mathf.Sin(angle));
            float crown = Mathf.InverseLerp(2, 5, row);
            float turn = Mathf.Abs(Mathf.DeltaAngle(0, angle * Mathf.Rad2Deg));
            float folds = Pleat(turn - 44 - (row - 3) * 9, 10) +
                0.85f * Pleat(turn - 95 + (row - 3) * 6, 12) +
                0.76f * Pleat(turn - 148 - (row - 3) * 7, 11);
            float crease = 0.012f * Bell(row - 3.85f, 1.40f) * Ease(12, 30, turn) * folds;
            float frontGather = Ease(3.2f, 4.4f, row) * (1 - Ease(5.65f, 6.65f, row)) * Ease(3, 14, turn);
            crease += 0.0065f * frontGather * Pleat(turn - 21 + 10 * (row - 5), 7.5f);
            float droop = (0.013f * crown + 0.006f * Bell(row - 3.7f, 2.4f)) * side * side;
            float forehead = Mathf.Max(0, front);
            float foreAftPitch = (0.11f + 0.09f * crown) * front * ring.z;
            float hairClearance = 0.026f * Mathf.Max(0, -front) * (1 - Ease(1, 4, row));
            float clearance = forehead * forehead * Mathf.Lerp(0.027f, 0, Mathf.InverseLerp(2, 4, row));
            return new Vector3(Mathf.Sin(angle) * (ring.x + crease),
                ring.y + foreAftPitch - droop,
                0.004f + front * (ring.z + crease) + clearance - 0.016f * crown - hairClearance);
        }

        internal void OfficerCap(bool opposing)
        {
            int first = vertices.Count;
            const int crownSubdivisions = 4;
            int sides = opposing ? Sides : Sides * 2;
            int rows = opposing ? CapY.Length - 1 : (NraCapProfile.Length - 1) * crownSubdivisions + 1;
            for (int row = 0; row < rows; row++)
                for (int col = 0; col <= sides; col++)
                {
                    float angle = col * Mathf.PI * 2 / sides;
                    Vector3 point = opposing ? CapPoint(row, angle, true) : NraCapPoint(row / (float)crownSubdivisions, angle);
                    Vertex(point, new Vector2(col / (float)sides, row / (float)rows), Weight("Head", "Head", 0));
                    if (row > 0 && col < sides)
                    {
                        int p = first + (row - 1) * (sides + 1) + col;
                        Quad(p + 1, p, p + sides + 2, p + sides + 1);
                    }
                }
            int top = vertices.Count;
            Vertex(new Vector3(0, opposing ? CapY[7] + 0.007f : 1.820f, opposing ? 0.004f : -0.012f),
                new Vector2(0.5f, 1), Weight("Head", "Head", 0));
            int rim = first + (rows - 1) * (sides + 1);
            for (int col = 0; col < sides; col++)
            {
                triangles.Add(top);
                triangles.Add(rim + col);
                triangles.Add(rim + col + 1);
            }
        }

        internal void OfficerVisor(bool opposing)
        {
            if (!opposing)
            {
                NraOfficerVisor();
                return;
            }
            const int segments = 32;
            int first = vertices.Count;
            for (int row = 0; row <= 4; row++)
                for (int col = 0; col <= segments; col++)
                {
                    float angle = Mathf.Lerp(-1.50f, 1.50f, col / (float)segments);
                    float outer = row == 1 || row == 2 ? 1 : 0;
                    float center = Mathf.Max(0, Mathf.Cos(angle));
                    float dip = outer * Mathf.Sqrt(center);
                    Vertex(new Vector3(Mathf.Sin(angle) * (0.096f + dip * 0.019f),
                        1.709f - dip * 0.014f - (row == 2 || row == 3 ? 0.004f : 0),
                        0.004f + center * (0.111f + center * 0.023f) + dip * 0.048f),
                        new Vector2(col / (float)segments, outer), Weight("Head", "Head", 0));
                    if (row > 0 && col < segments)
                    {
                        int p = first + (row - 1) * (segments + 1) + col;
                        Quad(p, p + 1, p + segments + 1, p + segments + 2);
                    }
                }
        }

        internal void OfficerCapBand(bool opposing)
        {
            int first = vertices.Count;
            var welt = new List<Vector3>();
            for (int row = 0; row <= 1; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float a = opposing ? col * Mathf.PI * 2 / Sides :
                        Mathf.Lerp(-1.46f, 1.46f, col / (float)Sides);
                    Vector3 outward = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    float taper = opposing ? 1 : 1 - Ease(1.20f, 1.46f, Mathf.Abs(a)) * 0.55f;
                    Vector3 band = Vector3.Lerp(CapPoint(1, a, opposing), CapPoint(2, a, opposing),
                        opposing ? (row == 0 ? 0.05f : 0.53f) : (row == 0 ? 0.43f : 0.43f + 0.28f * taper))
                        + outward * (opposing ? 0.002f : 0.0038f * taper);
                    Vertex(band, new Vector2(col / (float)Sides, row), Weight("Head", "Head", 0));
                    if (row > 0) welt.Add(band);
                    if (row > 0 && col < Sides)
                    {
                        int p = first + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }
            Cord(welt, opposing ? 0.0018f : 0.0012f, p => Weight("Head", "Head", 0));
        }

        private static float NraCapBandTopRow(float angle) => 2 + 1.03f * Ease(0.21f, 0.90f, Mathf.Cos(angle));

        internal void OfficerCapClothBand()
        {
            const int rows = 8;
            int first = vertices.Count;
            for (int row = 0; row <= rows; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float u = col / (float)Sides, a = u * Mathf.PI * 2;
                    float profileRow = Mathf.Lerp(1, NraCapBandTopRow(a), row / (float)rows);
                    Vector3 radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    Vector3 band = NraCapPoint(profileRow, a) + radial * 0.0012f;
                    Vertex(band, new Vector2(u, profileRow / NraCapProfile.Length), Weight("Head", "Head", 0));
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }
        }

        internal void OfficerCapWelts()
        {
            foreach (int row in new[] { 2, 5 })
            {
                var edge = new List<Vector3>();
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col * Mathf.PI * 2 / Sides;
                    Vector3 radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    float profileRow = row == 2 ? NraCapBandTopRow(a) : row;
                    edge.Add(NraCapPoint(profileRow, a) + radial * 0.0007f);
                }
                Cord(edge, 0.0012f, _ => Weight("Head", "Head", 0));
            }
        }

        internal void OfficerCapBadge(bool opposing)
        {
            if (!opposing)
            {
                const int steps = 16;
                const float yCenter = 1.768f;
                const float radius = 0.027f;
                int start = vertices.Count;
                for (int row = 0; row <= steps; row++)
                    for (int col = 0; col <= steps; col++)
                    {
                        float u = col / (float)steps, v = row / (float)steps;
                        float x = (u - 0.5f) * radius * 2;
                        float yPoint = yCenter + (v - 0.5f) * radius * 2;
                        Vertex(new Vector3(x, yPoint, CapBadgeDepth(x, yPoint, false) + 0.003f),
                            new Vector2(u, v), Weight("Head", "Head", 0));
                        if (row > 0 && col < steps)
                        {
                            int p = start + (row - 1) * (steps + 1) + col;
                            Quad(p + 1, p, p + steps + 2, p + steps + 1);
                        }
                    }
                return;
            }
            int first = vertices.Count;
            float y = 1.765f;
            Vector3 center = new Vector3(0, y, CapBadgeDepth(0, y, opposing) + 0.0035f);
            BoneWeight binding = Weight("Head", "Head", 0);
            Vertex(center, new Vector2(0.5f, 0.5f), binding);
            const int points = 10;
            for (int i = 0; i <= points; i++)
            {
                float a = i * 2 * Mathf.PI / points;
                float r = i % 2 == 0 ? 0.014f : 0.006f;
                Vector2 edge = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
                Vertex(new Vector3(edge.x, y + edge.y, CapBadgeDepth(edge.x, y + edge.y, opposing) + 0.002f),
                    edge / (r * 2) + Vector2.one * 0.5f, binding);
                if (i > 0)
                {
                    triangles.Add(first);
                    triangles.Add(first + i + 1);
                    triangles.Add(first + i);
                }
            }
        }

        private static float CapBadgeDepth(float x, float y, bool opposing)
        {
            if (!opposing)
            {
                Vector3 At(float row) => NraCapPoint(row, Mathf.Asin(x / NraCapRing(row).x));
                Vector3 lower = At(0);
                for (float row = 0.125f; row <= NraCapProfile.Length - 1; row += 0.125f)
                {
                    Vector3 upper = At(row);
                    if (upper.y >= y) return Mathf.Lerp(lower.z, upper.z, Mathf.InverseLerp(lower.y, upper.y, y));
                    lower = upper;
                }
                throw new InvalidOperationException("Officer cap badge lies above the cap face.");
            }
            const int rows = 6;
            for (int row = 1; row < rows; row++)
            {
                float a = Mathf.Asin(x / CapHalfWidth(row, opposing));
                Vector3 high = CapPoint(row, a, opposing);
                if (high.y < y) continue;
                Vector3 low = CapPoint(row - 1, a, opposing);
                return Mathf.Lerp(low.z, high.z, Mathf.InverseLerp(low.y, high.y, y));
            }
            throw new InvalidOperationException("Officer cap badge lies above the cap face.");
        }

        internal void Helmet(bool type90 = false)
        {
            bool m35Study = infantryStudy && !type90;
            int subdivisions = m35Study ? 3 : 1;
            int lastRow = (HelmetY.Length - 1) * subdivisions;
            Vector3 Surface(int row, float a) => m35Study ? M35StudySurface(row / (float)subdivisions, a) :
                HelmetSurface(row, a, type90);
            int first = vertices.Count;
            for (int row = 0; row <= lastRow; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col * Mathf.PI * 2 / Sides;
                    Vertex(Surface(row, a),
                        new Vector2(col / (float)Sides, row / (float)lastRow), Weight("Head", "Head", 0));
                    if (row > 0 && col < Sides)
                    {
                        int p = first + (row - 1) * (Sides + 1) + col;
                        Quad(p, p + 1, p + Sides + 1, p + Sides + 2);
                    }
                }
            int crown = vertices.Count;
            Vertex(new Vector3(0, HelmetY[0] + (m35Study ? 0.003f : 0), 0.004f),
                new Vector2(0.5f, 0), Weight("Head", "Head", 0));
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
                int p = first + lastRow * (Sides + 1) + col;
                Quad(p, p + outerCount, p + 1, p + outerCount + 1);
            }
            var rim = new List<Vector3>();
            for (int col = 0; col <= Sides; col++)
                rim.Add(Surface(lastRow, col * Mathf.PI * 2 / Sides));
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
            if (IsStudy)
            {
                StudyBelt();
                return;
            }
            int first = vertices.Count;
            for (int row = 0; row < 2; row++)
                for (int col = 0; col <= Sides; col++)
                {
                    float a = col * Mathf.PI * 2 / Sides;
                    float y = 1.047f + row * 0.047f;
                    Vertex(new Vector3(Mathf.Sin(a) * 0.184f, y, Mathf.Cos(a) * 0.127f - 0.012f),
                        new Vector2(col / (float)Sides * 3, row), TorsoWeight(1.07f));
                    if (row > 0 && col < Sides)
                    {
                        int p = first + col;
                        Quad(p + 1, p, p + Sides + 2, p + Sides + 1);
                    }
                }

        }

        private Vector2 ShoulderStrapAcrossCoat(float t, float u, bool mirrored)
        {
            float across = (u - 0.5f) * 0.038f;
            float direction = mirrored ? -1 : 1;
            return new Vector2(direction * Mathf.Lerp(0.13f, -0.15f, t) + across * 0.75f,
                Mathf.Lerp(IsStudy ? 1.072f : 1.115f, 1.43f, t) + direction * across * 0.66f);
        }

        private Vector3 ShoulderStrapFront(float t, float u, bool mirrored = false)
        {
            Vector2 point = ShoulderStrapAcrossCoat(t, u, mirrored);
            float x = point.x, y = point.y;
            if (IsStudy) return new Vector3(x, y, Front(x, y) + 0.0045f + PocketClearance(x, y));
            float pocketX = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.073f, 0.05f, Mathf.Abs(x + 0.113f)));
            float pocketY = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.22f, 1.24f, y)) *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.38f, 1.35f, y));
            return new Vector3(x, y, Front(x, y) + 0.005f + pocketX * pocketY * 0.008f);
        }

        private Vector3 ShoulderStrapPoint(float distance, float u, bool mirrored = false)
        {
            if (distance <= 1) return ShoulderStrapFront(distance, u, mirrored);
            if (distance <= 2)
            {
                float t = distance - 1;
                Vector3 front = ShoulderStrapFront(1, u, mirrored);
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
            Vector2 point = ShoulderStrapAcrossCoat(3 - distance, u, mirrored);
            return new Vector3(point.x, point.y, Back(point.x, point.y) - 0.005f);
        }

        internal void ShoulderStrap(bool mirrored = false)
        {
            const int rowsPerSide = 32, columns = 8;
            int first = vertices.Count;
            for (int row = 0; row <= rowsPerSide * 3; row++)
                for (int col = 0; col <= columns; col++)
                {
                    float distance = row / (float)rowsPerSide;
                    float u = col / (float)columns;
                    Vector3 point = ShoulderStrapPoint(distance, u, mirrored);
                    Vertex(point, new Vector2(u, distance), TorsoWeight(point.y));
                    if (row > 0 && col < columns)
                    {
                        int p = first + (row - 1) * (columns + 1) + col;
                        Quad(p + 1, p, p + columns + 2, p + columns + 1);
                    }
                }
        }

        internal void ShoulderStrapBuckle(bool mirrored = false)
        {
            void Bar(float from, float to, float left, float right)
            {
                int first = vertices.Count;
                foreach (float t in new[] { from, to })
                    foreach (float u in new[] { left, right })
                    {
                        Vector3 point = ShoulderStrapFront(t, u, mirrored) + Vector3.forward * 0.0015f;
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

        internal void InfantryCrossHarness()
        {
            const int rowsPerSide = 32, columns = 8;
            foreach (int side in new[] { -1, 1 })
            {
                int first = vertices.Count;
                for (int row = 0; row <= rowsPerSide * 3; row++)
                    for (int col = 0; col <= columns; col++)
                    {
                        float distance = row / (float)rowsPerSide;
                        Vector3 point = ShoulderStrapPoint(distance, col / (float)columns);
                        float originalX = point.x;
                        point.x *= side;
                        if (side < 0 && distance < 1)
                            point.z += Front(point.x, point.y) - Front(originalX, point.y);
                        if (side > 0 && distance < 1)
                        {
                            float cross = Mathf.Exp(-Mathf.Pow((distance - 0.5f) / 0.11f, 2));
                            point.z += 0.004f * cross;
                        }
                        Vertex(point, new Vector2(col / (float)columns, distance), TorsoWeight(point.y));
                        if (row > 0 && col < columns)
                        {
                            int p = first + (row - 1) * (columns + 1) + col;
                            if (side > 0) Quad(p + 1, p, p + columns + 2, p + columns + 1);
                            else Quad(p, p + 1, p + columns + 1, p + columns + 2);
                        }
                    }
            }
        }

        internal void InfantryHarnessHardware()
        {
            foreach (int side in new[] { -1, 1 })
            {
                void Bar(float from, float to, float left, float right)
                {
                    int first = vertices.Count;
                    foreach (float t in new[] { from, to })
                        foreach (float u in new[] { left, right })
                        {
                            Vector3 point = ShoulderStrapFront(t, u);
                            float originalX = point.x;
                            point.x *= side;
                            if (side < 0) point.z += Front(point.x, point.y) - Front(originalX, point.y);
                            point.z += 0.003f;
                            Vertex(point, new Vector2(u, t), TorsoWeight(point.y));
                        }
                    if (side > 0) Quad(first + 1, first, first + 3, first + 2);
                    else Quad(first, first + 1, first + 2, first + 3);
                }
                Bar(0.72f, 0.78f, 0.02f, 0.12f);
                Bar(0.72f, 0.78f, 0.88f, 0.98f);
                Bar(0.72f, 0.73f, 0.02f, 0.98f);
                Bar(0.77f, 0.78f, 0.02f, 0.98f);
            }
        }

        internal void InfantryFieldEquipment(bool nraSatchelOnly = false)
        {
            foreach (int side in new[] { -1, 1 })
            {
                if (nraSatchelOnly && side > 0) continue;
                bool satchel = nraSatchelOnly || side > 0;
                float[] heights = satchel
                    ? new[] { 0.878f, 0.885f, 0.895f, 1.035f, 1.046f, 1.050f }
                    : new[] { 0.905f, 0.912f, 0.935f, 1.025f, 1.047f, 1.054f };
                float[] scale = { 0.72f, 0.92f, 1f, 1f, 0.92f, 0.72f };
                int first = vertices.Count;
                for (int row = 0; row < heights.Length; row++)
                    for (int col = 0; col <= Sides; col++)
                    {
                        float a = col / (float)Sides * Mathf.PI * 2;
                        float sx = Mathf.Sin(a), sz = Mathf.Cos(a);
                        if (satchel)
                        {
                            sx = Mathf.Sign(sx) * Mathf.Pow(Mathf.Abs(sx), 0.42f);
                            sz = Mathf.Sign(sz) * Mathf.Pow(Mathf.Abs(sz), 0.42f);
                        }
                        Vector3 p = new Vector3(side * 0.210f + sx * (satchel ? 0.065f : 0.050f) * scale[row],
                            heights[row], 0.040f + sz * (satchel ? 0.042f : 0.033f) * scale[row]);
                        Vertex(p, new Vector2(col / (float)Sides, row / (float)(heights.Length - 1)),
                            TorsoWeight(p.y));
                        if (row > 0 && col < Sides)
                        {
                            int previous = first + (row - 1) * (Sides + 1) + col;
                            Quad(previous + 1, previous, previous + Sides + 2, previous + Sides + 1);
                        }
                    }
                foreach (int row in new[] { 0, heights.Length - 1 })
                {
                    int center = vertices.Count;
                    Vertex(new Vector3(side * 0.210f, heights[row], 0.040f),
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
        }

        internal void InfantryEquipmentFlaps(bool mirrored = false)
        {
            int first = vertices.Count;
            for (int row = 0; row <= 8; row++)
                for (int col = 0; col <= 8; col++)
                {
                    float u = col / 8f, v = row / 8f;
                    float x = Mathf.Lerp(0.151f, 0.269f, u) * (mirrored ? -1 : 1);
                    float y = Mathf.Lerp(0.990f + Mathf.Abs(u - 0.5f) * 0.012f, 1.042f, v);
                    float z = 0.080f + Mathf.Sin(u * Mathf.PI) * 0.006f;
                    Vertex(new Vector3(x, y, z), new Vector2(u, v), TorsoWeight(y));
                    if (row > 0 && col < 8)
                    {
                        int p = first + (row - 1) * 9 + col;
                        if (mirrored) Quad(p, p + 1, p + 9, p + 10);
                        else Quad(p + 1, p, p + 10, p + 9);
                    }
                }
        }

        internal void Chinstrap()
        {
            for (int row = 0; row <= 32; row++)
            {
                float t = row / 32f * 2 - 1;
                float y = 1.563f + t * t * 0.125f;
                float outer = Mathf.Abs(t);
                float z = (infantryStudy ? 0.110f : 0.118f) - outer * 0.071f;
                float x = t * (infantryStudy ? Mathf.Lerp(0.109f, 0.096f, Ease(0.83f, 1, outer)) : 0.116f);
                for (int edge = 0; edge < 2; edge++)
                    Vertex(new Vector3(x, y + (edge - 0.5f) * 0.012f, z),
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

        private void Profile(float y, out float width, out float depth)
        {
            int row = 1;
            while (row < Heights.Length - 1 && Heights[row] < y) row++;
            float t = Mathf.InverseLerp(Heights[row - 1], Heights[row], y);
            width = Mathf.Lerp(Widths[row - 1], Widths[row], t);
            depth = Mathf.Lerp(Depths[row - 1], Depths[row], t);
            if (IsStudy)
            {
                float waist = Bell(y - 1.073f, 0.098f);
                float chest = Bell(y - 1.36f, 0.085f);
                float skirt = 1 - Ease(0.82f, 1.015f, y);
                width += (officer ? 0.013f : 0.007f) * chest + 0.019f * skirt - (officer ? 0.020f : 0) * waist;
                depth += 0.005f * chest + 0.012f * skirt - (officer ? 0.013f : 0) * waist;
            }
        }

        private float Fold(float angle, float y)
        {
            if (IsStudy) return StudyCoatDrape(angle, y);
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

        private float Front(float x, float y)
        {
            Profile(y, out float width, out float depth);
            float angle = Mathf.Asin(Mathf.Clamp(x / width, -1, 1));
            for (int i = 0; i < 3; i++)
                angle = Mathf.Asin(Mathf.Clamp(x / (width + Fold(angle, y)), -1, 1));
            float fold = Fold(angle, y);
            return CoatDepth(Mathf.Sqrt(Mathf.Max(0, 1 - x * x / ((width + fold) * (width + fold)))), y) *
                (depth + fold) - 0.012f;
        }

        private float Back(float x, float y)
        {
            Profile(y, out float width, out float depth);
            float angle = Mathf.PI - Mathf.Asin(Mathf.Clamp(x / width, -1, 1));
            for (int i = 0; i < 3; i++)
                angle = Mathf.PI - Mathf.Asin(Mathf.Clamp(x / (width + Fold(angle, y)), -1, 1));
            float fold = Fold(angle, y);
            return CoatDepth(-Mathf.Sqrt(Mathf.Max(0, 1 - x * x / ((width + fold) * (width + fold)))), y) *
                (depth + fold) - 0.012f;
        }

        internal void Pockets()
        {
            foreach (int side in new[] { -1, 1 })
                foreach (float center in new[] { ChestPocketCenterY, 0.92f })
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

        private Vector3 PocketPoint(int side, float center, bool flap, float u, float v)
        {
            float corner = flap ? 0 : Mathf.Max(0, 0.08f - v) * 0.35f;
            float x = side * 0.113f + (Mathf.Lerp(corner, 1 - corner, u) - 0.5f) * (flap ? 0.112f : 0.106f);
            float y = center + (v - 0.5f) * (flap ? 0.045f : 0.12f) +
                (flap ? 0.052f + (1 - v) * Mathf.Abs(u - 0.5f) * 0.022f : 0);
            float lift = flap ? Mathf.Lerp(0.009f, 0.0045f, v) : 0.002f;
            float bulge = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) * (flap ? 0.002f : 0.005f);
            if (IsStudy)
            {
                bool skirt = center < 1;
                x += side * (skirt ? 0.011f : 0.004f) + (u - 0.5f) * (skirt ? 0.022f : 0.008f);
                y += flap ? 0.005f - (1 - v) * (1 - 2 * Mathf.Abs(u - 0.5f)) * 0.007f
                    : (v - 0.5f) * (skirt ? 0.036f : 0.012f);
                lift += flap ? 0.008f : 0.003f;
                bulge *= infantryStudy ? 2f : 1.5f;
            }
            return new Vector3(x, y, Front(x, y) + lift + bulge);
        }

        private Vector2 ClothUv(float x, float y)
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
                foreach (float center in new[] { ChestPocketCenterY, 0.92f })
                    Button(PocketPoint(side, center, true, 0.5f, 0.45f));
            for (int i = 0; i < (officer ? 6 : 5); i++)
            {
                float y = officer ? 1.446f - i * 0.102f : 1.43f - i * 0.123f;
                if (IsStudy && i == 0) y = 1.474f;
                if (officer && y >= 1.047f && y <= 1.097f) continue;
                Button(new Vector3(0, y, Front(0, y) + 0.0045f));
            }
        }

        internal void OfficerWaistBuckle()
        {
            const float top = 1.094f, bottom = 1.048f;
            void Bar(float x0, float x1, float y0, float y1)
            {
                int first = vertices.Count;
                foreach (float y in new[] { y0, y1 })
                    foreach (float x in new[] { x0, x1 })
                        Vertex(new Vector3(x, y, Front(x, y) + 0.014f), new Vector2(x, y), TorsoWeight(1.07f));
                Quad(first + 1, first, first + 3, first + 2);
            }
            Bar(-0.027f, -0.022f, bottom, top);
            Bar(0.022f, 0.027f, bottom, top);
            Bar(-0.022f, 0.022f, bottom, bottom + 0.005f);
            Bar(-0.022f, 0.022f, top - 0.005f, top);
            Bar(-0.021f, 0.005f, 1.069f, 1.073f);
        }

        internal void OfficerChestPatch()
        {
            int left = Bone("L UpperArm").x < 0 ? -1 : 1;
            Vector3 pocketTop = PocketPoint(left, ChestPocketCenterY, true, 0.5f, 1);
            const float size = 0.027f;
            const int steps = 4;
            int first = vertices.Count;
            for (int row = 0; row <= steps; row++)
                for (int col = 0; col <= steps; col++)
                {
                    float u = col / (float)steps, v = row / (float)steps;
                    float x = pocketTop.x + (u - 0.5f) * size;
                    float y = pocketTop.y + 0.010f + v * size;
                    Vertex(new Vector3(x, y, Front(x, y) + 0.0018f), new Vector2(u, v), TorsoWeight(y));
                    if (row > 0 && col < steps)
                    {
                        int p = first + (row - 1) * (steps + 1) + col;
                        Quad(p + 1, p, p + steps + 2, p + steps + 1);
                    }
                }
        }

        private void Button(Vector3 center)
        {
            int first = vertices.Count;
            float scale = officer ? 1.42f : 1;
            float[] radius = { 0.0051f * scale, 0.0057f * scale, 0.0045f * scale, 0 };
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
                foreach (float center in new[] { ChestPocketCenterY, 0.92f })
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
                hem.Add(CoatSurface(a, 0.806f) + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.001f);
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
