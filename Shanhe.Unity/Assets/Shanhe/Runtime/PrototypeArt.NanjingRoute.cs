using System.Collections.Generic;
using UnityEngine;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private const float NanjingVistaPadding = 640f;
        private const float QinhuaiHalfWidth = 13f, OuterQinhuaiHalfWidth = 16f;
        private readonly Dictionary<Transform, Dictionary<Material, NanjingSurface>> nanjingBoxBatches =
            new Dictionary<Transform, Dictionary<Material, NanjingSurface>>();
        private bool batchingNanjingLots;

        private readonly struct NanjingSurface
        {
            private readonly List<Vector3> vertices;
            private readonly List<Vector2> uv;
            private readonly List<int> indices;

            public NanjingSurface(int capacity)
            {
                vertices = new List<Vector3>(capacity);
                uv = new List<Vector2>(capacity);
                indices = new List<int>(capacity * 3 / 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tile)
            {
                int first = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                for (int i = first; i < first + 4; i++)
                {
                    Vector3 p = vertices[i];
                    Vector2 plane = Mathf.Abs(n.y) > 0.55f ? new Vector2(p.x, p.z) :
                        Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    uv.Add(plane / tile);
                }
                indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
                indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
            }

            public void Card(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int first = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                uv.Add(Vector2.up); uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one);
                indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
                indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
            }

            public Mesh Create(string name)
            {
                var mesh = new Mesh
                {
                    name = name,
                    indexFormat = vertices.Count > ushort.MaxValue ?
                        UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        internal List<PrototypeDoor> BuildNanjingRoute(Transform root, Transform doorRoot,
            out Transform ferry, out Transform gangway)
        {
            var doors = new List<PrototypeDoor>();
            Material masonry = NanjingPhoto("Brick", 2.35f, 0.55f, 0.66f, 0.72f);
            Material earth = NanjingPhoto("StreetMud", 3.2f, 0.65f, 0.71f, 0.63f);
            Material tile = NanjingPhoto("StreetRoof", 2.1f, 0.58f, 0.65f, 0.69f);
            wood = NanjingPhoto("StreetTimber", 1.9f, 0.72f, 0.59f, 0.46f);
            plaster = NanjingPhoto("StreetConcrete", 2f, 0.78f, 0.76f, 0.66f);
            PrepareNanjingMaterials();
            PrepareNanjingAtmosphere();
            Shader riverShader = Resources.Load<Shader>("NanjingRiver");
            if (riverShader == null || !riverShader.isSupported)
                throw new System.InvalidOperationException("The Nanjing river shader is missing or unsupported.");
            var water = new Material(riverShader) { name = "Qinhuai and Yangtze currents" };
            owned.Add(water);

            Region("River banks and fields", () => BuildNanjingTerrain(earth, water));
            Region("Riverbank orchards and distant ridges", () => BuildNanjingLandscape(earth));
            Region("Yuhua stone bridge", () => BuildYuhuaBridge(masonry));
            Region("Qinhuai riverside halls", () => BuildNanjingRiversideHalls(masonry, tile));
            Region("Three arches and two courts", () => BuildZhonghuaGate(masonry, tile));
            geometry = new GameObject("Old city roads and housing").transform;
            geometry.SetParent(root, false);
            BuildNanjingStreets(masonry, tile, doorRoot, doors);
            Region("Shuixi Gate and west breach", () => BuildNanjingWestWall(masonry, tile));
            Region("Shangxinhe quay", () => BuildNanjingDock(masonry, tile));
            Region("War damage beside the evacuation route", () => DressEvacuationDamage(masonry, tile));
            Region("City fire and drifting smoke", BuildNanjingAtmosphere);
            Transform atmosphere = geometry;
            ferry = new GameObject("Departing Shangxinhe ferry").transform;
            ferry.SetParent(root, false);
            ferry.localPosition = FerryMooring;
            geometry = ferry;
            NanjingBoat(5.1f, 1.43f, tile, true);
            Combine(ferry);
            gangway = new GameObject("Boarding gangway").transform;
            gangway.SetParent(root, false);
            geometry = gangway;
            NanjingRamp("Timber boarding boards", new Vector3(-199.2f, FerryDeck.y, DockZ),
                new Vector3(-196.8f, DockDeck + 0.006f, DockZ), 1.45f, wood);
            NanjingBeam("Gangway rail", new Vector3(-199.3f, 0.79f, DockZ + 0.66f),
                new Vector3(-196.75f, 0.97f, DockZ + 0.66f), 0.052f, wood);
            OrientNanjingGeometry(root);
            foreach (ParticleSystem particles in atmosphere.GetComponentsInChildren<ParticleSystem>())
                particles.Play(false);
            return doors;

            void Region(string name, System.Action build)
            {
                geometry = new GameObject(name).transform;
                geometry.SetParent(root, false);
                build();
                Combine(geometry);
            }
        }

        private void OrientNanjingGeometry(Transform root)
        {
            foreach (Transform part in root.GetComponentsInChildren<Transform>())
                if (part != root)
                    part.SetLocalPositionAndRotation(FromSource(part.localPosition), FromSource(part.localRotation));

            var runtimeAssets = new HashSet<Object>(owned);
            var converted = new Dictionary<Mesh, Mesh>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.GetComponent<MeshRenderer>().enabled) continue;
                // GPU-only scanned props keep their local shape and take the reflected placement.
                if (filter.sharedMesh.isReadable)
                    filter.sharedMesh = OrientMesh(filter.sharedMesh);
            }
            foreach (MeshCollider collider in root.GetComponentsInChildren<MeshCollider>())
            {
                Mesh mesh = OrientMesh(collider.sharedMesh);
                collider.sharedMesh = null;
                collider.sharedMesh = mesh;
            }
            foreach (BoxCollider collider in root.GetComponentsInChildren<BoxCollider>())
                if (collider.center.x != 0) collider.center = FromSource(collider.center);

            Mesh OrientMesh(Mesh source)
            {
                if (converted.TryGetValue(source, out Mesh result)) return result;
                if (!source.isReadable)
                    throw new System.InvalidOperationException("Nanjing collision mesh is not readable: " + source.name);
                result = source;
                if (!runtimeAssets.Contains(source))
                {
                    result = Instantiate(source);
                    owned.Add(result);
                }
                converted.Add(source, result);
                var vertices = source.vertices;
                var normals = source.normals;
                var tangents = source.tangents;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = FromSource(vertices[i]);
                for (int i = 0; i < normals.Length; i++) normals[i] = FromSource(normals[i]);
                for (int i = 0; i < tangents.Length; i++)
                {
                    tangents[i].x = -tangents[i].x;
                    tangents[i].w = -tangents[i].w;
                }
                result.vertices = vertices;
                result.normals = normals;
                result.tangents = tangents;
                // Reverse winding as well as positions so the water and collision surfaces still face up.
                for (int submesh = 0; submesh < source.subMeshCount; submesh++)
                {
                    int[] indices = source.GetTriangles(submesh);
                    for (int i = 0; i < indices.Length; i += 3)
                        (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                    result.SetTriangles(indices, submesh, false);
                }
                result.RecalculateBounds();
                return result;
            }
        }

        private void NanjingMesh(string name, NanjingSurface surface, Material material, bool collision)
        {
            var part = new GameObject(name);
            part.transform.SetParent(geometry, false);
            Mesh mesh = surface.Create(name);
            owned.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collision) part.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void NanjingLotBox(string name, Vector3 center, Vector3 size, Material material,
            bool collision, Quaternion rotation)
        {
            if (!batchingNanjingLots)
            {
                Cube(name, center, size, material, collision, rotation);
                return;
            }
            if (!nanjingBoxBatches.TryGetValue(geometry, out Dictionary<Material, NanjingSurface> chunk))
                nanjingBoxBatches.Add(geometry, chunk = new Dictionary<Material, NanjingSurface>());
            if (!chunk.TryGetValue(material, out NanjingSurface mesh))
                chunk.Add(material, mesh = new NanjingSurface(512));

            Vector3 x = rotation * new Vector3(size.x * 0.5f, 0, 0);
            Vector3 y = Vector3.up * (size.y * 0.5f);
            Vector3 z = rotation * new Vector3(0, 0, size.z * 0.5f);
            Vector3 a = center - x - y - z, b = center + x - y - z;
            Vector3 c = center + x - y + z, d = center - x - y + z;
            float scale = tiles[material];
            mesh.Quad(a, a + 2 * y, b + 2 * y, b, scale);
            mesh.Quad(c, c + 2 * y, d + 2 * y, d, scale);
            mesh.Quad(d, d + 2 * y, a + 2 * y, a, scale);
            mesh.Quad(b, b + 2 * y, c + 2 * y, c, scale);
            mesh.Quad(a + 2 * y, d + 2 * y, c + 2 * y, b + 2 * y, scale);
            mesh.Quad(a, b, c, d, scale);
            if (!collision) return;
            var collider = new GameObject(name).AddComponent<BoxCollider>();
            collider.transform.SetParent(geometry, false);
            collider.transform.SetLocalPositionAndRotation(center, rotation);
            collider.size = size;
        }

        private static float QinhuaiZ(float x)
        {
            if (x < -58f)
            {
                float t = Mathf.InverseLerp(-58f, ShoreX, x);
                return 52f + 32f * t * t - 13f * Mathf.Sin(Mathf.PI * Mathf.SmoothStep(0f, 1f, t));
            }
            if (x > 60f)
                return 52f + 11f * Mathf.Sin((x - 60f) * 2.5f / 212f) * Mathf.SmoothStep(0f, 1f, (x - 60f) / 53f);
            return 52f;
        }

        private void BuildNanjingTerrain(Material earth, Material water)
        {
            var land = new NanjingSurface(1000);
            var river = new NanjingSurface(450);
            var banks = new NanjingSurface(1000);
            const int strips = 108;
            for (int i = 0; i < strips; i++)
            {
                float a = Mathf.Lerp(ShoreX, MaxX, i / (float)strips);
                float b = Mathf.Lerp(ShoreX, MaxX, (i + 1) / (float)strips);
                float za = QinhuaiZ(a), zb = QinhuaiZ(b);
                Vector3 an = new Vector3(a, 0, za - QinhuaiHalfWidth), bn = new Vector3(b, 0, zb - QinhuaiHalfWidth);
                Vector3 ass = new Vector3(a, 0, za + QinhuaiHalfWidth), bs = new Vector3(b, 0, zb + QinhuaiHalfWidth);
                land.Quad(new Vector3(a, 0, MinZ), an, bn, new Vector3(b, 0, MinZ), 3.2f);
                land.Quad(ass, new Vector3(a, 0, MaxZ), new Vector3(b, 0, MaxZ), bs, 3.2f);
                var waterline = Vector3.down * 0.28f;
                river.Quad(an + waterline, ass + waterline, bs + waterline, bn + waterline, 8);
                banks.Quad(an, an + new Vector3(0, -2.25f, 0.9f),
                    bn + new Vector3(0, -2.25f, 0.9f), bn, 3.2f);
                banks.Quad(ass + new Vector3(0, -2.25f, -0.9f), ass,
                    bs, bs + new Vector3(0, -2.25f, -0.9f), 3.2f);
            }
            river.Quad(new Vector3(ShoreX - NanjingVistaPadding, -0.28f, MinZ - NanjingVistaPadding),
                new Vector3(ShoreX - NanjingVistaPadding, -0.28f, MaxZ + NanjingVistaPadding),
                new Vector3(ShoreX, -0.28f, MaxZ + NanjingVistaPadding),
                new Vector3(ShoreX, -0.28f, MinZ - NanjingVistaPadding), 10);
            float east = QinhuaiZ(MaxX);
            river.Quad(new Vector3(MaxX, -0.28f, east - QinhuaiHalfWidth),
                new Vector3(MaxX, -0.28f, east + QinhuaiHalfWidth),
                new Vector3(MaxX + NanjingVistaPadding, -0.28f, east + OuterQinhuaiHalfWidth),
                new Vector3(MaxX + NanjingVistaPadding, -0.28f, east - OuterQinhuaiHalfWidth), 8);
            float mouth = QinhuaiZ(ShoreX);
            RetainingBank(MinZ, mouth - QinhuaiHalfWidth);
            RetainingBank(mouth + QinhuaiHalfWidth, MaxZ);
            NanjingMesh("Dry terrain", land, earth, true);
            NanjingMesh("Physical river banks", banks, riverStone, true);
            NanjingMesh("River water (not traversable ground)", river, water, false);

            void RetainingBank(float min, float max)
            {
                banks.Quad(new Vector3(ShoreX - 0.55f, -2.25f, min), new Vector3(ShoreX - 0.55f, -2.25f, max),
                    new Vector3(ShoreX, 0, max), new Vector3(ShoreX, 0, min), 2);
            }
        }

        private void NanjingRoad(string name, float width, params Vector2[] points)
        {
            var surface = new NanjingSurface(points.Length * 4);
            var edges = new NanjingSurface(points.Length * 8);
            var offsets = new Vector3[points.Length];
            var centers = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                centers[i] = new Vector3(points[i].x, 0.016f + width * 0.001f, points[i].y);
                Vector2 before = (points[i] - points[Mathf.Max(0, i - 1)]).normalized;
                Vector2 after = (points[Mathf.Min(points.Length - 1, i + 1)] - points[i]).normalized;
                if (before == Vector2.zero) before = after;
                if (after == Vector2.zero) after = before;
                Vector2 miter = (before + after).normalized;
                offsets[i] = new Vector3(miter.y, 0, -miter.x) / Mathf.Max(0.6f, Vector2.Dot(miter, after));
            }
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = centers[i - 1], b = centers[i];
                Vector3 sa = offsets[i - 1] * (width * 0.5f), sb = offsets[i] * (width * 0.5f);
                surface.Quad(a - sa, b - sb, b + sb, a + sa, 2.4f);
                Vector3 down = Vector3.down * 0.009f;
                Vector3 ea = sa + offsets[i - 1] * 0.26f, eb = sb + offsets[i] * 0.26f;
                edges.Quad(a - ea + down, b - eb + down, b - sb, a - sa, 1.45f);
                edges.Quad(a + sa, b + sb, b + eb + down, a + ea + down, 1.45f);
            }
            NanjingMesh(name, surface, width >= 4 ? avenueSetts : laneSetts, false);
            NanjingMesh(name + " stone drain shoulders", edges, riverStone, false);
        }

        private void BuildYuhuaBridge(Material stone)
        {
            NanjingRoad("South bridge approach", 7f, new Vector2(BridgeX, 121), new Vector2(BridgeX, 73));
            NanjingRoad("North bridge approach", 5f, new Vector2(BridgeX, 30), new Vector2(BridgeX, 27),
                new Vector2(-4, 27), new Vector2(0, 25.7f));
            Cube("Ten-meter stone bridge deck", new Vector3(BridgeX, BridgeDeck - 0.2f, BridgeZ),
                new Vector3(10, 0.4f, 44), paving, true);
            for (int i = -1; i <= 1; i++)
                Cube("Bridge pier", new Vector3(BridgeX, -1.1f, BridgeZ + i * 10 + 5),
                    new Vector3(8.7f, 2, 1.6f), stone, true);
            BuildBridgeStonework(stone);
            StreetSign("雨花橋", new Vector3(BridgeX + 5.65f, 1.53f, 76.03f), 2.4f, Quaternion.Euler(0, 180, 0), wood);
            for (int side = -1; side <= 1; side += 2)
            {
                Cube("Bridge marker post", new Vector3(BridgeX + side * 5.65f, 0.68f, 75.7f),
                    new Vector3(0.64f, 1.36f, 0.62f), stone, true);
                Cube("Bridge marker cap", new Vector3(BridgeX + side * 5.65f, 1.4f, 75.7f),
                    new Vector3(0.78f, 0.19f, 0.73f), plaster);
            }
        }

        private void NanjingArch(string name, Vector3 center, Quaternion heading, float totalWidth,
            float depth, float radius, float height, float wallTop, Material stone, float split = 0)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float sideWidth = totalWidth * 0.5f - radius + side * split;
                Cube(name + " masonry jamb", center + heading * new Vector3(side * (radius + sideWidth * 0.5f), wallTop * 0.5f, 0),
                    new Vector3(sideWidth, wallTop, depth), stone, true, heading);
            }
            var surface = new NanjingSurface(270);
            const int sections = 16;
            for (int i = 0; i < sections; i++)
            {
                Vector3 a = Profile(i), b = Profile(i + 1);
                Vector3 lowAL = P(a.x, a.y, -depth * 0.5f), lowBL = P(b.x, b.y, -depth * 0.5f);
                Vector3 lowAR = P(a.x, a.y, depth * 0.5f), lowBR = P(b.x, b.y, depth * 0.5f);
                Vector3 highAL = P(a.x, wallTop, -depth * 0.5f), highBL = P(b.x, wallTop, -depth * 0.5f);
                Vector3 highAR = P(a.x, wallTop, depth * 0.5f), highBR = P(b.x, wallTop, depth * 0.5f);
                surface.Quad(lowAL, highAL, highBL, lowBL, 1.65f);
                surface.Quad(lowAR, lowBR, highBR, highAR, 1.65f);
                surface.Quad(lowAR, lowAL, lowBL, lowBR, 1.65f);
                surface.Quad(highAL, highAR, highBR, highBL, 1.65f);
            }

            NanjingMesh(name + " vaulted stone", surface, stone, true);
            var surround = new NanjingSurface(144);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * (depth * 0.5f + 0.027f);
                const int blocks = 15;
                for (int i = 0; i < blocks; i++)
                {
                    float start = (i + 0.06f) * Mathf.PI / blocks;
                    float end = (i + 0.94f) * Mathf.PI / blocks;
                    Vector3 a = Ring(start, radius - 0.01f), b = Ring(end, radius - 0.01f);
                    float thickness = i == blocks / 2 ? 0.49f : 0.35f;
                    Vector3 outerA = Ring(start, radius + thickness), outerB = Ring(end, radius + thickness);
                    Vector3 p = P(a.x, a.y, z), q = P(b.x, b.y, z);
                    Vector3 r = P(outerA.x, outerA.y, z), s = P(outerB.x, outerB.y, z);
                    if (side > 0) surround.Quad(p, q, s, r, 1.4f);
                    else surround.Quad(p, r, s, q, 1.4f);
                }
                for (int jamb = -1; jamb <= 1; jamb += 2)
                    Cube(name + " arch facing", P(jamb * (radius + 0.16f), (height - radius) * 0.5f, z),
                        new Vector3(0.32f, height - radius, 0.09f), riverStone, false, heading);
            }
            NanjingMesh(name + " arch ring", surround, riverStone, false);

            Vector3 Profile(int i)
            {
                float angle = Mathf.PI * i / sections;
                return new Vector3(-radius * Mathf.Cos(angle), height - radius + radius * Mathf.Sin(angle), 0);
            }
            Vector3 P(float x, float y, float z) => center + heading * new Vector3(x, y, z);
            Vector3 Ring(float a, float r) => new Vector3(-r * Mathf.Cos(a), height - radius + r * Mathf.Sin(a), 0);
        }

        private void BuildNanjingRiversideHalls(Material stone, Material tile)
        {
            foreach ((float x, float width, float scale) in new[] { (1f, 12f, 1.04f), (34f, 9.5f, 0.92f), (63f, 11f, 1.15f) })
            {
                float z = 68.5f + QinhuaiZ(x) - 52f;
                float floor = 0.8f;
                Cube("Riverside hall stone foundation", new Vector3(x, 0.37f, z),
                    new Vector3(width, 0.74f, 4.4f), stone, true);
                Cube("Riverside hall veranda", new Vector3(x, floor, z - 2.45f),
                    new Vector3(width * 0.88f, 0.18f, 1.2f), wood, true);
                Cube("Riverside hall inner wall", new Vector3(x, floor + 1.25f * scale, z + 1.2f),
                    new Vector3(width * 0.82f, 2.5f * scale, 0.22f), plaster, true);
                for (int i = -3; i <= 3; i++)
                {
                    float postX = x + i * width * 0.13f;
                    Cylinder("Hall timber column", new Vector3(postX, floor + 1.3f * scale, z - 1.5f),
                        0.12f, 2.6f * scale, wood, true);
                    Cube("Veranda baluster", new Vector3(postX, floor + 0.48f, z - 2.96f),
                        new Vector3(0.08f, 0.96f, 0.1f), wood);
                }
                Cube("Veranda rail", new Vector3(x, floor + 0.96f, z - 2.96f),
                    new Vector3(width * 0.82f, 0.1f, 0.12f), wood);
                Cube("Hall beam", new Vector3(x, floor + 2.62f * scale, z - 1.5f),
                    new Vector3(width * 0.95f, 0.22f, 0.22f), wood);
                NanjingRoof(new Vector3(x, floor + 2.7f * scale, z), width + 1f, 5.3f,
                    1.15f * scale, Quaternion.identity, tile);
            }
        }

        private void BuildZhonghuaGate(Material stone, Material tile)
        {
            for (int i = 0; i < GateCenters.Length; i++)
            {
                float z = GateCenters[i];
                string gate = "Zhonghua arch " + (i + 1);
                NanjingArch(gate, new Vector3(0, 0, z), Quaternion.identity, GateWidth, 6f, 1.6f, 3.8f,
                    i == 0 ? WallHeight : 8.18f, stone);
                for (int side = -1; side <= 1; side += 2)
                    NanjingParapet(new Vector3(-30.8f, i == 0 ? WallHeight : 8.18f, z + side * 2.78f),
                        new Vector3(30.8f, i == 0 ? WallHeight : 8.18f, z + side * 2.78f), stone);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (GateWidth - WallThickness) * 0.5f;
                WallSegment("Walkable rampart", x, GateNorth, GateSouth, WallHeight, stone);
                NanjingParapet(new Vector3(x + side * 1.92f, WallHeight, GateNorth),
                    new Vector3(x + side * 1.92f, WallHeight, GateSouth), stone);
                NanjingRamp("Rampart approach", new Vector3(side * 9.44f, 0, -8.4f),
                    new Vector3(side * 31.32f, WallHeight, -8.4f), 6.8f, stone);
                foreach ((float min, float max) in new[] { (9.07f, 15.2f), (-20.4f, -11.8f), (-5f, 3.07f) })
                    Cube("Courtyard retaining wall", new Vector3(side * 9.76f, 2.45f, (min + max) * 0.5f),
                        new Vector3(0.64f, 4.9f, max - min), stone, true);
            }
            NanjingRoad("South and north gate paving", 3.2f, new Vector2(0, 25.7f), new Vector2(0, -26.4f));
            for (int side = -1; side <= 1; side += 2)
            {
                float min = side < 0 ? -144f : GateWidth * 0.5f;
                float max = side < 0 ? -GateWidth * 0.5f : 88f;
                Cube("South city curtain", new Vector3((min + max) * 0.5f, 4.09f, 18.2f),
                    new Vector3(max - min, 8.18f, WallThickness), stone, true);
            }
            Pavilion("Zhonghua gatehouse", new Vector3(0, WallHeight, 18.2f), 14, 4.6f, 2.4f, Quaternion.identity, tile);
            for (int side = -1; side <= 1; side += 2)
            {
                float[] arches = side < 0 ? new[] { -30.23f, -27.32f, -24.4f } :
                    new[] { 25.75f, 29.5f, 32.95f };
                float min = side < 0 ? -33.35f : 21.5f;
                float max = side < 0 ? -21.5f : 33.35f;
                Cube("Recessed barbican wing backing", new Vector3((min + max) * 0.5f, 4.29f, 22.8f),
                    new Vector3(max - min, 8.58f, 3.2f), stone, true);
                for (int i = 0; i < arches.Length; i++)
                {
                    float left = i == 0 ? min : (arches[i - 1] + arches[i]) * 0.5f;
                    float right = i == arches.Length - 1 ? max : (arches[i] + arches[i + 1]) * 0.5f;
                    float width = right - left;
                    NanjingArch("South wing recess", new Vector3(arches[i], 0, 25f),
                        Quaternion.identity, width, 1.2f, 1.2f, 2.55f, 8.58f, stone, (left + right) * 0.5f - arches[i]);
                }
            }
            Cube("Main gate's dressed stone band", new Vector3(0, 7.91f, 21.11f),
                new Vector3(GateWidth, 0.22f, 0.24f), plaster);
            StreetSign("中華門", new Vector3(0, 5.2f, 21.23f), 3.2f, Quaternion.Euler(0, 180, 0), plaster);
            DressBarbican(stone);
        }

        private void NanjingRamp(string name, Vector3 start, Vector3 end, float width, Material material)
        {
            var surface = new NanjingSurface(16);
            Vector3 side = Vector3.Cross(Vector3.up, end - start).normalized * (width * 0.5f);
            Vector3 a = start - side, b = end - side, c = end + side, d = start + side;
            Vector3 Ground(Vector3 p) => new Vector3(p.x, -0.1f, p.z);
            surface.Quad(a, b, c, d, 1.65f);
            surface.Quad(Ground(a), Ground(b), b, a, 1.65f);
            surface.Quad(d, c, Ground(c), Ground(d), 1.65f);
            surface.Quad(b, Ground(b), Ground(c), c, 1.65f);
            NanjingMesh(name, surface, material, true);
        }

        private void NanjingParapet(Vector3 a, Vector3 b, Material stone)
        {
            Vector3 line = b - a;
            Quaternion direction = Quaternion.LookRotation(line);
            Cube("Solid parapet", (a + b) * 0.5f + Vector3.up * 0.39f, new Vector3(0.43f, 0.78f, line.magnitude),
                stone, true, direction);
            int count = Mathf.FloorToInt(line.magnitude / 1.48f);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (i + 0.5f) / count);
                Cube("Battlement with openings", p + Vector3.up * 1f,
                    new Vector3(0.48f, 0.44f, 0.79f), stone, true, direction);
                Cube("Dressed battlement cap", p + Vector3.up * 1.22f,
                    new Vector3(0.54f, 0.11f, 0.86f), riverStone, false, direction);
            }
        }

        private void WallSegment(string name, float x, float minZ, float maxZ, float height, Material stone) =>
            Cube(name, new Vector3(x, height * 0.5f, (minZ + maxZ) * 0.5f),
                new Vector3(WallThickness, height, maxZ - minZ), stone, true);

        private void BuildNanjingWestWall(Material stone, Material tile)
        {
            WallSegment("West wall north of breach", WestWallX, MinZ, BreachZ - 3, WallHeight, stone);
            WallSegment("West wall between openings", WestWallX, BreachZ + 3, WestGateZ - 4.55f, WallHeight, stone);
            WallSegment("West wall south of Shuixi", WestWallX, WestGateZ + 4.55f, 20.4f, WallHeight, stone);
            Quaternion heading = Quaternion.Euler(0, 90, 0);
            NanjingArch("Shuixi Gate", new Vector3(WestWallX, 0, WestGateZ), heading, 9.1f, WallThickness,
                3.4f, 5.8f, WallHeight, stone);
            Pavilion("Shuixi gatehouse", new Vector3(WestWallX, WallHeight, WestGateZ), 9.5f, 4.2f, 2.05f, heading, tile);
            StreetSign("水西門", new Vector3(WestWallX - 2.24f, 6.54f, WestGateZ), 2.6f, heading, plaster);
            NanjingRamp("Breach rubble east slope", new Vector3(WestWallX + 5, 0, BreachZ),
                new Vector3(WestWallX, 0.85f, BreachZ), 4.7f, stone);
            NanjingRamp("Breach rubble west slope", new Vector3(WestWallX - 5, 0, BreachZ),
                new Vector3(WestWallX, 0.85f, BreachZ), 4.7f, stone);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 5; i++)
                {
                    float height = 0.42f + (i + 1) * 0.19f;
                    Cube("Broken masonry at breach", new Vector3(WestWallX + i * 1.3f - 2.6f, height * 0.5f,
                            BreachZ + side * 2.72f),
                        new Vector3(1.05f, height, 0.55f), stone, true, Quaternion.Euler(0, side * (11 + i * 13), 0));
                }
            NanjingRoad("Breach approach", 3.8f, new Vector2(-121, WestGateZ), new Vector2(-129, -139),
                new Vector2(-136, BreachZ), new Vector2(-140, BreachZ));
            NanjingRoad("Breach to dock", 3.8f, new Vector2(-149, BreachZ), new Vector2(-162, -151), new Vector2(-173.2f, DockZ));
            for (int side = -1; side <= 1; side += 2)
                NanjingDebris(new Vector3(WestWallX, 0, BreachZ + side * 4.7f), 3.9f, 1.7f, stone, 31 + side);
        }

        private void BuildNanjingStreets(Material stone, Material tile, Transform doorRoot, List<PrototypeDoor> doors)
        {
            Transform cityRoot = geometry;
            geometry = new GameObject("Roads and street furniture").transform;
            geometry.SetParent(cityRoot, false);
            Transform streetRoot = geometry;
            NanjingCityData city = NanjingCityData.Load();
            foreach (NanjingCityData.Street street in city.streets)
            {
                var points = new Vector2[street.points.Length];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new Vector2(street.points[i].x, street.points[i].z);
                NanjingRoad(street.id, street.width, points);
            }
            Material[] walls =
            {
                NanjingPhoto("StreetConcrete", 2.5f, 1f, 0.95f, 0.82f),
                NanjingPhoto("StreetPlaster", 2.7f, 0.80f, 0.75f, 0.65f),
                NanjingPhoto("Brick", 1.85f, 0.64f, 0.66f, 0.66f),
                NanjingPhoto("StreetConcrete", 2.45f, 0.78f, 0.86f, 0.78f)
            };
            PrepareXinjiekouMaterials();
            NanjingCityData.Lot temple = FindNanjingTempleLot(city);
            var chunks = new Dictionary<Vector2Int, Transform>();
            batchingNanjingLots = true;
            for (int i = 0; i < city.lots.Length; i++)
            {
                NanjingCityData.Lot lot = city.lots[i];
                var cell = new Vector2Int(Mathf.FloorToInt(lot.x / 40f), Mathf.FloorToInt(lot.z / 40f));
                if (!chunks.TryGetValue(cell, out Transform chunk))
                {
                    chunk = new GameObject($"City block {cell.x},{cell.y}").transform;
                    chunk.SetParent(cityRoot, false);
                    chunks.Add(cell, chunk);
                }
                geometry = chunk;
                bool rotated = (lot.facing & 1) != 0;
                bool nearRoute = lot.x > -135 && lot.x < 25 && lot.z < -30 && lot.z > -132;
                Vector3 center = new Vector3(lot.x, 0, lot.z);
                float width = rotated ? lot.depth : lot.width, depth = rotated ? lot.width : lot.depth;
                Quaternion rotation = Quaternion.Euler(0, lot.facing * 90, 0);
                if (lot == temple) BuildNanjingTemple(center, width, depth, rotation, stone, tile);
                else if (!BuildXinjiekouHouse(center, width, depth, lot.floors, rotation, tile) &&
                    !BuildEvacuationRuin(center, width, depth, lot.floors, rotation, stone, tile))
                    House(center, width, depth, lot.floors, rotation, stone, tile,
                    nearRoute && !lot.commercial && i % 9 == 0 ? doorRoot : null, doors,
                    walls[(int)(NanjingValue(i, 0) * walls.Length)], lot.commercial, i, nearRoute);
            }
            batchingNanjingLots = false;
            foreach (Transform chunk in chunks.Values) Combine(chunk);
            // Box facades were already emitted as chunk meshes; don't duplicate them in Combine.
            foreach (var batch in nanjingBoxBatches)
            {
                geometry = batch.Key;
                foreach (var surfaces in batch.Value)
                    NanjingMesh("District facade batch " + surfaces.Key.name, surfaces.Value, surfaces.Key, false);
            }
            nanjingBoxBatches.Clear();
            geometry = streetRoot;
            foreach (NanjingCityData.Fixture fixture in city.fixtures)
            {
                Vector3 p = new Vector3(fixture.x, 0, fixture.z);
                if (fixture.kind == "utility")
                {
                    Cylinder("Weathered utility pole", p + Vector3.up * 3f, 0.11f, 6f, wood, true);
                    Cube("Pole crossbar", p + new Vector3(-0.2f, 5.5f, 0),
                        new Vector3(1.3f, 0.1f, 0.1f), wood);
                }
                else if (fixture.kind == "streetlamp")
                    StreetLamp(p);
            }
            foreach (NanjingCityData.Field field in city.fields)
            {
                var surface = new NanjingSurface(4);
                float x = field.x, z = field.z, w = field.width / 2, d = field.depth / 2;
                surface.Quad(new Vector3(x-w, 0.009f, z-d), new Vector3(x-w, 0.009f, z+d),
                    new Vector3(x+w, 0.009f, z+d), new Vector3(x+w, 0.009f, z-d), 3.2f);
                NanjingMesh("Cultivated field", surface, fieldSoil, false);
                BuildNanjingFurrows(field);
            }
            BuildXinjiekouStreet();
            Combine(streetRoot);
            geometry = cityRoot;
        }

        private void House(Vector3 center, float width, float depth, int floors, Quaternion heading,
            Material stone, Material tile, Transform doorRoot, List<PrototypeDoor> doors,
            Material wall, bool commercial, int variant, bool detailed)
        {
            float height = 2.65f * floors;
            if (doorRoot == null)
                Part("Masonry house shell", new Vector3(0, height * 0.5f, 0), new Vector3(width, height, depth), wall, true);
            else
            {
                float jamb = (width - 2.1f) * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("House return wall", new Vector3(side * (width - 0.26f) * 0.5f, 1.32f, 0),
                        new Vector3(0.26f, 2.64f, depth), wall, true);
                    Part("House door jamb", new Vector3(side * (1.05f + jamb * 0.5f), 1.1f, -depth * 0.5f),
                        new Vector3(jamb, 2.2f, 0.28f), wall, true);
                }
                Part("House rear wall", new Vector3(0, 1.32f, depth * 0.5f), new Vector3(width, 2.64f, 0.26f), wall, true);
                Part("House lintel", new Vector3(0, 2.43f, -depth * 0.5f), new Vector3(width, 0.46f, 0.28f), stone, true);
                Part("House ceiling and upper volume", new Vector3(0, (height + 2.38f) * 0.5f, 0),
                    new Vector3(width, height - 2.38f, depth), wall, true);
                var door = new GameObject("Interactive dwelling door").AddComponent<PrototypeDoor>();
                door.transform.SetParent(doorRoot, false);
                Quaternion worldHeading = FromSource(heading);
                door.transform.SetPositionAndRotation(FromSource(center) +
                    worldHeading * new Vector3(-1.05f, 0, -depth * 0.5f), worldHeading);
                door.Initialize(wood);
                doors.Add(door);
                Part("Dwelling flagstone floor", new Vector3(0, 0.018f, 0.1f), new Vector3(width - 0.42f, 0.03f, depth - 0.52f), riverStone);
                Part("Low household cabinet", new Vector3(width * 0.28f, 0.49f, depth * 0.31f),
                    new Vector3(1.1f, 0.98f, 0.56f), wood, true);
                Part("Rear sleeping platform", new Vector3(-width * 0.27f, 0.28f, depth * 0.30f),
                    new Vector3(1.0f, 0.56f, 1.64f), wood, true);
            }
            Part("Stone plinth band", new Vector3(0, 0.23f, depth * 0.5f),
                new Vector3(width + 0.08f, 0.46f, 0.14f), stone);
            if (doorRoot == null && !commercial)
            {
                Part("Recessed timber entry", new Vector3(0, 1.05f, -depth * 0.5f - 0.06f),
                    new Vector3(1.3f, 2.1f, 0.08f), wood);
                Part("Entrance lintel", new Vector3(0, 2.14f, -depth * 0.5f - 0.10f),
                    new Vector3(1.55f, 0.13f, 0.12f), stone);
            }
            for (int floor = commercial ? 1 : 0; floor < floors; floor++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 opening = new Vector3(side * width * 0.28f, 1.53f + 2.65f * floor, -depth * 0.5f - 0.09f);
                    NanjingWindow(center + heading * opening, heading, commercial, detailed, variant + floor + side);
                    Vector3 sideWindow = new Vector3(side * (width * 0.5f + 0.06f),
                        1.53f + 2.65f * floor, -depth * 0.15f);
                    NanjingWindow(center + heading * sideWindow, heading * Quaternion.Euler(0, -side * 90, 0),
                        false, detailed, variant + floor);
                }
            if (commercial)
            {
                for (int floor = 1; floor <= floors; floor++)
                    Part("Masonry floor cornice", new Vector3(0, floor * 2.65f - 0.12f, -depth * 0.5f - 0.1f),
                        new Vector3(width + 0.12f, 0.16f, 0.22f), stone);
                BuildNanjingShopfront(center, heading, width, depth, detailed, variant);
                for (int side = -1; side <= 1; side += 2)
                    Part("Shopfront stone pilaster", new Vector3(side * (width * 0.5f - 0.12f),
                        height * 0.5f, -depth * 0.5f - 0.08f), new Vector3(0.24f, height, 0.18f), stone);
                if (variant % 4 == 0)
                    Part("Moulded terrace coping", new Vector3(0, height + 0.14f, 0),
                        new Vector3(width + 0.26f, 0.28f, depth + 0.26f), plaster);
                else NanjingRoof(center + Vector3.up * height, width + 0.55f, depth + 0.62f, 0.86f, heading, tile);
            }
            else
                NanjingRoof(center + Vector3.up * height, width + 0.64f, depth + 0.67f,
                    0.8f + 0.21f * (variant % 5), heading, tile);

            void Part(string name, Vector3 p, Vector3 size, Material mat, bool collision = false) =>
                NanjingLotBox(name, center + heading * p, size, mat, collision, heading);
        }

        private void Pavilion(string name, Vector3 center, float width, float depth, float height, Quaternion heading, Material tile)
        {
            Cube(name, center + Vector3.up * (height * 0.5f + 0.19f),
                new Vector3(width * 0.75f, height, depth * 0.69f), darkTimber, true, heading);
            Cube("Gatehouse dressed stone podium", center + Vector3.up * 0.13f,
                new Vector3(width + 0.15f, 0.26f, depth + 0.1f), riverStone, true, heading);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = -4; i <= 4; i++)
                {
                    Vector3 p = center + heading * new Vector3(i * width / 8.6f, 0.22f, side * depth * 0.46f);
                    Cylinder("Lacquered gatehouse pillar", p + Vector3.up * (height * 0.51f), 0.13f, height * 1.02f, cinnabar);
                    Cylinder("Dressed column foot", p + Vector3.up * 0.08f, 0.22f, 0.17f, riverStone);
                    Cube("Bracket block", p + Vector3.up * (height - 0.05f), new Vector3(0.58f, 0.16f, 0.38f), darkTimber,
                        false, heading);
                    if (i < 4)
                        NanjingWindow(p + heading * new Vector3(width / 17.2f, height * 0.56f, -side * depth * 0.081f),
                            side > 0 ? heading * Quaternion.Euler(0, 180, 0) : heading, false, true, i + 4);
                }
                Cube("Painted eave beam", center + heading * new Vector3(0, height + 0.11f, side * depth * 0.46f),
                    new Vector3(width + 0.08f, 0.27f, 0.31f), cinnabar, false, heading);
            }
            NanjingRoof(center + Vector3.up * (height + 0.42f), width * 0.88f, depth * 0.92f, 1.46f, heading, tile);
            NanjingRoof(center + Vector3.up * (height - 0.05f), width + 1.63f, depth + 1.26f, 0.84f, heading, tile);
        }

        private void NanjingRoof(Vector3 center, float width, float depth, float rise, Quaternion heading, Material tile,
            bool collision = true)
        {
            var roof = new NanjingSurface(100);
            var soffit = new NanjingSurface(120);
            float w = width * 0.5f, d = depth * 0.5f, inset = Mathf.Min(w * 0.37f, d * 0.68f);
            Vector3 P(float x, float y, float z) => center + heading * new Vector3(x, y, z);
            float Height(float t) => rise * (0.25f * t + 0.75f * t * t);
            const int courses = 5;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < courses; i++)
                {
                    float a = i / (float)courses, b = (i + 1f) / courses;
                    float wa = w - inset * a, wb = w - inset * b;
                    float za = side * d * (1 - a), zb = side * d * (1 - b);
                    Vector3 left = P(-wa, Height(a), za), right = P(wa, Height(a), za);
                    Vector3 upperLeft = P(-wb, Height(b), zb), upperRight = P(wb, Height(b), zb);
                    if (side < 0) Course(left, upperLeft, upperRight, right);
                    else Course(right, upperRight, upperLeft, left);
                    if (side < 0)
                    {
                        Course(left, P(-wa, Height(a), -za), P(-wb, Height(b), -zb), upperLeft);
                        Course(right, upperRight, P(wb, Height(b), -zb), P(wa, Height(a), -za));
                    }
                }
                NanjingBeam("Tiled eave and drip edge", P(-w, 0.015f, side * d), P(w, 0.015f, side * d), 0.065f, tile);
                NanjingBeam("Eave end trim", P(side * w, 0.015f, -d), P(side * w, 0.015f, d), 0.065f, tile);
            }
            NanjingMesh("Swept hipped clay roof", roof, tile, collision);
            NanjingMesh("Roof underside and shadowed eaves", soffit, darkTimber, false);
            NanjingBeam("Raised semicircular tile ridge", P(-w + inset - 0.08f, rise + 0.06f, 0),
                P(w - inset + 0.08f, rise + 0.06f, 0), 0.095f, tile);
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 tip = P(end * (w - inset), rise + 0.04f, 0);
                NanjingBeam("Turned ridge end", tip, tip + heading * new Vector3(end * 0.31f, 0.16f, 0), 0.056f, tile);
            }

            void Course(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                roof.Quad(a, b, c, d, 2.1f);
                var drop = Vector3.down * 0.074f;
                soffit.Quad(d + drop, c + drop, b + drop, a + drop, 1.65f);
            }
        }

        private void BuildNanjingDock(Material stone, Material tile)
        {
            Cube("Raised waiting deck", new Vector3(-180, DockDeck * 0.5f, DockZ),
                new Vector3(12, DockDeck, 19), wood, true);
            Cube("Pier deck", new Vector3(-191.49f, DockDeck - 0.15f, DockZ), new Vector3(11.02f, 0.3f, 5), darkTimber, true);
            for (int i = 0; i < 32; i++)
            {
                float pitch = 11f / 32f;
                float x = -197 + (i + 0.5f) * pitch;
                Cube("Individual weathered deck plank", new Vector3(x, DockDeck + 0.020f, DockZ),
                    new Vector3(pitch - 0.018f, 0.036f, 4.98f + NanjingValue(i, 41) * 0.11f), i % 9 == 0 ? darkTimber : wood);
            }
            NanjingRamp("Pier entrance ramp", new Vector3(-172.7f, 0, DockZ), new Vector3(-174.2f, DockDeck, DockZ), 5f, wood);
            for (int side = -1; side <= 1; side += 2)
            {
                float fenceZ = DockZ + side * 9.35f;
                for (int post = 0; post <= 8; post++)
                    Cube("Dock fence post", new Vector3(-186 + post * 1.5f, 0.83f, fenceZ),
                        new Vector3(0.16f, 0.96f, 0.16f), wood, true);
                foreach (float y in new[] { 0.66f, 1.15f })
                    Cube("Dock fence rail", new Vector3(-180, y, fenceZ), new Vector3(12, 0.12f, 0.12f), wood, true);
                Cube("Dock gate post", new Vector3(-173.2f, 1.63f, DockZ + side * 2.7f), new Vector3(0.35f, 3.26f, 0.46f), wood, true);
                for (int i = 0; i < 4; i++)
                    Cube("Pier timber pile", new Vector3(-186 - 3.5f * i, -0.46f, DockZ + side * 2.23f),
                        new Vector3(0.3f, 1.59f, 0.3f), wood, true);
            }
            Cube("Dock gate beam", new Vector3(-173.2f, 3.24f, DockZ), new Vector3(0.6f, 0.38f, 6.16f), wood, true);
            NanjingRoof(new Vector3(-173.2f, 3.49f, DockZ), 6.9f, 1.52f, 0.53f, Quaternion.Euler(0, 90, 0), tile);
            StreetSign("上新河渡口", new Vector3(-172.86f, 3.14f, DockZ), 3.3f, Quaternion.Euler(0, -90, 0), plaster);
            Cube("Stone river landing", new Vector3(-184.8f, 0.15f, DockZ - 7.7f), new Vector3(1.9f, 0.27f, 3.2f), stone, true);
            ScannedProp("Crate", new Vector3(-181.2f, DockDeck, DockZ - 7.2f), 14);
            ScannedProp("Crate", new Vector3(-180.6f, DockDeck, DockZ - 7.4f), -9);
            ScannedProp("Barrel", new Vector3(-183, DockDeck, DockZ + 7.4f), 17);
            ScannedProp("Barrel", new Vector3(-183.8f, DockDeck, DockZ + 7.3f), -8);
            DressNanjingDock(stone, tile);
        }
    }
}
