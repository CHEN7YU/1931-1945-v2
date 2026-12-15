using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeArt
    {
        private Material[] civilianCloth;
        private readonly ModelPart[][][] civilianMeshes = new ModelPart[8][][];
        private static readonly string[] CivilianLimbNames = { "Left leg", "Right leg", "Left arm", "Right arm" };

        internal Transform CreateNanjingCivilian(Transform parent, int id, out Transform[] limbs)
        {
            if (civilianCloth == null)
                civilianCloth = new[]
                {
                    Uniform("Faded indigo cotton", new Color(0.27f, 0.36f, 0.42f)),
                    Uniform("Washed brown cotton", new Color(0.45f, 0.35f, 0.27f)),
                    Uniform("Dusty grey cotton", new Color(0.43f, 0.42f, 0.39f)),
                    Uniform("Dull plum cotton", new Color(0.43f, 0.29f, 0.34f)),
                    Uniform("Dark civilian trousers", new Color(0.20f, 0.22f, 0.22f))
                };
            int palette = id % 4;
            bool carriesBundle = id % 3 != 1;
            int style = palette * 2 + (carriesBundle ? 1 : 0);
            var body = new GameObject("Civilian cotton clothes and bundle").transform;
            body.SetParent(parent, false);
            body.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.01f, (id * 7 % 13) / 12f);
            limbs = new Transform[4];
            for (int i = 0; i < limbs.Length; i++)
            {
                bool leg = i < 2;
                int side = i % 2 == 0 ? -1 : 1;
                var pivot = new GameObject(CivilianLimbNames[i]).transform;
                pivot.SetParent(body, false);
                pivot.localPosition = new Vector3(side * (leg ? 0.104f : 0.201f), leg ? 0.89f : 1.39f, 0);
                limbs[i] = pivot;
            }
            if (civilianMeshes[style] is ModelPart[][] meshes)
            {
                RestoreModel(body, meshes[0]);
                for (int i = 0; i < limbs.Length; i++) RestoreModel(limbs[i], meshes[i + 1]);
                return body;
            }

            Material jacket = civilianCloth[palette], trousers = civilianCloth[4];
            Transform previous = geometry;
            geometry = body;
            Sphere("Cotton tunic", new Vector3(0, 1.17f, 0), new Vector3(0.43f, 0.61f, 0.28f), jacket);
            Sphere("Head", new Vector3(0, 1.55f, 0.024f), new Vector3(0.18f, 0.23f, 0.18f), Skin);
            Sphere("Hair", new Vector3(0, 1.62f, 0.009f), new Vector3(0.19f, 0.145f, 0.184f), trousers);
            if (carriesBundle)
                Sphere("Wrapped cloth bundle", new Vector3(0.08f, 1.07f, -0.187f),
                    new Vector3(0.29f, 0.33f, 0.20f), civilianCloth[(id + 1) % 4]);
            Combine(body);
            meshes = civilianMeshes[style] = new ModelPart[5][];
            meshes[0] = CaptureModel(body);
            for (int i = 0; i < limbs.Length; i++)
            {
                bool leg = i < 2;
                geometry = limbs[i];
                Sphere(leg ? "Trouser leg" : "Cotton sleeve", Vector3.down * (leg ? 0.41f : 0.239f),
                    leg ? new Vector3(0.159f, 0.84f, 0.156f) : new Vector3(0.119f, 0.47f, 0.112f),
                    leg ? trousers : jacket);
                Sphere(leg ? "Cloth shoe" : "Hand", new Vector3(0, leg ? -0.81f : -0.465f, leg ? 0.057f : 0.026f),
                    leg ? new Vector3(0.13f, 0.095f, 0.23f) : new Vector3(0.076f, 0.11f, 0.079f),
                    leg ? trousers : Skin);
                Combine(geometry);
                meshes[i + 1] = CaptureModel(geometry);
            }
            geometry = previous;
            return body;
        }
    }
}
