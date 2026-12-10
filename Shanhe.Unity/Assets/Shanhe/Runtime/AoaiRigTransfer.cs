using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class AoaiRigTransfer : MonoBehaviour
{
    public GameObject sourcePrefab;
    public Animator targetAnimator;
    public Transform rifle;
    public bool IsReady { get; private set; }

    private readonly Dictionary<Transform, Transform> mapping = new Dictionary<Transform, Transform>();
    private readonly List<Mesh> ownedMeshes = new List<Mesh>();
    public Quaternion[] HandFrames { get; private set; }
    private readonly Transform[] fingerProxies = new Transform[(int)HumanBodyBones.LastBone];
    private readonly Quaternion[] fingerFrames = new Quaternion[(int)HumanBodyBones.LastBone];
    private Transform sourceLeftHand, sourceRightHand, targetLeftHand, targetRightHand;

    public void Initialize(bool useSourceRig = false)
    {
        if (IsReady) throw new InvalidOperationException("The transfer is already initialized.");
        if (sourcePrefab == null || targetAnimator == null || !targetAnimator.isHuman || rifle == null)
            throw new InvalidOperationException("The transfer requires the AOAI source and the original pilot animator.");
        foreach (Renderer original in GetComponentsInChildren<Renderer>(true))
            if (!original.transform.IsChildOf(rifle)) original.enabled = false;

        GameObject source = Instantiate(sourcePrefab, transform);
        source.name = useSourceRig ? "Appearance with native skeleton" : "AOAI appearance on Kevin skeleton";
        source.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        Animator sourceAnimator = source.GetComponent<Animator>();
        if (sourceAnimator == null || !sourceAnimator.isHuman)
            throw new InvalidOperationException("The AOAI source humanoid avatar is invalid.");
        var sourceDriver = source.GetComponent<Shanhe.Prototype.NraRifleman>();
        if (sourceDriver != null) sourceDriver.enabled = false;
        if (useSourceRig)
        {
            RuntimeAnimatorController controller = targetAnimator.runtimeAnimatorController;
            targetAnimator.enabled = false;
            sourceAnimator.runtimeAnimatorController = controller;
            sourceAnimator.applyRootMotion = false;
            sourceAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            sourceAnimator.Rebind();
            targetAnimator = sourceAnimator;
            IsReady = true;
            return;
        }
        {
            using (var sourcePoseHandler = new HumanPoseHandler(sourceAnimator.avatar, sourceAnimator.transform))
            using (var targetPoseHandler = new HumanPoseHandler(targetAnimator.avatar, targetAnimator.transform))
            {
                HumanPose sourcePose = new HumanPose();
                HumanPose targetPose = new HumanPose();
                sourcePoseHandler.GetHumanPose(ref sourcePose);
                targetPoseHandler.GetHumanPose(ref targetPose);
                sourcePose.muscles = (float[])targetPose.muscles.Clone();
                sourcePoseHandler.SetHumanPose(ref sourcePose);
            }
        }

        sourceLeftHand = sourceAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        sourceRightHand = sourceAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        targetLeftHand = targetAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        targetRightHand = targetAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        if (sourceLeftHand == null || sourceRightHand == null || targetLeftHand == null || targetRightHand == null)
            throw new InvalidOperationException("The source and pilot skeletons need both hands.");
        HandFrames = new Quaternion[(int)HumanBodyBones.LastBone];
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            HumanBodyBones bone = (HumanBodyBones)i;
            Transform from = sourceAnimator.GetBoneTransform(bone);
            Transform to = targetAnimator.GetBoneTransform(bone);
            if (from != null && to != null)
            {
                if (i < (int)HumanBodyBones.LeftThumbProximal || i > (int)HumanBodyBones.RightLittleDistal)
                    mapping.Add(from, to);
                HandFrames[i] = Quaternion.Inverse(from.rotation) * to.rotation;
            }
        }
        for (int i = (int)HumanBodyBones.LeftThumbProximal; i <= (int)HumanBodyBones.RightLittleDistal; i++)
        {
            Transform from = sourceAnimator.GetBoneTransform((HumanBodyBones)i);
            Transform to = targetAnimator.GetBoneTransform((HumanBodyBones)i);
            if (from == null || to == null) continue;
            fingerProxies[i] = ResolveBone(from, source.transform);
            fingerFrames[i] = Quaternion.Inverse(to.rotation) * fingerProxies[i].rotation;
        }

        SkinnedMeshRenderer[] skins = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (skins.Length == 0) throw new InvalidOperationException("The AOAI source has no skinned renderers.");
        Transform leftArm = targetAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform rightArm = targetAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (leftArm == null || rightArm == null)
            throw new InvalidOperationException("The pilot skeleton is missing an arm.");
        foreach (SkinnedMeshRenderer skin in skins)
        {
            if (skin.sharedMesh == null) throw new InvalidOperationException("Missing mesh on " + skin.name);
            Transform[] bones = skin.bones;
            Transform[] targetBones = new Transform[bones.Length];
            Matrix4x4[] bindposes = new Matrix4x4[bones.Length];
            if (skin.sharedMesh.bindposes.Length != bones.Length)
                throw new InvalidOperationException("Bone and bind-pose counts differ on " + skin.name);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) throw new InvalidOperationException("Missing bone on " + skin.name);
                targetBones[i] = ResolveBone(bones[i], source.transform);
            }
            Mesh mesh = Instantiate(skin.sharedMesh);
            ownedMeshes.Add(mesh);
            mesh.name = skin.sharedMesh.name + " (Kevin 3v3)";
            {
                var baked = new Mesh();
                try
                {
                    skin.BakeMesh(baked);
                    Vector3[] vertices = baked.vertices;
                    BoneWeight[] weights = mesh.boneWeights;
                    if (vertices.Length != weights.Length)
                        throw new InvalidOperationException("The mesh weight count is invalid on " + skin.name);
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        BoneWeight w = weights[i];
                        Vector3 delta =
                            ArmOffset(bones[w.boneIndex0], targetBones[w.boneIndex0], leftArm, rightArm) * w.weight0 +
                            ArmOffset(bones[w.boneIndex1], targetBones[w.boneIndex1], leftArm, rightArm) * w.weight1 +
                            ArmOffset(bones[w.boneIndex2], targetBones[w.boneIndex2], leftArm, rightArm) * w.weight2 +
                            ArmOffset(bones[w.boneIndex3], targetBones[w.boneIndex3], leftArm, rightArm) * w.weight3;
                        vertices[i] = skin.transform.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]) + delta);
                    }
                    mesh.vertices = vertices;
                    mesh.normals = baked.normals;
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                    for (int i = 0; i < bones.Length; i++)
                        bindposes[i] = targetBones[i].worldToLocalMatrix * skin.transform.localToWorldMatrix;
                }
                finally { Destroy(baked); }
            }
            mesh.bindposes = bindposes;
            skin.sharedMesh = mesh;
            skin.bones = targetBones;
            skin.rootBone = targetAnimator.GetBoneTransform(HumanBodyBones.Hips);
            skin.updateWhenOffscreen = true;
        }
        foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is SkinnedMeshRenderer) continue;
            Transform previousParent = renderer.transform.parent;
            Transform nextParent = ResolveBone(previousParent, source.transform);
            renderer.transform.SetParent(nextParent, true);
        }
        sourceAnimator.enabled = false;
        IsReady = true;
    }

    private static Vector3 ArmOffset(Transform source, Transform target, Transform leftArm, Transform rightArm)
    {
        return target.IsChildOf(leftArm) || target.IsChildOf(rightArm)
            ? target.position - source.position : Vector3.zero;
    }

    public void UpdateFingers(Animator liveSource, float sourceWeight)
    {
        for (int i = (int)HumanBodyBones.LeftThumbProximal; i <= (int)HumanBodyBones.RightLittleDistal; i++)
        {
            Transform proxy = fingerProxies[i];
            Transform target = targetAnimator.GetBoneTransform((HumanBodyBones)i);
            Transform source = liveSource.GetBoneTransform((HumanBodyBones)i);
            if (proxy == null || target == null || source == null) continue;
            proxy.rotation = Quaternion.Slerp(target.rotation * fingerFrames[i], source.rotation, sourceWeight);
        }
    }

    private Transform ResolveBone(Transform original, Transform sourceRoot)
    {
        if (mapping.TryGetValue(original, out Transform existing)) return existing;
        if (original == sourceRoot || original.parent == null)
            throw new InvalidOperationException("Cannot attach unmapped bone: " + original.name);
        Transform parent = ResolveBone(original.parent, sourceRoot);
        Transform clone = new GameObject(original.name + " (supplement)").transform;
        clone.SetParent(parent, false);
        Vector3 offset = original.IsChildOf(sourceLeftHand) ? targetLeftHand.position - sourceLeftHand.position :
            original.IsChildOf(sourceRightHand) ? targetRightHand.position - sourceRightHand.position : Vector3.zero;
        clone.SetPositionAndRotation(original.position + offset, original.rotation);
        Vector3 parentScale = parent.lossyScale;
        Vector3 scale = original.lossyScale;
        clone.localScale = new Vector3(scale.x / parentScale.x, scale.y / parentScale.y, scale.z / parentScale.z);
        mapping.Add(original, clone);
        return clone;
    }

    private void OnDestroy()
    {
        foreach (Mesh mesh in ownedMeshes)
            if (mesh != null) Destroy(mesh);
        ownedMeshes.Clear();
    }
}
