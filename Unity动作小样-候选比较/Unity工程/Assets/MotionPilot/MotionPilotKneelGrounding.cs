using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public sealed class MotionPilotKneelGrounding : MonoBehaviour
{
    public MotionPilotKneelAction action;
    public SkinnedMeshRenderer body;
    public Transform rig;
    public Collider floor;

    public float MinimumBeforeCorrection { get; private set; }
    public float AppliedOffset { get; private set; }

    private readonly List<Vector3> vertices = new List<Vector3>();
    private Mesh baked;
    private Mesh source;
    private Bounds floorBounds;
    private Matrix4x4 floorTransform;
    private Vector3 applied;
    private float previousOffset;
    private int combatLayer;
    private bool ready;
    private bool ikWasApplied;

    private void Start()
    {
        Require(action != null && action.animator != null && action.playback != null &&
            body != null && body.sharedMesh != null && rig != null && floor != null,
            "The isolated kneel grounding references are incomplete.");
        Animator animator = action.animator;
        MotionPilotPlayback playback = action.playback;
        Require(animator.gameObject == gameObject && animator.isHuman &&
            rig.parent == animator.transform && rig.name == "Rig",
            "Kneel grounding requires the isolated pilot's direct Rig child.");
        Require(playback.frontCamera != null && playback.sideCamera != null &&
            !playback.frontCamera.transform.IsChildOf(rig) &&
            !playback.sideCamera.transform.IsChildOf(rig),
            "Kneel grounding must not move either pilot camera.");
        foreach (Collider collider in playback.subject.GetComponentsInChildren<Collider>(true))
            Require(!collider.transform.IsChildOf(rig),
                "Kneel grounding must not move a character collider.");
        foreach (Rigidbody rigidbody in playback.subject.GetComponentsInChildren<Rigidbody>(true))
            Require(!rigidbody.transform.IsChildOf(rig),
                "Kneel grounding must not move a character rigidbody.");
        foreach (Transform bone in body.bones)
            Require(bone != null && bone.IsChildOf(rig),
                "The grounded body must use bones inside the pilot Rig.");
        bool hasRifle = false;
        foreach (Transform child in rig.GetComponentsInChildren<Transform>(true))
            if (child.name == "HumanM_Rifle") hasRifle = true;
        Require(hasRifle, "The grounded Rig must contain the pilot rifle.");
        Require(floor.enabled && floor.gameObject.activeInHierarchy && !floor.isTrigger &&
            floor.attachedRigidbody == null && floor.bounds.size.y < 0.0001f &&
            Vector3.Dot(floor.transform.up, Vector3.up) > 0.99999f,
            "Isolated kneel grounding only supports the static horizontal pilot floor.");
        combatLayer = animator.GetLayerIndex("Motion Pilot Combat");
        Require(combatLayer >= 0, "The grounded pilot is missing its combat layer.");
        source = body.sharedMesh;
        floorBounds = floor.bounds;
        floorTransform = floor.transform.localToWorldMatrix;
        baked = new Mesh();
        vertices.Capacity = source.vertexCount;
        ready = true;
    }

    private void Update()
    {
        RestoreOffset();
        if (action == null || !action.IsActive) previousOffset = 0f;
    }

    private void OnAnimatorIK(int layer)
    {
        if (!ready || layer != combatLayer || (!action.IsActive && !ikWasApplied)) return;
        Animator animator = action.animator;
        float weight = action.IsActive && action.SelectedVariant == 1
            ? Mathf.SmoothStep(0f, 1f, (action.Elapsed - 0.45f) / 0.2f) *
                (1f - Mathf.SmoothStep(0f, 1f, (action.Elapsed - 1.8f) / 0.2f))
            : 0f;
        ikWasApplied = weight > 0f;
        animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, weight);
        animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, weight);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
        if (weight <= 0f) return;
        Vector3 left = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
        Vector3 right = animator.GetIKPosition(AvatarIKGoal.RightFoot);
        animator.bodyPosition -= Vector3.up * (0.26f * weight);
        animator.SetIKPosition(AvatarIKGoal.LeftFoot, left - Vector3.up * 0.1f);
        animator.SetIKPosition(AvatarIKGoal.RightFoot, right);
    }

    private void LateUpdate()
    {
        if (!ready || !action.IsActive || !action.animator.isActiveAndEnabled)
        {
            previousOffset = 0f;
            return;
        }
        Require(body.sharedMesh == source && body.enabled && body.gameObject.activeInHierarchy,
            "The isolated kneel body was changed or disabled.");
        Require(floor != null && floor.enabled && floor.gameObject.activeInHierarchy &&
            !floor.isTrigger && floor.attachedRigidbody == null && floor.bounds == floorBounds &&
            floor.transform.localToWorldMatrix.Equals(floorTransform),
            "The isolated kneel floor was changed or disabled.");

        // BakeMesh supports the pilot's unreadable source mesh; reuse its destination and list.
        body.BakeMesh(baked);
        baked.GetVertices(vertices);
        Require(vertices.Count == source.vertexCount && vertices.Count > 0,
            "The isolated kneel body could not be baked.");
        Matrix4x4 world = body.transform.localToWorldMatrix;
        float minimum = float.PositiveInfinity;
        foreach (Vector3 vertex in vertices)
        {
            Vector3 point = world.MultiplyPoint3x4(vertex);
            Require(point.x >= floorBounds.min.x && point.x <= floorBounds.max.x &&
                point.z >= floorBounds.min.z && point.z <= floorBounds.max.z,
                "The kneeling body is outside the isolated pilot floor.");
            minimum = Mathf.Min(minimum, point.y);
        }
        Require(!float.IsNaN(minimum) && !float.IsInfinity(minimum),
            "The isolated kneel body has an invalid minimum height.");
        MinimumBeforeCorrection = minimum;
        float offset = Mathf.Max(floorBounds.max.y + 0.001f - minimum,
            previousOffset - 1.3f * Time.deltaTime);
        Require(Mathf.Abs(offset) <= 1f, "The isolated kneel correction exceeds one meter.");
        previousOffset = offset;
        AppliedOffset = offset;
        applied = Vector3.up * offset;
        rig.position += applied;
    }

    private void RestoreOffset()
    {
        if (rig != null) rig.position -= applied;
        applied = Vector3.zero;
        AppliedOffset = 0f;
    }

    private void OnDisable()
    {
        RestoreOffset();
        previousOffset = 0f;
    }

    private void OnDestroy()
    {
        if (baked != null) Destroy(baked);
    }

    private void Require(bool condition, string message)
    {
        if (condition) return;
        enabled = false;
        if (action != null) action.enabled = false;
        throw new InvalidOperationException(message);
    }
}
