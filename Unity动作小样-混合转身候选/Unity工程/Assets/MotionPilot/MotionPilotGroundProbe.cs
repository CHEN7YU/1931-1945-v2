#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public sealed class MotionPilotGroundProbe : IDisposable
{
    private const float NearGroundHeight = 0.02f;
    private readonly List<MeshProbe> meshes = new List<MeshProbe>();
    private readonly StringBuilder evidence = new StringBuilder(
        "frame,left_min_y,left_near_count,left_common_count,left_mean_step,left_max_step," +
        "right_min_y,right_near_count,right_common_count,right_mean_step,right_max_step\n");
    private bool hasPreviousFrame;

    public MotionPilotGroundProbe(Animator animator, Transform subject)
    {
        Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        Transform leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
        Transform rightToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
        if (leftFoot == null || rightFoot == null)
            throw new InvalidOperationException("Cannot inspect foot geometry without both humanoid foot bones.");

        int leftCount = 0;
        int rightCount = 0;
        foreach (SkinnedMeshRenderer renderer in subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh == null) continue;
            Mesh source = renderer.sharedMesh;
            BoneWeight[] weights = source.boneWeights;
            if (weights.Length != source.vertexCount)
                throw new InvalidOperationException("Cannot inspect foot geometry without per-vertex bone weights.");
            Transform[] bones = renderer.bones;
            List<int> left = new List<int>();
            List<int> right = new List<int>();
            for (int i = 0; i < weights.Length; i++)
            {
                float leftWeight = WeightFor(weights[i], bones, leftFoot, leftToes);
                float rightWeight = WeightFor(weights[i], bones, rightFoot, rightToes);
                if (leftWeight >= 0.5f && leftWeight > rightWeight) left.Add(i);
                if (rightWeight >= 0.5f && rightWeight > leftWeight) right.Add(i);
            }
            if (left.Count == 0 && right.Count == 0) continue;
            meshes.Add(new MeshProbe(renderer, left.ToArray(), right.ToArray()));
            leftCount += left.Count;
            rightCount += right.Count;
        }
        if (leftCount == 0 || rightCount == 0)
            throw new InvalidOperationException("Could not identify foot-weighted vertices on both feet.");
        Debug.Log("MOTION PILOT GROUND PROBE: left=" + leftCount + ", right=" + rightCount +
            " foot-weighted vertices; near-ground threshold=" + NearGroundHeight + "m.");
    }

    public void Sample(int frame)
    {
        FootStats left = new FootStats();
        FootStats right = new FootStats();
        foreach (MeshProbe probe in meshes)
        {
            probe.renderer.BakeMesh(probe.baked);
            Vector3[] vertices = probe.baked.vertices;
            if (vertices.Length != probe.previous.Length)
                throw new InvalidOperationException("A captured foot mesh changed vertex count.");
            SampleFoot(probe, vertices, probe.left, left);
            SampleFoot(probe, vertices, probe.right, right);
        }
        evidence.Append(frame).Append(',');
        left.AppendTo(evidence);
        evidence.Append(',');
        right.AppendTo(evidence);
        evidence.Append('\n');
        hasPreviousFrame = true;
    }

    public void Save(string output)
    {
        File.WriteAllText(Path.Combine(output, "foot-geometry-evidence.csv"), evidence.ToString());
    }

    public void Dispose()
    {
        foreach (MeshProbe probe in meshes)
            UnityEngine.Object.Destroy(probe.baked);
    }

    private void SampleFoot(MeshProbe probe, Vector3[] vertices, int[] indices, FootStats stats)
    {
        foreach (int index in indices)
        {
            Vector3 position = probe.renderer.transform.TransformPoint(vertices[index]);
            stats.minimumY = Mathf.Min(stats.minimumY, position.y);
            if (position.y <= NearGroundHeight)
            {
                stats.nearCount++;
                Vector3 previous = probe.previous[index];
                if (hasPreviousFrame && previous.y <= NearGroundHeight)
                {
                    float dx = position.x - previous.x;
                    float dz = position.z - previous.z;
                    float distance = Mathf.Sqrt(dx * dx + dz * dz);
                    stats.commonCount++;
                    stats.stepSum += distance;
                    stats.maximumStep = Mathf.Max(stats.maximumStep, distance);
                }
            }
            probe.previous[index] = position;
        }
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

    private sealed class MeshProbe
    {
        public readonly SkinnedMeshRenderer renderer;
        public readonly Mesh baked = new Mesh();
        public readonly int[] left;
        public readonly int[] right;
        public readonly Vector3[] previous;

        public MeshProbe(SkinnedMeshRenderer renderer, int[] left, int[] right)
        {
            this.renderer = renderer;
            this.left = left;
            this.right = right;
            previous = new Vector3[renderer.sharedMesh.vertexCount];
        }
    }

    private sealed class FootStats
    {
        public float minimumY = float.PositiveInfinity;
        public int nearCount;
        public int commonCount;
        public float stepSum;
        public float maximumStep;

        public void AppendTo(StringBuilder builder)
        {
            if (float.IsInfinity(minimumY))
                throw new InvalidOperationException("No captured foot vertices were available.");
            builder.Append(minimumY.ToString("F6", CultureInfo.InvariantCulture)).Append(',');
            builder.Append(nearCount).Append(',').Append(commonCount).Append(',');
            if (commonCount > 0)
                builder.Append((stepSum / commonCount).ToString("F6", CultureInfo.InvariantCulture));
            builder.Append(',');
            if (commonCount > 0)
                builder.Append(maximumStep.ToString("F6", CultureInfo.InvariantCulture));
        }
    }
}
#endif
