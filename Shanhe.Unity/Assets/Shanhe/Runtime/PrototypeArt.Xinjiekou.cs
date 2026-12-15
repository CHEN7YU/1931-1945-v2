using UnityEngine;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private enum MarketFront { Tea, Rice, Arcade, Lane }

        private Material marketBrick, limewash, warmLimewash, wornStone, sootTile, paintedTimber;
        private Material floorTimber, teaGlaze, stoneware, cane, paper, wetStone, lanternPaper;

        private void PrepareXinjiekouMaterials()
        {
            marketBrick = NanjingPhoto("Brick", 1.65f, 0.62f, 0.54f, 0.47f);
            limewash = NanjingPhoto("StreetPlaster", 1.55f, 0.92f, 0.86f, 0.74f);
            warmLimewash = NanjingPhoto("StreetPlaster", 1.67f, 0.78f, 0.72f, 0.65f);
            wornStone = NanjingPhoto("StreetConcrete", 1.1f, 0.70f, 0.67f, 0.61f);
            sootTile = NanjingPhoto("StreetRoof", 1.1f, 0.45f, 0.50f, 0.52f);
            paintedTimber = NanjingPhoto("StreetTimber", 1.25f, 0.42f, 0.53f, 0.46f);
            wetStone = NanjingPhoto("Ground", 2.4f, 0.59f, 0.63f, 0.60f);
            wetStone.SetFloat("_BumpScale", 0.34f);
            floorTimber = NanjingPhoto("StreetTimber", 2.8f, 0.79f, 0.66f, 0.54f);
            floorTimber.SetFloat("_BumpScale", 0.25f);
            teaGlaze = Solid("Celadon with a soft glaze", new Color(0.57f, 0.68f, 0.56f), 0.02f, 0.72f);
            stoneware = Solid("Iron-glazed brown stoneware", new Color(0.32f, 0.22f, 0.14f), 0.01f, 0.54f);
            cane = Uniform("Worn cane and rush", new Color(0.55f, 0.42f, 0.27f));
            paper = Solid("Unbleached ledger and tea paper", new Color(0.8f, 0.73f, 0.58f), 0, 0.12f);
            lanternPaper = Uniform("Amber light through rice paper", new Color(0.83f, 0.63f, 0.37f));
            lanternPaper.SetColor("_EmissionColor", new Color(0.75f, 0.41f, 0.17f) * 0.68f);
        }

        private bool BuildXinjiekouHouse(Vector3 center, float width, float depth, int floors, Quaternion heading, Material tile)
        {
            bool innerPair = Mathf.Abs(Mathf.Abs(center.x) - 7.7f) < 0.05f &&
                (Mathf.Abs(center.z + 51.5f) < 0.05f || Mathf.Abs(center.z + 64.95f) < 0.05f);
            bool laneShop = At(-18.65f, -51.5f) || At(-17f, -67.5f) || At(18.7f, -67.5f);
            if (!innerPair && !laneShop) return false;
            MarketFront front = laneShop ? MarketFront.Lane :
                center.x < 0 && center.z > -60 ? MarketFront.Tea :
                center.x > 0 && center.z < -60 ? MarketFront.Rice : MarketFront.Arcade;
            bool tea = front == MarketFront.Tea;
            bool rice = front == MarketFront.Rice;
            bool open = tea || rice;
            bool arcade = front == MarketFront.Arcade;
            float w = width * 0.5f, d = depth * 0.5f;
            float face = -d, sill = 0.085f;
            float recess = arcade ? 1.32f : open ? 0.61f : 0.39f;
            float doorZ = face + recess, lintel = arcade ? 2.90f : 2.56f;
            float height = tea ? 5.18f : rice ? 4.93f :
                arcade ? 2.55f * floors + 0.57f : 4.30f;
            float opening = open ? 1.28f : (arcade ? w - 0.40f : 0.69f);
            Material exterior = arcade ? warmLimewash : front == MarketFront.Rice ? marketBrick : limewash;
            Material frame = front == MarketFront.Tea || arcade ? paintedTimber : darkTimber;
            Vector3 P(float x, float y, float z) => center + heading * new Vector3(x, y, z);

            Part("Rear masonry wall", 0, height * 0.5f, d - 0.13f, width, height, 0.26f, exterior, true);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Deep shop side wall", side * (w - 0.135f), height * 0.5f, 0.07f, 0.27f, height,
                    depth - 0.14f, exterior, true);
                Part("Stone foundation course", side * (w - 0.11f), 0.25f, 0.06f, 0.31f, 0.48f, depth - 0.02f, wornStone);
                if (tea)
                {
                    Part("Painted corner post over the masonry foot", side * (w - 0.06f), 1.48f, face + 0.15f,
                        0.22f, 2.50f, 0.34f, darkTimber);
                    Part("Belt course on the plaster return", side * (w - 0.088f), 3.02f, 0.04f,
                        0.28f, 0.13f, depth + 0.12f, frame);
                    for (int i = 0; i < 2; i++)
                    {
                        Quaternion returnWall = heading * Quaternion.Euler(0, -side * 90f, 0);
                        StreetBlock("Closed louver on the side wall", P(side * (w + 0.025f), 4.17f, -1.02f + 2.10f * i),
                            new Vector3(0.79f, 1.02f, 0.11f), darkTimber, false, returnWall, 0.019f);
                        for (int rail = 0; rail < 11; rail++)
                            Part("Weathered side window louver", side * (w + 0.09f), 3.74f + rail * 0.085f,
                                -1.02f + 2.10f * i, 0.072f, 0.046f, 0.69f, frame);
                    }
                }
                float wing = w - opening;
                if (!arcade)
                {
                    if (rice && side > 0)
                    {
                        BreachedShopfront(wing);
                        continue;
                    }
                    Part("Recessed timber frontage", side * (opening + wing * 0.5f), lintel * 0.5f, doorZ,
                        wing, lintel, 0.18f, open ? frame : exterior, true);
                    Jamb(side * opening, sill, lintel, doorZ);
                    Part("Lower dado beneath the shop sash", side * (opening + wing * 0.5f), 0.43f, doorZ - 0.15f,
                        wing - 0.22f, 0.67f, 0.16f, darkTimber);
                    Sash(side * (opening + wing * 0.5f), 1.54f, doorZ - 0.17f, wing - 0.38f, 1.18f, false);
                }
                else
                {
                    float post = side * (w - 0.28f);
                    Part("Recessed arcade pier", post, lintel * 0.5f, face + 0.18f, 0.49f, lintel, 0.53f, marketBrick, true);
                    Part("Granite pier footing", post, 0.31f, face + 0.18f, 0.61f, 0.62f, 0.65f, wornStone);
                    Part("Arcade pier abacus", post, lintel - 0.095f, face + 0.15f, 0.60f, 0.18f, 0.64f, wornStone);
                    Part("Upper-storey brick pilaster", post, (height + lintel) * 0.5f, face - 0.06f,
                        0.24f, height - lintel, 0.20f, marketBrick);
                    Part("Shop window behind the colonnade", side * w * 0.50f, 1.64f, doorZ,
                        w - 0.34f, 1.58f, 0.17f, frame);
                    Sash(side * w * 0.50f, 1.64f, doorZ - 0.108f, w - 0.55f, 1.31f, false);
                }
            }
            if (!open)
                Part("Closed shop behind the setback", 0, lintel * 0.5f, doorZ + 0.14f, width - 0.38f, lintel, 0.23f,
                    arcade ? darkTimber : exterior, true);

            Part("Threshold stone", 0, sill * 0.5f, doorZ - 0.25f, open ? 2.63f : width - 0.42f, sill, 0.80f, wornStone, true);
            Part("Upper storey joists and plaster ceiling", 0, lintel + 0.105f, 0.025f,
                width, 0.21f, depth + 0.045f, darkTimber, true);
            Part("Lintel above the recessed entrance", 0, lintel + 0.135f, face + 0.10f,
                width + 0.04f, 0.31f, 0.32f, marketBrick, true);
            Part("Decorative lintel drip moulding", rice ? -1.15f : 0, lintel + 0.29f, face - 0.07f,
                rice ? width - 2.33f : width + 0.19f, 0.10f, 0.31f, wornStone);
            for (int floor = 0; floor < (arcade ? floors - 1 : 1); floor++)
            {
                float low = lintel + 0.29f + 2.38f * floor;
                float high = arcade && floor < floors - 2 ? low + 2.38f : height;
                bool wide = arcade || tea;
                float paneWidth = wide ? width * 0.19f : width * 0.16f;
                float bottom = low + 0.36f, top = high - 0.29f;
                Part("Upper facade window apron", 0, (low + bottom) * 0.5f, face + 0.11f,
                    width, bottom - low, 0.33f, exterior, true);
                Part("Masonry over upper casements", rice ? -1.19f : 0, (high + top) * 0.5f, face + 0.11f,
                    rice ? width - 2.38f : width, high - top, 0.33f, exterior, true);
                float previous = -w;
                int bays = wide ? 3 : 2;
                for (int i = 0; i < bays; i++)
                {
                    bool breach = rice && i == bays - 1;
                    float x = breach ? 2.32f : Mathf.Lerp(-w * 0.64f, w * 0.64f, i / (float)(bays - 1));
                    float span = breach ? 2.66f : paneWidth;
                    float start = x - span * 0.5f;
                    Part("Solid masonry between inset casements", (previous + start) * 0.5f, (bottom + top) * 0.5f,
                        face + 0.11f, start - previous, top - bottom, 0.33f, exterior, true);
                    if (breach) BreachedUpperStorey(x, bottom, top, span);
                    else Sash(x, (bottom + top) * 0.5f, face + 0.19f, span, top - bottom, true);
                    if (arcade)
                        Part("Stone hood mould above casement", x, top + 0.06f, face - 0.012f,
                            paneWidth + 0.15f, 0.105f, 0.33f, wornStone);
                    previous = x + span * 0.5f;
                }
                Part("End pier alongside the last casement", (previous + w) * 0.5f, (bottom + top) * 0.5f,
                    face + 0.11f, w - previous, top - bottom, 0.33f, exterior, true);
                if (arcade)
                    Part("Pressed stone belt course under the windows", 0, low + 0.19f, face - 0.03f,
                        width + 0.08f, 0.098f, 0.33f, wornStone);
            }
            if (arcade)
            {
                Part("Stepped parapet broad cornice", 0, height - 0.11f, face + 0.12f,
                    width + 0.21f, 0.20f, 0.52f, wornStone);
                for (int tier = 0; tier < 3; tier++)
                    Part("Stepped masonry roof parapet", 0, height + 0.12f + tier * 0.23f, face + 0.15f,
                        width * (1f - 0.27f * tier), 0.24f, 0.29f, tier == 2 ? wornStone : exterior);
                Part("Arcade flat roof behind the parapet", 0, height - 0.17f, 0, width - 0.09f, 0.22f, depth, sootTile, true);
            }
            else
                MarketTileRoof(P(0, height - 0.025f, 0), heading, width + 0.46f, depth + 0.63f,
                    rice ? 1.20f : 0.85f, tile, front, damagedEave: rice);

            string title = front switch
            {
                MarketFront.Tea => "永和茶莊",
                MarketFront.Rice => "裕民米舖",
                MarketFront.Arcade => center.z < -60 ? "同春藥號" : "金陵布行",
                _ => center.z > -60 ? "秦淮書社" : "福順雜貨"
            };
            StreetSign(title, P(0, lintel - 0.04f, doorZ - 0.22f), arcade ? width * 0.57f : 2.43f, heading, frame,
                new Color(0.91f, 0.79f, 0.54f));
            if (open)
            {
                MarketTileRoof(P(0, lintel + 0.41f, face - 0.40f), heading, width * 0.95f, 1.78f, 0.30f, tile, null,
                    damagedEave: front == MarketFront.Rice);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * w * 0.80f;
                    bool broken = rice && side > 0;
                    NanjingBeam(broken ? "Broken eave bracket" : "Diagonal eave bracket", P(x, 2.17f, face + 0.08f),
                        broken ? P(x - 0.22f, 2.42f, face - 0.30f) : P(x, 2.91f, face - 0.94f),
                        0.052f, broken ? charredWood : darkTimber);
                    Part("Granite corner boot", x, 0.21f, face + 0.16f, 0.34f, 0.39f, 0.48f, wornStone);
                    if (!broken) MarketLantern(P(x * 0.78f, 2.30f, face - 0.46f), 0.92f, 0.45f);
                }
                if (tea)
                    StreetSign("新街口", P(w + 0.03f, 2.37f, face + 0.65f), 1.21f,
                        heading * Quaternion.Euler(0, -90, 0), paintedTimber, new Color(0.89f, 0.83f, 0.69f));
                DressMarketInterior(center + Vector3.up * sill, heading, width, depth, lintel - sill, tea);
            }
            if (arcade || rice)
            {
                float x = w - 0.40f;
                Pipe(P(x, height - 0.15f, face - 0.24f), P(x, rice ? 3.47f : 0.18f, face - 0.24f), 0.053f, metal);
                if (rice) Pipe(P(x - 0.25f, 0.18f, face - 0.29f), P(x + 0.22f, 2.11f, face - 0.47f), 0.053f, metal);
                for (int band = 0; band < 4; band++)
                {
                    if (rice && band == 2) continue;
                    Part("Iron downpipe strap", x, 0.72f + band * (height - 1.3f) / 4f, face - 0.25f, 0.16f, 0.048f, 0.16f, black);
                }
            }
            return true;

            bool At(float x, float z) => Mathf.Abs(center.x - x) < 0.05f && Mathf.Abs(center.z - z) < 0.05f;

            void Part(string name, float x, float y, float z, float sx, float sy, float sz, Material material, bool solid = false) =>
                NanjingLotBox(name, P(x, y, z), new Vector3(sx, sy, sz), material, solid, heading);

            void Jamb(float x, float low, float high, float z) =>
                Part("Worn solid timber door jamb", x, (low + high) * 0.5f, z - 0.12f, 0.145f, high - low, 0.19f, frame);

            void BreachedShopfront(float wing)
            {
                float x = opening + wing * 0.5f;
                Part("Last standing ground-floor masonry", x, 0.38f, doorZ, wing, 0.76f, 0.25f, scorchedBrick, true);
                Part("Charred transom over the blown-out storefront", x, 2.39f, doorZ, wing, 0.34f, 0.21f, charredWood);
                Jamb(opening, sill, lintel, doorZ);
                Part("Interior wall behind the blown-out storefront", x, 1.43f, doorZ + 0.92f, wing, 2.16f, 0.22f, scorchedBrick, true);
                NanjingBeam("Hanging window frame", P(x + 0.76f, 2.30f, doorZ - 0.11f),
                    P(x + 0.53f, 1.12f, doorZ - 0.34f), 0.047f, charredWood);
                NanjingBeam("Half of the broken front sash", P(x - 0.55f, 0.78f, doorZ - 0.18f),
                    P(x - 0.72f, 1.53f, doorZ - 0.38f), 0.057f, charredWood);
                NanjingBeam("Fallen framing across the broken sill", P(x - 0.58f, 0.12f, face - 0.64f),
                    P(x + 0.41f, 1.19f, doorZ + 0.22f), 0.093f, charredWood);
                NanjingSoot(P(x, 0.041f, face - 0.07f), heading * Vector3.right * 1.58f, heading * Vector3.forward * 1.01f);
                NanjingDebris(P(x, 0, face - 0.29f), 1.04f, 0.60f, scorchedBrick, 901);
                for (int i = 0; i < 10; i++)
                {
                    float f = NanjingValue(i, 578);
                    StreetBlock("Clay eave tiles scattered under the wall", P(x + (f - 0.5f) * 2.12f, 0.07f,
                        face - NanjingValue(i, 579) * 0.79f), new Vector3(0.14f, 0.046f, 0.24f),
                        sootTile, false, heading * Quaternion.Euler(i * 6f, f * 174f, -9f), 0.01f);
                }
                burningStructureVents.Add((P(x + 0.38f, 1.06f, doorZ + 0.45f), 0.82f, 1.30f, false));
            }

            void BreachedUpperStorey(float x, float bottom, float top, float span)
            {
                for (int side = -1; side <= 1; side += 2)
                    for (int row = 0; row < 9; row++)
                    {
                        float brickWidth = 0.12f + NanjingValue(row, 581 + side) * (side > 0 ? 0.28f : 0.39f);
                        float y = bottom + (top - bottom) * (row + 0.51f) / 9;
                        Part("Exposed broken courses at the wall breach", x + side * (span - brickWidth) * 0.5f,
                            y, face + 0.08f, brickWidth, (top - bottom) / 9 + 0.012f, 0.35f,
                            row % 3 == 2 ? exterior : scorchedBrick);
                    }
                for (int i = 0; i < 7; i++)
                {
                    float at = x + (i - 3) * 0.36f;
                    float drop = 0.22f + NanjingValue(i, 505) * 0.48f;
                    NanjingBeam("Scorched joists hanging into the wall breach", P(at, height - 0.02f, face + 0.76f),
                        P(at - 0.13f, height - drop, face - 0.18f), 0.045f, charredWood);
                }
                NanjingBeam("Slumped upper-storey window frame", P(x - 1.01f, bottom + 0.09f, face - 0.05f),
                    P(x + 0.86f, bottom + 0.39f, face + 0.26f), 0.065f, charredWood);
                NanjingSoot(P(x - 1.39f, (top + bottom) * 0.5f, face - 0.06f),
                    heading * Vector3.right * 0.67f, Vector3.up * 0.85f);
                NanjingSoot(P(x - 0.15f, bottom - 0.26f, face - 0.061f),
                    heading * Vector3.right * 1.51f, Vector3.up * 0.31f);
                burningStructureVents.Add((P(x, bottom + 0.40f, face + 0.22f), 1.27f, 1.20f, true));
                burningStructureVents.Add((P(x - 0.43f, height + 0.02f, face + 0.94f), 1.14f, 1.38f, false));
            }

            void Sash(float x, float y, float z, float sx, float sy, bool upper)
            {
                Part("Shaded backing deep inside sash", x, y, z + 0.13f, sx + 0.018f, sy + 0.012f, 0.07f, darkTimber);
                Part("Rippled layered window glazing", x, y, z + 0.086f, sx - 0.047f, sy - 0.05f, 0.026f, glass);
                Part("Projecting stone sill with drip", x, y - sy * 0.5f, z - 0.085f, sx + 0.18f, 0.11f, 0.45f, wornStone);
                for (int column = -2; column <= 2; column++)
                    Part("Inset sash mullion", x + column * sx * 0.24f, y, z, 0.043f, sy + 0.012f, 0.11f, frame);
                for (int course = -1; course <= 1; course++)
                    Part("Inset sash horizontal rail", x, y + course * sy * 0.43f, z, sx, 0.052f, 0.11f, frame);
                if (upper && !arcade)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float trimX = x + side * sx * 0.60f;
                        Part("Open folded shutter edge", trimX, y, z - 0.23f, 0.16f, sy, 0.06f, frame);
                        for (int i = 0; i < 13; i++)
                            Part("Weathered shutter louver", trimX, y + sy * (i / 14f - 0.42f), z - 0.27f,
                                0.15f, 0.034f, 0.061f, wood);
                    }
            }
        }

        private void MarketTileRoof(Vector3 center, Quaternion heading, float width, float depth, float rise,
            Material tile, MarketFront? gable, bool damagedEave = false)
        {
            Vector3 P(float x, float y, float z) => center + heading * new Vector3(x, y, z);
            float w = width * 0.5f, d = depth * 0.5f;
            var roof = new NanjingSurface(4500);
            var oldTiles = new NanjingSurface(1100);
            var underside = new NanjingSurface(128);
            var gables = new NanjingSurface(96);
            int columns = Mathf.CeilToInt(width / 0.18f), rows = Mathf.Max(3, Mathf.CeilToInt(d / 0.29f));
            float pitch = width / columns;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < rows; row++)
                {
                    float a = row / (float)rows, b = (row + 1f) / rows;
                    if (!damagedEave || side > 0) RoofBoards(-w, w, side, a, b);
                    for (int i = 0; i < columns; i++)
                    {
                        float x = -w + (i + 0.5f) * pitch;
                        if (damagedEave && side < 0)
                        {
                            float wear = NanjingValue(i, 522) * 0.45f;
                            if (x > 0.8f + wear && x < 3.88f - wear && a + wear * 0.75f < 0.77f) continue;
                            RoofBoards(x - pitch * 0.5f, x + pitch * 0.5f, side, a, b);
                        }
                        NanjingSurface course = NanjingValue(i + row * columns, 41 + side) < 0.23f ? oldTiles : roof;
                        float old = (NanjingValue(i, 70 + row) - 0.5f) * 0.016f;
                        for (int facet = 0; facet < 4; facet++)
                        {
                            float u = facet / 4f, v = (facet + 1f) / 4f;
                            Floor(course, Tile(u, a), Tile(u, b), Tile(v, b), Tile(v, a), side);
                        }
                        Vector3 Tile(float u, float t) => P(x + (u - 0.5f) * pitch,
                            Rise(t) + Mathf.Sin(u * Mathf.PI) * pitch * 0.31f + old * Mathf.Sin(Mathf.PI * t),
                            side * d * (1 - t));
                    }
                }
                if (!damagedEave || side > 0)
                    NanjingBeam("Dark timber eave fascia", P(-w, -0.035f, side * d), P(w, -0.035f, side * d), 0.068f, darkTimber);
                else
                {
                    NanjingBeam("Broken eave fascia", P(-w, -0.035f, -d), P(1.1f, -0.035f, -d), 0.068f, charredWood);
                    if (w > 3.7f)
                        NanjingBeam("Broken eave fascia", P(3.69f, -0.035f, -d), P(w, -0.035f, -d), 0.068f, charredWood);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = 1.27f + i * 0.43f;
                        NanjingBeam("Charred rafters exposed by the broken tiles", P(x, rise - 0.04f, 0),
                            P(x + NanjingValue(i, 23) * 0.12f, -0.11f, -d * (0.38f + NanjingValue(i, 38) * 0.69f)),
                            0.048f, charredWood);
                    }
                }
                if (gable == MarketFront.Rice || gable == MarketFront.Lane)
                    for (int i = 0; i < 3; i++)
                    {
                        float top = Rise((i + 1) / 3f) + 0.14f;
                        NanjingLotBox("Stepped gable side coping", P(side * (w - 0.10f), top * 0.5f, 0),
                            new Vector3(0.24f, top, depth * (1f - i * 0.32f)), i == 2 ? wornStone : marketBrick, false, heading);
                    }
                else if (gable == MarketFront.Tea)
                    for (int slope = -1; slope <= 1; slope += 2)
                        for (int row = 0; row < rows; row++)
                        {
                            float a = row / (float)rows, b = (row + 1f) / rows;
                            float x = side * (w - 0.23f);
                            float z = slope * Mathf.Max(0, d * (1 - a) - 0.31f);
                            float next = slope * Mathf.Max(0, d * (1 - b) - 0.31f);
                            if (Mathf.Abs(z - next) < 0.001f) continue;
                            Vector3 low = P(x, -0.04f, z), high = P(x, Rise(a) + 0.049f, z);
                            Vector3 lowNext = P(x, -0.04f, next), highNext = P(x, Rise(b) + 0.049f, next);
                            Floor(gables, low, high, highNext, lowNext, side * slope);
                        }
            }
            NanjingMesh("Individually curved clay tile courses", roof, tile, false);
            NanjingMesh("Reused soot-dark clay roof tiles", oldTiles, sootTile, false);
            NanjingMesh("Shadowed roof boards and soffit", underside, darkTimber, false);
            if (gable == MarketFront.Tea)
                NanjingMesh("Plaster gables beneath the projecting verge", gables, limewash, false);
            NanjingBeam("Rounded overlapping ridge caps", P(-w, rise + 0.062f, 0), P(w, rise + 0.062f, 0), 0.097f, sootTile);

            float Rise(float t) => rise * t * (0.50f + 0.50f * t);
            void RoofBoards(float left, float right, int side, float a, float b) =>
                Floor(underside, P(left, Rise(a) - 0.082f, side * d * (1 - a)),
                    P(left, Rise(b) - 0.082f, side * d * (1 - b)),
                    P(right, Rise(b) - 0.082f, side * d * (1 - b)), P(right, Rise(a) - 0.082f, side * d * (1 - a)), -side);

            void Floor(NanjingSurface mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 e, int side)
            {
                if (side < 0) mesh.Quad(a, b, c, e, 1.1f);
                else mesh.Quad(e, c, b, a, 1.1f);
            }
        }

        private void DressMarketInterior(Vector3 center, Quaternion heading, float width, float depth, float ceiling, bool tea)
        {
            float w = width * 0.5f, d = depth * 0.5f;
            Vector3 P(float x, float y, float z) => center + heading * new Vector3(x, y, z);
            for (int i = 0; i < 30; i++)
            {
                float pitch = (width - 0.50f) / 30f;
                float x = -w + 0.25f + pitch * (i + 0.5f);
                float join = (NanjingValue(i, 37) - 0.5f) * depth * 0.54f;
                Part("Staggered timber floorboard", x, -0.021f, (join - d + 0.85f) * 0.5f,
                    pitch - 0.007f, 0.040f, join + d - 0.855f, floorTimber);
                Part("Staggered timber floorboard", x, -0.019f, (join + d - 0.25f) * 0.5f,
                    pitch - 0.007f, 0.040f, d - 0.255f - join, floorTimber);
            }
            Part("Raised timber interior floor", 0, -0.046f, 0.32f, width - 0.50f, 0.081f, depth - 1.16f, darkTimber, true);
            for (int i = 0; i < 8; i++)
                Part("Exposed ceiling joist", 0, ceiling - 0.043f, Mathf.Lerp(-d + 0.62f, d - 0.24f, i / 7f),
                    width - 0.34f, 0.16f, 0.12f, darkTimber);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (w - 0.28f);
                Part("Low timber wall lining", x, 0.38f, 0.36f, 0.083f, 0.75f, depth - 1.30f, darkTimber);
                Part("Timber cap over the wall lining", x, 0.766f, 0.36f, 0.16f, 0.052f, depth - 1.24f, wood);
                if (tea)
                    Part("Smooth interior limewash above the lining", x, 1.57f, 0.32f, 0.038f, 1.67f, depth - 1.13f, plaster);
            }
            float rear = d - 0.52f;
            float shelfSpan = tea ? width * 0.59f : width * 0.53f;
            Part("Storage cabinet backing", 0, 1.13f, rear + 0.12f, shelfSpan, 1.98f, 0.12f, darkTimber);
            for (int i = 0; i < 4; i++)
            {
                float x = (i / 3f - 0.5f) * shelfSpan;
                Part("Storage cabinet upright", x, 1.14f, rear - 0.11f, 0.095f, 2.12f, 0.42f, paintedTimber);
            }
            for (int row = 0; row < 3; row++)
            {
                float y = 0.54f + row * 0.51f;
                Part("Front-lipped cabinet shelf", 0, y, rear - 0.10f, shelfSpan, 0.071f, 0.43f, wood);
                for (int i = 0; i < 9; i++)
                {
                    if ((i + 2 * row) % 7 == 0) continue;
                    float x = (i - 4f) * shelfSpan / 10f;
                    float scale = 0.72f + 0.28f * NanjingValue(i, row + 12);
                    if (tea && (i + row) % 3 == 0)
                    {
                        StreetBlock("Hand-wrapped tea packet", P(x, y + 0.102f, rear - 0.18f),
                            new Vector3(0.21f * scale, 0.13f, 0.19f), paper, false, heading, 0.022f);
                        Part("Cord around the tea packet", x, y + 0.112f, rear - 0.18f, 0.011f, 0.131f, 0.194f, cane);
                    }
                    else MarketPot(P(x, y + 0.04f, rear - 0.15f), scale, (row + i) % 4 <= 1 ? teaGlaze : stoneware);
                }
            }
            Part("Paneled shop counter body", -w * 0.65f, 0.40f, 0.15f, 0.69f, 0.79f, 1.82f, paintedTimber, true);
            Part("Counter slab with worn front edge", -w * 0.65f, 0.83f, 0.15f, 0.83f, 0.11f, 1.94f, wood, true);
            for (int i = 0; i < 3; i++)
            {
                Part("Counter inset wood panel", -w * 0.65f + 0.35f, 0.39f, i * 0.49f - 0.34f,
                    0.024f, 0.50f, 0.35f, darkTimber);
                MarketPot(P(-w * 0.65f - 0.06f, 0.887f, 0.09f + i * 0.29f), 0.73f + 0.11f * i,
                    i == 0 ? teaGlaze : stoneware);
            }
            if (tea)
            {
                var table = new Vector3(w * 0.59f, 0, 0.39f);
                StreetBlock("Tea table top with rubbed edges", P(table.x, 0.72f, table.z),
                    new Vector3(1.06f, 0.085f, 0.94f), wood, true, heading, 0.016f);
                for (int side = -1; side <= 1; side += 2)
                    Part("Recessed table apron", table.x, 0.629f, table.z + side * 0.374f, 0.90f, 0.11f, 0.075f, darkTimber);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        NanjingBeam("Splayed tea table leg", P(table.x + x * 0.44f, 0.008f, table.z + z * 0.37f),
                            P(table.x + x * 0.39f, 0.68f, table.z + z * 0.33f), 0.046f, darkTimber);
                Part("Tea tray", table.x, 0.785f, table.z, 0.58f, 0.045f, 0.42f, darkTimber);
                Vector3 pot = P(table.x - 0.10f, 0.807f, table.z);
                MarketPot(pot, 0.64f, stoneware);
                NanjingBeam("Teapot spout root", P(table.x - 0.05f, 0.89f, table.z), P(table.x + 0.027f, 0.94f, table.z),
                    0.025f, stoneware);
                NanjingBeam("Curved spout mouth", P(table.x + 0.027f, 0.94f, table.z), P(table.x + 0.059f, 0.989f, table.z),
                    0.017f, stoneware);
                Vector3 last = P(table.x - 0.135f, 1.005f, table.z);
                for (int i = 1; i <= 8; i++)
                {
                    float a = i * Mathf.PI / 8;
                    Vector3 next = P(table.x - 0.155f - 0.105f * Mathf.Sin(a), 0.939f + 0.066f * Mathf.Cos(a), table.z);
                    NanjingBeam("Rounded teapot handle", last, next, 0.012f, stoneware);
                    last = next;
                }
                for (int i = 0; i < 3; i++)
                    MarketPot(P(table.x + 0.14f, 0.807f, table.z + (i - 1) * 0.12f), 0.34f, teaGlaze, bowl: true);
                foreach (float z in new[] { -0.46f, 1.24f })
                {
                    Part("Woven square stool seat", table.x, 0.41f, z, 0.39f, 0.036f, 0.37f, cane);
                    for (int a = -1; a <= 1; a += 2)
                        for (int b = -1; b <= 1; b += 2)
                            Part("Stool leg", table.x + a * 0.145f, 0.20f, z + b * 0.132f, 0.046f, 0.40f, 0.045f, wood);
                }
                StreetSign("清香", P(w - 0.29f, 1.72f, 0.48f), 1.02f,
                    heading * Quaternion.Euler(0, 90, 0), darkTimber, new Color(0.79f, 0.67f, 0.48f));
            }
            else
                for (int i = 0; i < 4; i++)
                    Sphere("Tied rice sack", P(w * 0.68f, 0.21f + i / 2 * 0.23f, 1.15f + i % 2 * 0.51f),
                        new Vector3(0.68f, 0.51f, 0.48f), cane);
            Vector3 shade = P(w * 0.29f, ceiling - 0.42f, 0.42f);
            MarketLantern(shade, 1f, 0.35f);
            MarketLamp(P(w * 0.29f, ceiling - 0.61f, 0.42f), new Color(1f, 0.75f, 0.49f), 5.6f, 2.65f);
            MarketLamp(P(0, 1.78f, -d + 0.93f), new Color(0.72f, 0.84f, 1f), 3.4f, 1.25f);

            void Part(string name, float x, float y, float z, float sx, float sy, float sz, Material mat, bool solid = false) =>
                NanjingLotBox(name, P(x, y, z), new Vector3(sx, sy, sz), mat, solid, heading);
        }

        private void MarketPot(Vector3 foot, float scale, Material glaze, bool bowl = false)
        {
            var profile = bowl
                ? new[] { (0f, 0.084f), (0.046f, 0.086f), (0.133f, 0.16f), (0.147f, 0.156f), (0.133f, 0.14f), (0.056f, 0.075f), (0.055f, 0.001f) }
                : new[] { (0f, 0.085f), (0.023f, 0.091f), (0.062f, 0.118f), (0.166f, 0.138f), (0.268f, 0.112f),
                    (0.284f, 0.076f), (0.312f, 0.076f), (0.322f, 0.085f), (0.340f, 0.062f), (0.344f, 0.022f), (0.366f, 0.015f) };
            const int segments = 32;
            var vertices = new Vector3[profile.Length * (segments + 1)];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(profile.Length - 1) * segments * 6];
            int face = 0;
            for (int row = 0; row < profile.Length; row++)
            {
                var (y, r) = profile[row];
                var (y0, r0) = profile[Mathf.Max(0, row - 1)];
                var (y1, r1) = profile[Mathf.Min(profile.Length - 1, row + 1)];
                for (int i = 0; i <= segments; i++)
                {
                    float a = 2f * Mathf.PI * i / segments;
                    var radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    int at = row * (segments + 1) + i;
                    vertices[at] = foot + (radial * r + Vector3.up * y) * scale;
                    normals[at] = (radial * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
                    uv[at] = new Vector2((float)i / segments, y / 0.366f);
                    if (i == segments || row == profile.Length - 1) continue;
                    int above = at + segments + 1;
                    triangles[face++] = at;
                    triangles[face++] = at + 1;
                    triangles[face++] = above + 1;
                    triangles[face++] = at;
                    triangles[face++] = above + 1;
                    triangles[face++] = above;
                }
            }
            var mesh = new Mesh { name = bowl ? "Thrown ceramic teacup" : "Thrown stoneware jar with lid",
                vertices = vertices, normals = normals, uv = uv, triangles = triangles };
            mesh.RecalculateTangents();
            owned.Add(mesh);
            var clay = new GameObject(mesh.name);
            clay.transform.SetParent(geometry, false);
            clay.AddComponent<MeshFilter>().sharedMesh = mesh;
            clay.AddComponent<MeshRenderer>().sharedMaterial = glaze;
        }

        private void MarketLantern(Vector3 center, float size, float suspension = 0f)
        {
            if (suspension > 0)
                NanjingBeam("Lantern wire and hook", center + Vector3.up * (0.13f * size),
                    center + Vector3.up * suspension, 0.009f, black);
            Sphere("Warm silk lantern shade", center, new Vector3(0.25f, 0.31f, 0.25f) * size, lanternPaper);
            foreach (float rim in new[] { -0.144f, 0.144f })
                Cylinder("Dark wooden lantern finial", center + Vector3.up * (rim * size), 0.073f * size, 0.030f, darkTimber);
            for (int i = 0; i < 8; i++)
            {
                var radial = Quaternion.Euler(0, i * 45, 0) * Vector3.forward;
                Vector3 point = center - Vector3.up * (0.14f * size) + radial * (0.057f * size);
                for (int j = 1; j <= 6; j++)
                {
                    float t = j / 6f;
                    Vector3 next = center + (Vector3.up * (0.28f * (t - 0.5f)) +
                        radial * (0.057f + 0.070f * Mathf.Sin(t * Mathf.PI))) * size;
                    NanjingBeam("Lantern shade rib", point, next, 0.0028f, cane);
                    point = next;
                }
            }
        }

        private void MarketLamp(Vector3 position, Color color, float range, float intensity)
        {
            var source = new GameObject("Local storefront bounce light").transform;
            source.SetParent(geometry, false);
            source.localPosition = position;
            Light light = source.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
        }

        private void BuildXinjiekouStreet()
        {
            var road = new NanjingSurface(420);
            var soaked = new NanjingSurface(105);
            for (int i = -19; i < 19; i++)
            {
                float x = i * 0.61f;
                if (Mathf.Abs(x) < 2.65f) continue;
                for (int j = -2; j <= 2; j++)
                {
                    bool wet = (j <= -1 && i > 5 && i < 13) || (j == 2 && i > -16 && i < -8);
                    float y = 0.024f + (2 - Mathf.Abs(j)) * 0.005f;
                    float a = x + (j % 2 == 0 ? 0 : 0.24f);
                    float b = -58.5f + a / 24f + j * 0.43f;
                    float skew = (NanjingValue(i + 40, j + 31) - 0.5f) * 0.04f;
                    var target = wet ? soaked : road;
                    target.Quad(new Vector3(a, y, b), new Vector3(a + skew, y, b + 0.424f),
                        new Vector3(a + 0.602f + skew, y, b + 0.449f), new Vector3(a + 0.602f, y, b + 0.025f), 2.4f);
                }
            }
            NanjingMesh("Crowned and repaired Xinjiekou setts", road, avenueSetts, false);
            NanjingMesh("Dark damp setts beside the drains", soaked, wetStone, false);
            foreach (float x in new[] { -12.8f, -6.1f, 7.8f, 12.8f })
                for (int i = 0; i < 8; i++)
                {
                    float at = x + (i - 3.5f) * 0.61f;
                    float z = (x < 0 ? -56.47f : -59.0f) + (NanjingValue(i, (int)x + 50) - 0.5f) * 0.083f;
                    if (at < -6.15f && at > -9.17f) continue;
                    StreetBlock("Weathered stone drain cap", new Vector3(at, 0.055f, z),
                        new Vector3(0.589f, 0.104f, 0.32f), i % 3 == 0 ? riverStone : wornStone, false, bevel: 0.025f);
                }
            Vector3 verge = new Vector3(4.25f, 0, -57.78f);
            for (int side = 0; side < 12; side++)
            {
                float a = side * 30f;
                Vector3 p = verge + Quaternion.Euler(0, a, 0) * Vector3.forward * 1.03f;
                StreetBlock("Low stone edging around the road verge", p + Vector3.up * 0.103f,
                    new Vector3(0.52f, 0.20f, 0.15f), wornStone, true, Quaternion.Euler(0, a, 0), bevel: 0.024f);
                if (side % 3 != 1)
                    Reeds(Vector3.Lerp(verge, p, 0.80f) + Vector3.up * 0.045f, 0.18f, side + 150);
            }
            Cylinder("Earth inside the road verge", verge + Vector3.up * 0.046f, 0.96f, 0.085f, fieldSoil);
            Vector3 fork = verge + new Vector3(0.15f, 2.58f, 0.08f);
            NanjingBeam("Bare winter tree trunk", verge + Vector3.up * 0.075f, fork, 0.13f, darkTimber);
            for (int i = 0; i < 7; i++)
            {
                var radial = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward;
                Vector3 root = fork - Vector3.up * (i % 3 * 0.20f);
                Vector3 bend = root + radial * 0.70f + Vector3.up * (0.32f + 0.81f * NanjingValue(i, 17));
                Vector3 tip = bend + radial * 0.69f + Vector3.up * (0.29f + 0.56f * NanjingValue(i, 19));
                NanjingBeam("Forked winter branch", root, bend, 0.047f, darkTimber);
                NanjingBeam("Outer winter branch", bend, tip, 0.025f, darkTimber);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 twig = Vector3.Lerp(bend, tip, side < 0 ? 0.25f : 0.55f);
                    Vector3 end = twig + radial * 0.35f + Vector3.Cross(radial, Vector3.up) * (side * 0.29f) +
                        Vector3.up * (0.41f + 0.22f * NanjingValue(i, side + 31));
                    NanjingBeam("Winter branch tip", twig, end, 0.01f, darkTimber);
                }
            }
            Cylinder("Tree trunk collision", verge + new Vector3(0.07f, 1.22f, 0.04f), 0.15f, 2.45f, darkTimber, true)
                .GetComponent<MeshRenderer>().enabled = false;
            CrateTable(ManifestDesk, withLantern: false);
            MarketLantern(ManifestDesk + new Vector3(0.52f, 1.061f, 0.087f), 0.89f);
            StreetSign("撤離名冊", ManifestDesk + new Vector3(0, 1.28f, 0.30f), 1.40f,
                Quaternion.Euler(0, 180f, 0), darkTimber, new Color(0.92f, 0.81f, 0.59f));
            for (int side = -1; side <= 1; side += 2)
                Cube("Wooden placard stay", ManifestDesk + new Vector3(side * 0.49f, 1.046f, 0.257f),
                    new Vector3(0.045f, 0.27f, 0.055f), darkTimber);
            Cube("Open sheet on the register desk", ManifestDesk + new Vector3(0.08f, 0.981f, 0.10f),
                new Vector3(0.30f, 0.007f, 0.22f), paper, rotation: Quaternion.Euler(0, 16, 0));
            ScannedProp("Crate", new Vector3(-10.2f, 0.035f, -55.32f), -11);
            ScannedProp("Crate", new Vector3(-10.72f, 0.035f, -55.07f), 17);
            ScannedProp("Crate", new Vector3(6.7f, 0, -55.46f), 9);
            Vector3 lineA = new Vector3(-11.13f, 4.49f, -54.79f);
            Vector3 lineB = new Vector3(8.35f, 5.29f, -54.82f);
            NanjingBeam("Left ceramic wire bracket", lineA, lineA + Vector3.forward * 0.25f, 0.039f, darkTimber);
            NanjingBeam("Right ceramic wire bracket", lineB, lineB + Vector3.forward * 0.32f, 0.039f, darkTimber);
            Wire(lineA, lineB, 0.48f);
        }
    }
}
