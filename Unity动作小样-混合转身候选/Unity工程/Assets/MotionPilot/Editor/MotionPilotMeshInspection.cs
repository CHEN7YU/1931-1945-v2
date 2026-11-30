using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class MotionPilotMeshInspection
{
    public static void Inspect()
    {
        string[] candidates = AssetDatabase.FindAssets("SoldierRifleM t:Prefab");
        if (candidates.Length != 1)
            throw new InvalidOperationException("Expected exactly one author soldier prefab.");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(candidates[0]));
        GameObject subject = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Animator animator = subject.GetComponentInChildren<Animator>();
        if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            throw new InvalidOperationException("The author soldier has no humanoid animator.");
        Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        Transform leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
        Transform rightToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
        if (leftFoot == null || rightFoot == null)
            throw new InvalidOperationException("The author soldier has no foot bones.");

        foreach (SkinnedMeshRenderer renderer in subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = renderer.sharedMesh;
            if (mesh == null) continue;
            Transform[] bones = renderer.bones;
            int leftCount = 0;
            int rightCount = 0;
            foreach (BoneWeight weight in mesh.boneWeights)
            {
                if (WeightFor(weight, bones, leftFoot, leftToes) >= 0.5f) leftCount++;
                if (WeightFor(weight, bones, rightFoot, rightToes) >= 0.5f) rightCount++;
            }
            Debug.Log("SOLE INSPECTION: " + renderer.name + " mesh=" + mesh.name +
                ", vertices=" + mesh.vertexCount + ", bones=" + bones.Length +
                ", left-foot-weighted=" + leftCount + ", right-foot-weighted=" + rightCount);
        }
        UnityEngine.Object.DestroyImmediate(subject);
        EditorApplication.Exit(0);
    }

    private static float WeightFor(BoneWeight weight, Transform[] bones, Transform foot, Transform toes)
    {
        return Contribution(weight.boneIndex0, weight.weight0, bones, foot, toes) +
            Contribution(weight.boneIndex1, weight.weight1, bones, foot, toes) +
            Contribution(weight.boneIndex2, weight.weight2, bones, foot, toes) +
            Contribution(weight.boneIndex3, weight.weight3, bones, foot, toes);
    }

    private static float Contribution(int index, float weight, Transform[] bones, Transform foot, Transform toes)
    {
        if (index < 0 || index >= bones.Length || weight <= 0f) return 0f;
        Transform bone = bones[index];
        return bone != null && (bone == foot || bone == toes) ? weight : 0f;
    }
}
