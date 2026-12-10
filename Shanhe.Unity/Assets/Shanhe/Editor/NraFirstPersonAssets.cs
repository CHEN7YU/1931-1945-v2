using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shanhe.Editor
{
    public static class NraFirstPersonAssets
    {
        private const string Directory = "Assets/Resources/Characters/";

        [MenuItem("Shanhe/Prepare reused first person arms")]
        public static void Prepare()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Directory + "NraRifleman.prefab");
            if (source == null) throw new InvalidOperationException("Prepare the existing licensed rifleman first.");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = "Reused skinned rifleman hands and sleeves";
                Animator animator = root.GetComponent<Animator>();
                Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                int visible = 0;
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.name == "Leather shoulder strap" || renderer.name == "Shoulder strap buckle" ||
                        renderer.name == "Shoulder strap stitching" || renderer.name == "Neck skin under collar")
                    {
                        UnityEngine.Object.DestroyImmediate(renderer.gameObject);
                        continue;
                    }
                    renderer.enabled = false;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (!(renderer is SkinnedMeshRenderer skin)) continue;
                    if (renderer.name == "Articulated hands")
                    {
                        renderer.enabled = true;
                        skin.updateWhenOffscreen = true;
                        visible++;
                        continue;
                    }
                    if (!IsArmCloth(renderer.name)) continue;
                    Mesh subset = ArmSubset(skin, left, right);
                    if (subset == null) continue;
                    skin.sharedMesh = NraSoldierAssets.Store(subset, "First person " + renderer.name);
                    skin.updateWhenOffscreen = true;
                    renderer.enabled = true;
                    visible++;
                }
                if (visible < 2) throw new InvalidOperationException("First-person hands require real skinned sleeves.");
                if (PrefabUtility.SaveAsPrefabAsset(root, Directory + "NraFirstPersonArms.prefab") == null)
                    throw new InvalidOperationException("Could not save the reused first-person arms.");
                AssetDatabase.SaveAssets();
                Debug.Log($"REUSED FIRST PERSON: {visible} skinned hand/sleeve renderers; torso, head and equipment excluded.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        internal static void RefreshSleeves()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Directory + "NraRifleman.prefab");
            GameObject arms = AssetDatabase.LoadAssetAtPath<GameObject>(Directory + "NraFirstPersonArms.prefab");
            if (source == null || arms == null) throw new InvalidOperationException("The prepared rifleman and arms are required.");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                Animator animator = root.GetComponent<Animator>();
                Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                SkinnedMeshRenderer[] prepared = arms.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                bool refreshedSleeves = false;
                foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!IsArmCloth(skin.name)) continue;
                    SkinnedMeshRenderer target = Array.Find(prepared, r => r.name == skin.name);
                    if (target == null || !target.enabled) continue;
                    string meshName = "First person " + skin.name;
                    Mesh expected = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Characters/NraStudy/" + meshName + ".asset");
                    if (expected == null || target.sharedMesh != expected)
                        throw new InvalidOperationException("The first-person prefab does not reference its prepared sleeve: " + skin.name);
                    Mesh subset = ArmSubset(skin, left, right);
                    if (subset == null) throw new InvalidOperationException("The prepared sleeve no longer has arm triangles: " + skin.name);
                    NraSoldierAssets.Store(subset, meshName);
                    if (skin.name == "Tunic and long sleeves") refreshedSleeves = true;
                }
                if (!refreshedSleeves) throw new InvalidOperationException("The first-person prefab has no prepared skinned sleeves.");
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static bool IsArmCloth(string name) =>
            name == "Tunic and long sleeves" || name == "Tunic placket and cuffs" ||
            name == "Double stitched garment seams";

        private static Mesh ArmSubset(SkinnedMeshRenderer skin, Transform left, Transform right)
        {
            var triangles = new List<int>();
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            int[] indices = skin.sharedMesh.triangles;
            bool ArmVertex(int vertex)
            {
                BoneWeight weight = weights[vertex];
                float arm = 0;
                void Add(int bone, float value)
                {
                    Transform target = skin.bones[bone];
                    if (target == left || target == right || target.IsChildOf(left) || target.IsChildOf(right))
                        arm += value;
                }
                Add(weight.boneIndex0, weight.weight0);
                Add(weight.boneIndex1, weight.weight1);
                Add(weight.boneIndex2, weight.weight2);
                Add(weight.boneIndex3, weight.weight3);
                return arm >= 0.4f;
            }
            for (int i = 0; i < indices.Length; i += 3)
                if (ArmVertex(indices[i]) && ArmVertex(indices[i + 1]) && ArmVertex(indices[i + 2]))
                    triangles.AddRange(new[] { indices[i], indices[i + 1], indices[i + 2] });
            if (triangles.Count == 0) return null;
            Mesh subset = NraSoldierAssets.Subset(skin.sharedMesh, triangles.ToArray(), "First person " + skin.name);
            if (skin.name == "Tunic and long sleeves") CloseSleeveCuts(subset);
            return subset;
        }

        private static void CloseSleeveCuts(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            var positions = new Dictionary<Vector3Int, int>();
            var canonical = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = vertices[i] * 100000;
                var key = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
                if (!positions.TryGetValue(key, out int index)) positions.Add(key, index = i);
                canonical[i] = index;
            }
            int[] indices = mesh.triangles;
            var edges = new Dictionary<(int, int), (int a, int b, int count)>();
            void Edge(int from, int to)
            {
                int a = canonical[from], b = canonical[to];
                var key = a < b ? (a, b) : (b, a);
                if (edges.TryGetValue(key, out var value)) edges[key] = (value.a, value.b, value.count + 1);
                else edges.Add(key, (a, b, 1));
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                Edge(indices[i], indices[i + 1]);
                Edge(indices[i + 1], indices[i + 2]);
                Edge(indices[i + 2], indices[i]);
            }
            var boundary = new Dictionary<int, int>();
            foreach (var edge in edges.Values)
                if (edge.count == 1) boundary.Add(edge.a, edge.b);
            var capped = new List<int>(indices);
            while (boundary.Count > 0)
            {
                int start = -1;
                foreach (int vertex in boundary.Keys) { start = vertex; break; }
                var loop = new List<int> { start };
                int current = start;
                do
                {
                    if (!boundary.TryGetValue(current, out int next))
                        throw new InvalidOperationException("The sleeve cut must form a closed manifold ring.");
                    boundary.Remove(current);
                    current = next;
                    if (current != start) loop.Add(current);
                } while (current != start);
                for (int i = 1; i < loop.Count - 1; i++)
                    capped.AddRange(new[] { loop[0], loop[i + 1], loop[i] });
            }
            mesh.SetTriangles(capped, 0);
        }
    }
}
