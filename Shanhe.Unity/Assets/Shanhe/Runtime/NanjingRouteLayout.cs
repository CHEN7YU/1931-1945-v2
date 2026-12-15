using UnityEngine;

namespace Shanhe.Prototype
{
    internal static class NanjingRouteLayout
    {
        // Handoff coordinates (baseline 59a4c34): north is -Z, west is -X.
        // Unity's camera facing -Z has +X to its left, so reflect X at the world boundary.
        internal static Vector3 FromSource(Vector3 point) => new Vector3(-point.x, point.y, point.z);
        internal static Quaternion FromSource(Quaternion rotation) =>
            new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);

        internal const float MinX = -212f, MaxX = 232f, MinZ = -182f, MaxZ = 162f;
        internal const float ShoreX = -186f;
        internal const float GateWidth = 71.1f, GateNorth = -26.4f, GateSouth = 25.6f;
        internal const float WallHeight = 8.58f, WallThickness = 4.4f;
        internal const float BridgeX = -24f, BridgeZ = 52f, BridgeDeck = 0.12f;
        internal const float WestWallX = -144f, WestGateZ = -120f, BreachZ = -149f;
        internal const float WestWallHalfThickness = 2.2f, WestGateHalfWidth = 3.4f;
        internal const float DockZ = -140f, DockDeck = 0.36f;
        internal const float DockCenterX = -190f, DockEntranceX = -173.2f;
        internal static readonly Vector3 GateDefensePoint = FromSource(new Vector3(-6.2f, 0, 0));
        internal static readonly Vector3 DockDefensePoint = FromSource(new Vector3(DockCenterX, DockDeck, DockZ));
        internal static readonly Vector3 ManifestDesk = new Vector3(-3.9f, 0, -55.9f);
        internal static readonly Vector3 FerryMooring = new Vector3(-202.2f, -0.22f, DockZ);
        internal static readonly Vector3 FerryDeck = new Vector3(-199.7f, 0.22f, DockZ);
        internal static readonly float[] GateCenters = { 18.2f, 6.066667f, -23.4f };
        internal static readonly Vector3 SurveyStart = new Vector3(-4f, 0.05f, 27f);

        internal static bool DockApproachReached(Vector3 feet)
        {
            if (feet.y < -1f || feet.y >= 2.4f) return false;
            float gateExitX = -(WestWallX - WestWallHalfThickness);
            return (feet.x >= gateExitX && feet.x <= gateExitX + 4f &&
                Mathf.Abs(feet.z - WestGateZ) <= WestGateHalfWidth) ||
                WithinHorizontal(feet, FromSource(new Vector3(DockEntranceX, 0, DockZ)), 20f, inclusive: true);
        }

        internal static bool WithinHorizontal(Vector3 position, Vector3 center, float radius, bool inclusive = false)
        {
            Vector3 offset = position - center;
            float distance = offset.x * offset.x + offset.z * offset.z;
            return inclusive ? distance <= radius * radius : distance < radius * radius;
        }

        internal static readonly Vector2[] HighStreet =
        {
            new Vector2(0, -26), new Vector2(2, -41), new Vector2(0, -48), new Vector2(0, -68),
            new Vector2(2, -86), new Vector2(0, -108)
        };
        internal static readonly Vector2[] MarketLane =
        {
            new Vector2(0, -58), new Vector2(-12, -59), new Vector2(-29, -63),
            new Vector2(-48, -60), new Vector2(-56, -60)
        };
        internal static readonly Vector2[] WestAvenue =
        {
            new Vector2(-56, -60), new Vector2(-77, -60), new Vector2(-87, -72),
            new Vector2(-105, -72), new Vector2(-105, -96), new Vector2(-121, -96),
            new Vector2(-121, -120), new Vector2(WestWallX, WestGateZ)
        };
        internal static readonly Vector2[] DockRoad =
        {
            new Vector2(WestWallX, WestGateZ), new Vector2(-155, -122), new Vector2(-163, -132),
            new Vector2(-173.2f, DockZ), new Vector2(-186, DockZ)
        };
        internal static readonly (string label, Vector3 position, float radius)[] SurveyStops =
        {
            ("雨花橋北端", new Vector3(BridgeX, BridgeDeck, 31f), 1.8f),
            ("中華門南入口", new Vector3(0, 0, 23.5f), 1f),
            ("第一座甕城", new Vector3(0, 0, 12.2f), 1f),
            ("第二座甕城", new Vector3(-6.2f, 0, 0), 2f),
            ("中華門北出口", new Vector3(0, 0, -28.9f), 1f),
            ("新街口", new Vector3(0, 0, -58), 3.2f),
            ("西市橫巷", new Vector3(-48, 0, -60), 2f),
            ("城西居民區", new Vector3(-105, 0, -96), 2.5f),
            ("水西門", new Vector3(WestWallX, 0, WestGateZ), 2f),
            ("上新河候船區", new Vector3(-179, DockDeck, DockZ), 2f),
            ("上新河棧橋", new Vector3(-194, DockDeck, DockZ), 2f)
        };
    }
}
