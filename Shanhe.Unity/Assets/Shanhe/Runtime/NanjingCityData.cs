using System;
using UnityEngine;

namespace Shanhe.Prototype
{
    [Serializable]
    internal sealed class NanjingCityData
    {
        [Serializable] internal sealed class Point { public float x, z; }
        [Serializable] internal sealed class Street { public string id; public float width; public Point[] points; }
        [Serializable] internal sealed class Lot
        {
            public float x, z, width, depth;
            public int floors, facing;
            public bool commercial;
        }
        [Serializable] internal sealed class Fixture { public string id, kind; public float x, z; }
        [Serializable] internal sealed class Field { public float x, z, width, depth; }

        public string source;
        public Lot[] lots;
        public Street[] streets;
        public Fixture[] fixtures;
        public Field[] fields;

        internal static NanjingCityData Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("NanjingCityLayout");
            if (asset == null) throw new InvalidOperationException("Nanjing city layout data is missing.");
            NanjingCityData data = JsonUtility.FromJson<NanjingCityData>(asset.text);
            if (data == null || data.lots == null || data.lots.Length == 0 ||
                data.streets == null || data.streets.Length == 0 || data.fixtures == null || data.fields == null)
                throw new InvalidOperationException("Nanjing city layout data is incomplete.");
            return data;
        }
    }
}
