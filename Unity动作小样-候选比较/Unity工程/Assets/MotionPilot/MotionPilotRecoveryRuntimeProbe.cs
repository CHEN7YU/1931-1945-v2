#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using KevinIglesias;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

[DefaultExecutionOrder(10000)]
public sealed class MotionPilotRecoveryRuntimeProbe : MonoBehaviour
{
    private const int Width = 840;
    private const int Height = 720;
    public const float EndMargin = 0.0001f;
    public const float CrouchStandingTime = 1.6f;
    private const float CrouchEntryStart = 0.4f;
    private const float CrouchEntryDuration = 0.8f;
    private const float CrouchHoldDuration = 0.5f;
    private const float CrouchSeamDelay = 0.1f;
    private const float CrouchSeamDuration = 0.3f;
    public const float ForwardPairHoldDuration = 0.6f;
    public const float ShallowPairInEnd = 29f / 30f;
    public const float ShallowPairOutStart = 53f / 60f;
    public const float ShallowPairEaseDuration = 0.25f;
    private const float ForwardPairSeamDelay = 0.1f;
    private const float ForwardPairSeamDuration = 0.3f;
    private const float AgileKneelEntrySpeed = 2f;
    private const float AgileKneelSlowStart = 0.9f;
    private const float AgileKneelRamp = 0.15f;
    private const float AgileKneelSlowSpeed = 0.1f;
    private const float AgileKneelHold = 1.2f;
    private const float AgileKneelShotStart = 0.75f;
    private const float AimShotReadyTime = 0.1f;

    public AnimationClip clip;
    public AnimationClip nextClip;
    public float nextSkip;
    public float nextRootOffset;
    public float nextBlendLead;
    public float nextBlendDuration;
    public AnimationClip returnClip;
    public RuntimeAnimatorController returnController;
    public bool stableIdle;
    public float stepHeight;
    public bool stepAnchor;
    public bool causalGround;
    public bool measureWeapon;
    public bool includeWeaponInGround;
    public AnimationClip holdClip;
    public AvatarMask holdMask;
    public AnimationClip aimClip;
    public AnimationClip shootClip;
    public AvatarMask aimMask;
    public bool fireShot;
    public bool aimDuringRise;
    public bool aimFromShotPose;
    public bool agileKneel;
    public bool agileFootIk;
    public bool agileKneeSupport;
    public int selectedKneelVariant = -1;
    public MotionPilotMovement exitMovement;
    public Transform rifle;
    public string collisionMode;
    public bool drawCollisionWall;
    public string clipPath;
    public string output;
    public bool proxyEnabled;
    public bool captureAll;
    public int frameRate;
    public float sourceStart;
    public float sourceEnd;
    public bool applySourceFootIk;
    public bool groundLeftFoot;
    public bool anchorGroundedLeftFoot;
    public bool anchorRightFoot;
    public bool anchorFootRotation;
    public bool groundBothFeet;
    public bool measureLegs;
    public bool crouchRoundTrip;
    public bool crouchMovingBlend;
    public bool forwardPair;
    public bool shallowPair;
    public bool alignPair;
    public bool pairEntry;
    public bool heldPairEntry;
    public bool reverseClip;
    public string rootMode;
    public float duration;
    public float returnBlendLead;
    public float returnBlendDuration;
    public float[] groundOffsets;
    public MotionPilotPlayback playback;
    public SpineProxy proxy;

    private Animator animator;
    private Transform spine;
    private Transform head;
    private Transform leftHand;
    private Transform rightHand;
    private Transform leftFoot;
    private Transform rightFoot;
    private Transform leftHip;
    private Transform leftKnee;
    private Transform rightHip;
    private Transform rightKnee;
    private SkinnedMeshRenderer[] skins;
    private Mesh[] meshes;
    private GameObject[] visuals;
    private bool[][] leftFootVertices;
    private bool[][] rightFootVertices;
    private bool[][] leftHandVertices;
    private bool[][] rightHandVertices;
    private bool[][] leftLegVertices;
    private bool[][] rightLegVertices;
    private Vector3[][] previousVertices;
    private List<Vector3>[] causalVertices;
    private List<long> groundSampleTicks;
    private Renderer[] weaponRenderers;
    private Transform[] weaponTransforms;
    private Vector3[][] weaponVertices;
    private HashSet<int> meshSnapshotFrames;
    private StringBuilder weaponEvidence;
    private StringBuilder weaponCollisionEvidence;
    private StringBuilder handEvidence;
    private StringBuilder footGroundEvidence;
    private StringBuilder agileFootEvidence;
    private StringBuilder legEvidence;
    private GameObject collisionRoot;
    private CharacterController collisionController;
    private GameObject collisionWall;
    private BoxCollider collisionWallCollider;
    private Material collisionWallMaterial;
    private bool collisionWallReady;
    private float collisionWallFace;
    private Vector3 desiredRootDelta;
    private Vector3 actualRootDelta;
    private CollisionFlags rootCollisionFlags;
    private StringBuilder collisionEvidence;
    private Camera front;
    private Camera side;
    private RenderTexture target;
    private Texture2D pixels;
    private PlayableGraph graph;
    private AnimationClipPlayable sourcePlayable;
    private AnimationClipPlayable nextPlayable;
    private AnimationClipPlayable idlePlayable;
    private AnimationClipPlayable shootPlayable;
    private AnimatorControllerPlayable controllerPlayable;
    private AnimationMixerPlayable sourceMixer;
    private AnimationMixerPlayable mixer;
    private AnimationMixerPlayable aimShotMixer;
    private AnimationLayerMixerPlayable aimLayerMixer;
    private AnimationScriptPlayable stepPlayable;
    private AnimationScriptPlayable footGroundPlayable;
    private AnimationScriptPlayable agileFootPlayable;
    private AnimationScriptPlayable pairAlignmentPlayable;
    private Quaternion pairAlignmentRotation;
    private StringBuilder evidence;
    private StringBuilder aimShotEvidence;
    private StringBuilder kneeRegionEvidence;
    private StringBuilder kneelVariantEvidence;
    private StringBuilder exitEvidence;
    private int frame;
    private int actionKneelVariant;
    private float previousTime;
    private float previousOffset;
    private float previousRootAlignment;
    private float frameStep;
    private float blendWeight;
    private float nextWeight;
    private float aimWeight;
    private float shotWeight;
    private float sourceDuration;
    private float nextBlendStart;
    private float stepLift;
    private float stepWeight;
    private float anchorWeight;
    private Vector3 anchorPosition;
    private bool anchorCaptured;
    private Vector3 groundFootAnchor;
    private Quaternion groundFootAnchorRotation;
    private bool groundFootAnchorCaptured;
    private Vector3 rightFootAnchor;
    private Quaternion rightFootAnchorRotation;
    private bool rightFootAnchorCaptured;
    private Quaternion beforeProxySpine;
    private Vector3 beforeProxyHead;
    private bool evaluated;
    private bool failed;
    private bool exitStarted;
    private float exitSpeed;
    private Vector3 suppressedRootDelta;
    private int idleLayer;
    private int movementLayer;
    private int holdLayer;
    private int combatLayer;

    public static float CrouchRoundTripSourceDuration(float clipLength, bool movingBlend)
    {
        return CrouchEntryStart + (movingBlend ? 0f : CrouchEntryDuration) +
            clipLength - CrouchStandingTime +
            CrouchHoldDuration + CrouchStandingTime;
    }

    public static float ForwardPairSourceDuration(float inLength, float outLength, bool shallow)
    {
        return inLength + ForwardPairHoldDuration + outLength +
            (shallow ? ShallowPairEaseDuration - ShallowPairOutStart : 0f);
    }

    public static float ForwardPairEntryDelay(bool held)
    {
        return CrouchEntryStart + (held ? CrouchEntryDuration : 0f);
    }

    private static float ShallowPairSourceTime(float time)
    {
        float stop = ShallowPairInEnd - EndMargin;
        float rampStart = stop - ShallowPairEaseDuration * 0.5f;
        if (time <= rampStart) return Mathf.Max(0f, time);
        float elapsed = Mathf.Clamp(time - rampStart, 0f, ShallowPairEaseDuration);
        return rampStart + elapsed - elapsed * elapsed / (2f * ShallowPairEaseDuration);
    }

    private static float ShallowPairNextTime(float time, float start, float end)
    {
        float elapsed = Mathf.Max(0f, time - start);
        float advance = elapsed < ShallowPairEaseDuration ?
            elapsed * elapsed / (2f * ShallowPairEaseDuration) :
            elapsed - ShallowPairEaseDuration * 0.5f;
        return Mathf.Min(ShallowPairOutStart + advance, end - EndMargin);
    }

    public static float AgileKneelDuration(float sourceLength)
    {
        float entryDuration = AgileKneelSlowStart / AgileKneelEntrySpeed;
        float downAdvance = AgileKneelRamp * (AgileKneelEntrySpeed + AgileKneelSlowSpeed) * 0.5f;
        float upAdvance = AgileKneelRamp * (AgileKneelSlowSpeed + 1f) * 0.5f;
        float remainder = sourceLength - AgileKneelSlowStart - downAdvance -
            AgileKneelHold * AgileKneelSlowSpeed - upAdvance;
        return entryDuration + AgileKneelRamp * 2f + AgileKneelHold + remainder;
    }

    private static float AgileKneelSourceTime(float time, float end)
    {
        float entryDuration = AgileKneelSlowStart / AgileKneelEntrySpeed;
        float downAdvance = AgileKneelRamp * (AgileKneelEntrySpeed + AgileKneelSlowSpeed) * 0.5f;
        float upAdvance = AgileKneelRamp * (AgileKneelSlowSpeed + 1f) * 0.5f;
        if (time <= entryDuration)
            return Mathf.Clamp(time * AgileKneelEntrySpeed, 0f, end - EndMargin);
        float elapsed = time - entryDuration;
        if (elapsed < AgileKneelRamp)
        {
            float phase = elapsed / AgileKneelRamp;
            float eased = phase * phase * phase * (1f - 0.5f * phase);
            return AgileKneelSlowStart + AgileKneelRamp *
                (AgileKneelEntrySpeed * phase - (AgileKneelEntrySpeed - AgileKneelSlowSpeed) * eased);
        }
        elapsed -= AgileKneelRamp;
        float source = AgileKneelSlowStart + downAdvance;
        if (elapsed < AgileKneelHold)
            return source + elapsed * AgileKneelSlowSpeed;
        elapsed -= AgileKneelHold;
        source += AgileKneelHold * AgileKneelSlowSpeed;
        if (elapsed < AgileKneelRamp)
        {
            float phase = elapsed / AgileKneelRamp;
            float eased = phase * phase * phase * (1f - 0.5f * phase);
            return source + AgileKneelRamp *
                (AgileKneelSlowSpeed * phase + (1f - AgileKneelSlowSpeed) * eased);
        }
        return Mathf.Min(source + upAdvance + elapsed - AgileKneelRamp, end - EndMargin);
    }

    private void Start()
    {
        try
        {
            if (clip == null || playback == null || proxy == null || proxy.enabled != proxyEnabled ||
                duration <= EndMargin || sourceStart < 0f || sourceEnd > clip.length ||
                sourceEnd <= sourceStart + EndMargin ||
                (frameRate != 30 && frameRate != 60 && frameRate != 120 && frameRate != 240 && frameRate != 480) ||
                groundOffsets == null || groundOffsets.Length != SampleCount(duration, frameRate) ||
                (returnClip != null && returnController != null) ||
                (stableIdle && returnController == null) ||
                (stepHeight < 0f || stepHeight > 0.15f || (stepHeight > 0f && !stableIdle)) ||
                (stepAnchor && stepHeight <= 0f) ||
                (measureWeapon && rifle == null) ||
                (includeWeaponInGround && (!measureWeapon || !causalGround)) ||
                (groundLeftFoot && (!causalGround || applySourceFootIk || stepHeight > 0f ||
                 returnController == null || !string.IsNullOrEmpty(collisionMode))) ||
                (anchorGroundedLeftFoot && !groundLeftFoot) ||
                (anchorRightFoot && (!anchorGroundedLeftFoot || !crouchRoundTrip)) ||
                (anchorFootRotation && !anchorRightFoot) ||
                (groundBothFeet && !anchorFootRotation) ||
                (crouchMovingBlend && !crouchRoundTrip) ||
                (shallowPair && !forwardPair) ||
                (alignPair && !shallowPair) ||
                (pairEntry && !alignPair) ||
                (heldPairEntry && !pairEntry) ||
                (crouchRoundTrip &&
                 (clip != nextClip || sourceStart != CrouchStandingTime || sourceEnd != clip.length ||
                  returnController == null || !stableIdle || !causalGround || !includeWeaponInGround ||
                  proxyEnabled || rootMode != "source" || applySourceFootIk ||
                  stepHeight > 0f || reverseClip || !string.IsNullOrEmpty(collisionMode))) ||
                (forwardPair &&
                 (nextClip == null || clip == nextClip || sourceStart != 0f ||
                  sourceEnd != (shallowPair ? ShallowPairInEnd : clip.length) ||
                  nextSkip != 0f || nextRootOffset != 0f || crouchRoundTrip || returnController == null ||
                  !stableIdle || !causalGround || !includeWeaponInGround || proxyEnabled ||
                  rootMode != "source" || applySourceFootIk || stepHeight > 0f || reverseClip ||
                  !string.IsNullOrEmpty(collisionMode))) ||
                ((holdClip == null) != (holdMask == null)) ||
                (holdClip != null && (!measureWeapon || !causalGround || returnController == null)) ||
                ((aimClip == null) != (shootClip == null) || (aimClip == null) != (aimMask == null)) ||
                ((fireShot || aimDuringRise) && aimClip == null) ||
                (aimFromShotPose && (!aimDuringRise || shootClip == null)) ||
                (agileKneel && (aimClip == null || nextClip != null || sourceStart != 0f ||
                 sourceEnd <= 1.35f || reverseClip)) ||
                (agileFootIk && (!agileKneel || !causalGround || groundLeftFoot)) ||
                (agileKneeSupport && !agileFootIk) ||
                (selectedKneelVariant < -1 || selectedKneelVariant > 1 ||
                 (selectedKneelVariant >= 0 &&
                  (!fireShot || !aimDuringRise || exitMovement == MotionPilotMovement.Idle ||
                   (selectedKneelVariant == 1) != agileKneel))) ||
                (exitMovement != MotionPilotMovement.Idle &&
                 (exitMovement != MotionPilotMovement.ForwardWalk &&
                  exitMovement != MotionPilotMovement.ForwardRun ||
                  !aimDuringRise || (!fireShot && !aimFromShotPose) ||
                  stableIdle || returnController == null ||
                  duration < (agileKneel ? AgileKneelDuration(sourceEnd) : sourceEnd - sourceStart) -
                      returnBlendLead + returnBlendDuration + 2f)) ||
                (aimClip != null &&
                 (!measureWeapon || !causalGround || returnController == null ||
                  !measureLegs || nextClip != null || sourceStart != 0f ||
                  (!agileKneel && sourceEnd < 4.8f) || reverseClip ||
                  shootClip.length <= 0.2f ||
                  (agileKneel ? AgileKneelShotStart + shootClip.length >
                      AgileKneelSlowStart / AgileKneelEntrySpeed + AgileKneelRamp + AgileKneelHold :
                      2.7f + shootClip.length > 4.05f))) ||
                (!string.IsNullOrEmpty(collisionMode) &&
                 (collisionMode != "free" && collisionMode != "wall" ||
                  !causalGround || rootMode != "source")) ||
                (drawCollisionWall && string.IsNullOrEmpty(collisionMode)) ||
                (nextClip != null &&
                 (reverseClip || nextSkip < 0f || nextSkip >= nextClip.length ||
                  nextBlendLead <= 0f || nextBlendDuration <= 0f ||
                  sourceEnd - sourceStart <= nextBlendLead ||
                  nextClip.length - nextSkip <= nextBlendDuration)) ||
                ((returnClip != null || returnController != null) &&
                 (returnBlendLead <= 0f || returnBlendDuration <= 0f)))
                throw new InvalidOperationException("The runtime recovery probe is not configured.");
            string snapshotFrames = Environment.GetEnvironmentVariable("MOTION_RECOVERY_MESH_FRAMES");
            if (!string.IsNullOrEmpty(snapshotFrames))
            {
                if (!measureWeapon)
                    throw new InvalidOperationException("Mesh snapshots require weapon measurement.");
                meshSnapshotFrames = new HashSet<int>();
                foreach (string value in snapshotFrames.Split(','))
                {
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int sample) ||
                        sample < 0 || sample >= groundOffsets.Length || !meshSnapshotFrames.Add(sample))
                        throw new InvalidOperationException("Mesh snapshot frames must be unique valid frame numbers.");
                }
            }
            Directory.CreateDirectory(Path.Combine(output, "front"));
            Directory.CreateDirectory(Path.Combine(output, "side"));
            Time.captureFramerate = frameRate;
            animator = playback.authorDemo.animator;
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            spine = RequireBone(HumanBodyBones.Spine);
            head = RequireBone(HumanBodyBones.Head);
            leftHand = RequireBone(HumanBodyBones.LeftHand);
            rightHand = RequireBone(HumanBodyBones.RightHand);
            leftFoot = RequireBone(HumanBodyBones.LeftFoot);
            rightFoot = RequireBone(HumanBodyBones.RightFoot);
            leftHip = RequireBone(HumanBodyBones.LeftUpperLeg);
            leftKnee = RequireBone(HumanBodyBones.LeftLowerLeg);
            if (measureLegs)
            {
                rightHip = RequireBone(HumanBodyBones.RightUpperLeg);
                rightKnee = RequireBone(HumanBodyBones.RightLowerLeg);
            }

            front = playback.frontCamera;
            side = playback.sideCamera;
            front.enabled = side.enabled = false;
            front.rect = side.rect = new Rect(0f, 0f, 1f, 1f);
            front.aspect = side.aspect = (float)Width / Height;
            MotionPilotPlayback.PositionCamera(front, playback.subject, new Vector3(3f, 2f, -4f));
            MotionPilotPlayback.PositionCamera(side, playback.subject, new Vector3(-4.5f, 1.65f, 0f));
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            if (!target.Create())
                throw new InvalidOperationException("Could not create the runtime recovery render texture.");
            pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            skins = playback.subject.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(item => item.enabled && item.gameObject.activeInHierarchy).ToArray();
            if (skins.Length == 0)
                throw new InvalidOperationException("The runtime recovery subject has no active skinned mesh.");
            meshes = new Mesh[skins.Length];
            visuals = new GameObject[skins.Length];
            leftFootVertices = new bool[skins.Length][];
            rightFootVertices = new bool[skins.Length][];
            if (measureWeapon)
            {
                leftHandVertices = new bool[skins.Length][];
                rightHandVertices = new bool[skins.Length][];
            }
            if (aimClip != null)
            {
                leftLegVertices = new bool[skins.Length][];
                rightLegVertices = new bool[skins.Length][];
                kneeRegionEvidence = new StringBuilder(
                    "frame,time,left_region_vertices,left_region_min_y,right_region_vertices,right_region_min_y\n");
            }
            previousVertices = new Vector3[skins.Length][];
            if (causalGround) causalVertices = new List<Vector3>[skins.Length];
            int leftVertexCount = 0;
            int rightVertexCount = 0;
            int leftHandVertexCount = 0;
            int rightHandVertexCount = 0;
            for (int index = 0; index < skins.Length; index++)
            {
                SkinnedMeshRenderer skin = skins[index];
                if (causalGround &&
                    (!UnderAnimator(skin.transform) ||
                     skin.bones.Any(bone => bone != null && !UnderAnimator(bone))))
                    throw new InvalidOperationException(
                        "Causal grounding requires each skin and its bones to move with the animator.");
                leftFootVertices[index] = WeightedBoneVertexMask(skin, leftFoot);
                rightFootVertices[index] = WeightedBoneVertexMask(skin, rightFoot);
                if (measureWeapon)
                {
                    leftHandVertices[index] = WeightedBoneVertexMask(skin, leftHand);
                    rightHandVertices[index] = WeightedBoneVertexMask(skin, rightHand);
                    leftHandVertexCount += leftHandVertices[index].Count(value => value);
                    rightHandVertexCount += rightHandVertices[index].Count(value => value);
                }
                if (aimClip != null)
                {
                    leftLegVertices[index] = WeightedBoneVertexMask(skin, leftHip);
                    rightLegVertices[index] = WeightedBoneVertexMask(skin, rightHip);
                }
                previousVertices[index] = new Vector3[skin.sharedMesh.vertexCount];
                if (causalGround)
                    causalVertices[index] = new List<Vector3>(skin.sharedMesh.vertexCount);
                leftVertexCount += leftFootVertices[index].Count(value => value);
                rightVertexCount += rightFootVertices[index].Count(value => value);
                skin.forceRenderingOff = true;
                var visual = new GameObject("Runtime recovery baked skin " + index);
                visuals[index] = visual;
                visual.transform.SetParent(skin.transform, false);
                visual.layer = skin.gameObject.layer;
                meshes[index] = new Mesh { name = "Runtime recovery baked pose " + index };
                visual.AddComponent<MeshFilter>().sharedMesh = meshes[index];
                MeshRenderer renderer = visual.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = skin.sharedMaterials;
                renderer.shadowCastingMode = skin.shadowCastingMode;
                renderer.receiveShadows = skin.receiveShadows;
            }
            if (leftVertexCount == 0 || rightVertexCount == 0)
                throw new InvalidOperationException("The runtime recovery mesh has no weighted vertices for both feet.");
            if (measureWeapon && (leftHandVertexCount == 0 || rightHandVertexCount == 0))
                throw new InvalidOperationException("The runtime recovery mesh has no weighted vertices for both hands.");
            if (causalGround) groundSampleTicks = new List<long>();
            if (measureWeapon) InitializeWeaponEvidence();
            if (measureWeapon)
                handEvidence = new StringBuilder(
                    "frame,time,left_hand_mesh_min_y,right_hand_mesh_min_y," +
                    "left_hand_near_ground_vertices,right_hand_near_ground_vertices\n");
            if (!string.IsNullOrEmpty(collisionMode)) InitializeCollisionEvidence();
            if (measureWeapon && collisionController != null)
                weaponCollisionEvidence = new StringBuilder(
                    "frame,time,wall_face_z,weapon_min_z,weapon_vertices_past_wall,weapon_crossing_depth\n");
            if (groundLeftFoot)
                footGroundEvidence = new StringBuilder(
                    "frame,time,weight,target_down,before_left,before_right,after_left,after_right," +
                    "anchor_enabled,anchor_x,anchor_z" +
                    (anchorRightFoot ? ",right_anchor_enabled,right_anchor_x,right_anchor_z" : "") +
                    (anchorFootRotation ? ",left_anchor_qx,left_anchor_qy,left_anchor_qz,left_anchor_qw," +
                        "right_anchor_qx,right_anchor_qy,right_anchor_qz,right_anchor_qw" : "") +
                    (groundBothFeet ? ",final_left_down,final_right_down,solve_passes" : "") + "\n");
            if (agileFootIk)
                agileFootEvidence = new StringBuilder(
                    "frame,time,left_before,right_before,left_lift,right_lift," +
                    "left_weight,right_weight,left_after,right_after,body_lower,knee_before,knee_after\n");
            if (measureLegs)
                legEvidence = new StringBuilder(
                    "frame,time,right_hip_x,right_hip_y,right_hip_z,right_knee_x,right_knee_y,right_knee_z," +
                    "right_foot_qx,right_foot_qy,right_foot_qz,right_foot_qw," +
                    "left_knee_qx,left_knee_qy,left_knee_qz,left_knee_qw," +
                    "right_knee_qx,right_knee_qy,right_knee_qz,right_knee_qw\n");
            if (selectedKneelVariant >= 0)
            {
                actionKneelVariant = selectedKneelVariant;
                kneelVariantEvidence = new StringBuilder("frame,time,variant_id\n");
            }
            if (exitMovement != MotionPilotMovement.Idle)
                exitEvidence = new StringBuilder(
                    "frame,time,target_speed,current_speed,movement_state,movement_next_state,in_transition," +
                    "walk_clip_weight,run_clip_weight,subject_x,subject_y,subject_z,forward_x,forward_z," +
                    "suppressed_root_delta_x,suppressed_root_delta_y,suppressed_root_delta_z\n");

            graph = PlayableGraph.Create("Runtime recovery proxy comparison");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            sourcePlayable = AnimationClipPlayable.Create(graph, clip);
            sourcePlayable.SetApplyFootIK(applySourceFootIk);
            sourcePlayable.SetTime(reverseClip ? sourceEnd - EndMargin : sourceStart);
            if (crouchRoundTrip || pairEntry) sourcePlayable.SetSpeed(0d);
            sourceDuration = agileKneel ? AgileKneelDuration(sourceEnd) : sourceEnd - sourceStart;
            Playable recoveryPlayable = sourcePlayable;
            if (nextClip != null)
            {
                float pairEntryDelay = pairEntry ? ForwardPairEntryDelay(heldPairEntry) : 0f;
                nextBlendStart = crouchRoundTrip ?
                    CrouchEntryStart + (crouchMovingBlend ? 0f : CrouchEntryDuration) +
                    sourceDuration + CrouchSeamDelay :
                    forwardPair ? sourceDuration + ForwardPairSeamDelay +
                        (shallowPair ? ShallowPairEaseDuration * 0.5f : 0f) + pairEntryDelay :
                    sourceDuration - nextBlendLead;
                sourceDuration = crouchRoundTrip ? CrouchRoundTripSourceDuration(clip.length, crouchMovingBlend) :
                    forwardPair ? ForwardPairSourceDuration(sourceDuration, nextClip.length, shallowPair) + pairEntryDelay :
                    nextBlendStart + nextClip.length - nextSkip;
                nextPlayable = AnimationClipPlayable.Create(graph, nextClip);
                nextPlayable.SetApplyFootIK(false);
                nextPlayable.SetTime(shallowPair ? ShallowPairOutStart :
                    crouchRoundTrip || forwardPair ? 0d : nextClip.length - nextSkip - EndMargin);
                nextPlayable.SetSpeed(0d);
                Playable nextInput = nextPlayable;
                if (alignPair)
                {
                    pairAlignmentPlayable = AnimationScriptPlayable.Create(graph, new PairAlignmentJob(), 1);
                    if (!graph.Connect(nextPlayable, 0, pairAlignmentPlayable, 0))
                        throw new InvalidOperationException("Could not connect the paired pose alignment.");
                    pairAlignmentPlayable.SetInputWeight(0, 1f);
                    nextInput = pairAlignmentPlayable;
                }
                sourceMixer = AnimationMixerPlayable.Create(graph, 2);
                if (!graph.Connect(sourcePlayable, 0, sourceMixer, 0) ||
                    !graph.Connect(nextInput, 0, sourceMixer, 1))
                    throw new InvalidOperationException("Could not connect the recovery sequence clips.");
                sourceMixer.SetInputWeight(0, 1f);
                sourceMixer.SetInputWeight(1, 0f);
                recoveryPlayable = sourceMixer;
            }
            if (holdClip != null)
            {
                var holdPlayable = AnimationClipPlayable.Create(graph, holdClip);
                holdPlayable.SetApplyFootIK(false);
                holdPlayable.SetSpeed(0d);
                var holdMixer = AnimationLayerMixerPlayable.Create(graph, 2);
                if (!graph.Connect(recoveryPlayable, 0, holdMixer, 0) ||
                    !graph.Connect(holdPlayable, 0, holdMixer, 1))
                    throw new InvalidOperationException("Could not connect the rifle-hold screening layer.");
                holdMixer.SetInputWeight(0, 1f);
                holdMixer.SetInputWeight(1, 1f);
                holdMixer.SetLayerMaskFromAvatarMask(1, holdMask);
                recoveryPlayable = holdMixer;
            }
            if (aimClip != null)
            {
                var aimPlayable = AnimationClipPlayable.Create(
                    graph, aimFromShotPose ? shootClip : aimClip);
                aimPlayable.SetApplyFootIK(false);
                if (aimFromShotPose)
                {
                    aimPlayable.SetTime(AimShotReadyTime);
                    aimPlayable.SetSpeed(0d);
                }
                shootPlayable = AnimationClipPlayable.Create(graph, shootClip);
                shootPlayable.SetApplyFootIK(false);
                if (aimFromShotPose) shootPlayable.SetTime(AimShotReadyTime);
                shootPlayable.SetSpeed(0d);
                aimShotMixer = AnimationMixerPlayable.Create(graph, 2);
                if (!graph.Connect(aimPlayable, 0, aimShotMixer, 0) ||
                    !graph.Connect(shootPlayable, 0, aimShotMixer, 1))
                    throw new InvalidOperationException("Could not connect the knee aim and shot clips.");
                aimShotMixer.SetInputWeight(0, 1f);
                aimShotMixer.SetInputWeight(1, 0f);
                aimLayerMixer = AnimationLayerMixerPlayable.Create(graph, 2);
                if (!graph.Connect(recoveryPlayable, 0, aimLayerMixer, 0) ||
                    !graph.Connect(aimShotMixer, 0, aimLayerMixer, 1))
                    throw new InvalidOperationException("Could not connect the knee aim screening layer.");
                aimLayerMixer.SetInputWeight(0, 1f);
                aimLayerMixer.SetInputWeight(1, 0f);
                aimLayerMixer.SetLayerMaskFromAvatarMask(1, aimMask);
                recoveryPlayable = aimLayerMixer;
                aimShotEvidence = new StringBuilder("frame,time,source_time,aim_weight,shot_weight,shot_time\n");
            }
            AnimationPlayableOutput animationOutput = AnimationPlayableOutput.Create(graph, "Recovery", animator);
            Playable resultPlayable = recoveryPlayable;
            if (returnClip != null || returnController != null)
            {
                mixer = AnimationMixerPlayable.Create(graph, 2);
                if (!graph.Connect(recoveryPlayable, 0, mixer, 0))
                    throw new InvalidOperationException("Could not connect the recovery sequence.");
                if (returnClip != null)
                {
                    idlePlayable = AnimationClipPlayable.Create(graph, returnClip);
                    idlePlayable.SetApplyFootIK(false);
                    idlePlayable.SetSpeed(0d);
                    if (!graph.Connect(idlePlayable, 0, mixer, 1))
                        throw new InvalidOperationException("Could not connect the reference idle clip.");
                }
                else
                {
                    controllerPlayable = AnimatorControllerPlayable.Create(graph, returnController);
                    idleLayer = controllerPlayable.GetLayerIndex("Idles");
                    movementLayer = controllerPlayable.GetLayerIndex("Movement");
                    holdLayer = controllerPlayable.GetLayerIndex("Weapon Hold Arms");
                    combatLayer = controllerPlayable.GetLayerIndex("Motion Pilot Combat");
                    if (idleLayer < 0 || movementLayer < 0 || holdLayer < 0 || combatLayer < 0)
                        throw new InvalidOperationException("The return controller is missing a required layer.");
                    if (exitMovement != MotionPilotMovement.Idle &&
                        !controllerPlayable.HasState(movementLayer, Animator.StringToHash("Movement.LocomotionBlendAligned")))
                        throw new InvalidOperationException("The return controller is missing the accepted locomotion candidate.");
                    if (!graph.Connect(controllerPlayable, 0, mixer, 1))
                        throw new InvalidOperationException("Could not connect the pilot controller.");
                }
                if (!mixer.IsValid())
                    throw new InvalidOperationException("Could not connect the recovery and idle clips.");
                mixer.SetInputWeight(0, crouchRoundTrip || pairEntry ? 0f : 1f);
                mixer.SetInputWeight(1, crouchRoundTrip || pairEntry ? 1f : 0f);
                resultPlayable = mixer;
            }
            if (stepHeight > 0f)
            {
                stepPlayable = AnimationScriptPlayable.Create(graph, new StepLiftJob(), 1);
                if (!graph.Connect(resultPlayable, 0, stepPlayable, 0))
                    throw new InvalidOperationException("Could not connect the experimental step correction.");
                stepPlayable.SetInputWeight(0, 1f);
                resultPlayable = stepPlayable;
            }
            if (groundLeftFoot)
            {
                footGroundPlayable = AnimationScriptPlayable.Create(graph, new FootGroundJob(), 1);
                if (!graph.Connect(resultPlayable, 0, footGroundPlayable, 0))
                    throw new InvalidOperationException("Could not connect the experimental foot-ground correction.");
                footGroundPlayable.SetInputWeight(0, 1f);
                resultPlayable = footGroundPlayable;
            }
            if (agileFootIk)
            {
                agileFootPlayable = AnimationScriptPlayable.Create(graph, new AgileFootLiftJob(), 1);
                if (!graph.Connect(resultPlayable, 0, agileFootPlayable, 0))
                    throw new InvalidOperationException("Could not connect the agile foot screening correction.");
                agileFootPlayable.SetInputWeight(0, 1f);
                resultPlayable = agileFootPlayable;
            }
            animationOutput.SetSourcePlayable(resultPlayable);
            graph.Play();
            if (returnController != null)
            {
                Vector3 rootPosition = animator.transform.position;
                Quaternion rootRotation = animator.transform.rotation;
                mixer.SetInputWeight(0, 0f);
                mixer.SetInputWeight(1, 1f);
                graph.Evaluate(0f);
                SetControllerStates();
                graph.Evaluate(0f);
                if (stableIdle) controllerPlayable.SetSpeed(0d);
                mixer.SetInputWeight(0, crouchRoundTrip || pairEntry ? 0f : 1f);
                mixer.SetInputWeight(1, crouchRoundTrip || pairEntry ? 1f : 0f);
                animator.transform.SetPositionAndRotation(rootPosition, rootRotation);
            }
            if (alignPair) CalibratePairAlignment();
            evidence = new StringBuilder(
                "frame,time,root_x,root_y,root_z,spine_qx,spine_qy,spine_qz,spine_qw," +
                "head_x,head_y,head_z,left_hand_x,left_hand_y,left_hand_z,right_hand_x,right_hand_y,right_hand_z," +
                "left_foot_x,left_foot_y,left_foot_z,right_foot_x,right_foot_y,right_foot_z,skin_min_y,skin_max_y," +
                "left_foot_mesh_min_y,right_foot_mesh_min_y,ground_offset_y,blend_weight,proxy_enabled," +
                "proxy_rotation_delta_deg,proxy_head_delta_m,idle_state,idle_next_state,idle_transition," +
                "hold_state,movement_state,combat_state,source_time," +
                "left_near_ground_vertices,left_near_ground_displacement_sum,left_near_ground_displacement_max," +
                "right_near_ground_vertices,right_near_ground_displacement_sum,right_near_ground_displacement_max," +
                "next_source_time,next_weight,root_alignment_y,step_lift,step_weight," +
                "left_hip_x,left_hip_y,left_hip_z,left_knee_x,left_knee_y,left_knee_z," +
                "left_foot_qx,left_foot_qy,left_foot_qz,left_foot_qw,anchor_weight,anchor_x,anchor_z\n");
            Debug.LogFormat("RECOVERY RUNTIME START: {0}, proxy enabled {1}, root {2}.",
                clipPath, proxy.enabled, rootMode);
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void Update()
    {
        if (failed) return;
        try
        {
            if (evaluated)
                throw new InvalidOperationException("The runtime recovery frame was evaluated twice.");
            float time = Mathf.Min(frame / (float)frameRate, duration - EndMargin);
            float step = time - previousTime;
            frameStep = step;
            bool captureAnchor = false;
            if (pairEntry && time < CrouchEntryStart)
                proxy.enabled = true;
            else if (pairEntry && time < sourceDuration - returnBlendLead + returnBlendDuration)
                proxy.enabled = false;
            animator.transform.position -= Vector3.up * (previousOffset + previousRootAlignment);
            if (aimClip != null)
            {
                float aimStart = 0f;
                float aimDuration = agileKneel ? 0.4f : 0.6f;
                float shotStart = agileKneel ? AgileKneelShotStart : 2.7f;
                aimWeight = Mathf.SmoothStep(0f, 1f, (time - aimStart) / aimDuration) *
                    (aimDuringRise ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (time - 4.05f) / 0.5f));
                float shotTime = Mathf.Clamp(
                    (aimFromShotPose ? AimShotReadyTime : 0f) + Mathf.Max(0f, time - shotStart),
                    0f, shootClip.length - EndMargin);
                shotWeight = fireShot ?
                    Mathf.SmoothStep(0f, 1f, (time - shotStart) / 0.1f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (time - shotStart - shootClip.length + 0.1f) / 0.1f)) : 0f;
                shootPlayable.SetTime(shotTime);
                aimShotMixer.SetInputWeight(0, 1f - shotWeight);
                aimShotMixer.SetInputWeight(1, shotWeight);
                aimLayerMixer.SetInputWeight(1, aimWeight);
            }
            if (nextClip != null)
            {
                float seamDuration = crouchRoundTrip ? CrouchSeamDuration :
                    forwardPair ? ForwardPairSeamDuration : nextBlendDuration;
                nextWeight = Mathf.SmoothStep(0f, 1f, (time - nextBlendStart) / seamDuration);
                sourceMixer.SetInputWeight(0, 1f - nextWeight);
                sourceMixer.SetInputWeight(1, nextWeight);
                if (step > 0f)
                {
                    float nextEnd = nextClip.length - nextSkip - EndMargin;
                    float nextStart = forwardPair ? sourceDuration - nextClip.length +
                        (shallowPair ? ShallowPairOutStart - ShallowPairEaseDuration * 0.5f : 0f) :
                        sourceDuration - CrouchStandingTime;
                    float current = crouchRoundTrip ?
                        Mathf.Clamp(time - nextStart, 0f, CrouchStandingTime - EndMargin) :
                        shallowPair ? ShallowPairNextTime(time, nextStart, nextClip.length) :
                        forwardPair ? Mathf.Clamp(time - nextStart, 0f, nextEnd) :
                        Mathf.Max(0f, nextEnd - Mathf.Max(0f, time - nextBlendStart));
                    float previous = crouchRoundTrip ?
                        Mathf.Clamp(previousTime - nextStart, 0f, CrouchStandingTime - EndMargin) :
                        shallowPair ? ShallowPairNextTime(previousTime, nextStart, nextClip.length) :
                        forwardPair ? Mathf.Clamp(previousTime - nextStart, 0f, nextEnd) :
                        Mathf.Max(0f, nextEnd - Mathf.Max(0f, previousTime - nextBlendStart));
                    nextPlayable.SetSpeed((current - previous) / step);
                }
            }
            if (returnClip != null || returnController != null)
            {
                float blendStart = sourceDuration - returnBlendLead;
                blendWeight = (crouchRoundTrip || pairEntry) && time < CrouchEntryStart + CrouchEntryDuration ?
                    1f - Mathf.SmoothStep(0f, 1f, (time - CrouchEntryStart) / CrouchEntryDuration) :
                    Mathf.SmoothStep(0f, 1f, (time - blendStart) / returnBlendDuration);
                mixer.SetInputWeight(0, 1f - blendWeight);
                mixer.SetInputWeight(1, blendWeight);
                if (stepHeight > 0f)
                {
                    float phase = Mathf.Clamp01((time - blendStart) / returnBlendDuration);
                    captureAnchor = stepAnchor && !anchorCaptured && time >= blendStart;
                    float swingPhase = stepAnchor ? Mathf.Clamp01((phase - 0.2f) / 0.8f) : phase;
                    float arc = Mathf.Sin(Mathf.PI * swingPhase);
                    stepLift = stepHeight * arc * arc;
                    anchorWeight = stepAnchor && (anchorCaptured || captureAnchor) ?
                        1f - Mathf.SmoothStep(0f, 1f, (phase - 0.2f) / 0.55f) : 0f;
                    float enterWeight = stepAnchor ?
                        (anchorCaptured || captureAnchor ?
                            Mathf.SmoothStep(0f, 1f, phase / 0.12f) : 0f) :
                        Mathf.SmoothStep(0f, 1f, phase / 0.15f);
                    stepWeight = enterWeight * Mathf.SmoothStep(0f, 1f, (1f - phase) / 0.15f);
                    stepPlayable.SetJobData(new StepLiftJob
                    {
                        lift = stepLift,
                        weight = stepWeight,
                        anchorWeight = anchorWeight,
                        anchor = anchorPosition,
                        captureAnchor = captureAnchor ? 1 : 0
                    });
                }
                if (returnClip != null)
                    idlePlayable.SetTime(Mathf.Max(0f, time - blendStart));
                if (time >= blendStart + returnBlendDuration)
                {
                    proxy.enabled = true;
                    if (stableIdle) controllerPlayable.SetSpeed(1d);
                }
            }
            if (step > 0f && (reverseClip || nextClip != null || returnClip != null || returnController != null))
            {
                float lastSourceTime = sourceEnd - EndMargin;
                float crouchElapsed = crouchMovingBlend ?
                    time - CrouchEntryStart : time - CrouchEntryStart - CrouchEntryDuration;
                float previousCrouchElapsed = crouchMovingBlend ?
                    previousTime - CrouchEntryStart : previousTime - CrouchEntryStart - CrouchEntryDuration;
                float pairDelay = pairEntry ? ForwardPairEntryDelay(heldPairEntry) : 0f;
                float current = agileKneel ? AgileKneelSourceTime(time, sourceEnd) : crouchRoundTrip ?
                    Mathf.Min(sourceStart + Mathf.Max(0f, crouchElapsed),
                        lastSourceTime) : shallowPair ? ShallowPairSourceTime(time - pairDelay) : reverseClip ?
                    Mathf.Max(sourceStart, lastSourceTime - time) : Mathf.Min(sourceStart + time, lastSourceTime);
                float previous = agileKneel ? AgileKneelSourceTime(previousTime, sourceEnd) : crouchRoundTrip ?
                    Mathf.Min(sourceStart + Mathf.Max(0f, previousCrouchElapsed),
                        lastSourceTime) : shallowPair ? ShallowPairSourceTime(previousTime - pairDelay) : reverseClip ?
                    Mathf.Max(sourceStart, lastSourceTime - previousTime) :
                    Mathf.Min(sourceStart + previousTime, lastSourceTime);
                sourcePlayable.SetSpeed((current - previous) / step);
            }
            if (exitMovement != MotionPilotMovement.Idle &&
                time >= sourceDuration - returnBlendLead + returnBlendDuration)
            {
                if (!exitStarted)
                {
                    controllerPlayable.CrossFadeInFixedTime("Movement.LocomotionBlendAligned",
                        MotionPilotPlayback.BlendStateTransitionDuration, movementLayer);
                    exitStarted = true;
                }
                float targetSpeed = MotionPilotInput.SignedSpeed(exitMovement);
                exitSpeed = MotionPilotInput.MoveTowards(exitSpeed, targetSpeed,
                    MotionPilotPlayback.LocomotionAcceleration * step);
                controllerPlayable.SetFloat(MotionPilotPlayback.LocomotionSpeedParameter, exitSpeed);
                playback.subject.position += playback.subject.forward * (exitSpeed * step);
            }
            Vector3 rootBeforeEvaluation = animator.transform.position;
            Quaternion rotationBeforeEvaluation = animator.transform.rotation;
            if (groundLeftFoot) footGroundPlayable.SetJobData(new FootGroundJob());
            if (agileFootIk) agileFootPlayable.SetJobData(new AgileFootLiftJob());
            graph.Evaluate(step);
            if (exitStarted)
            {
                suppressedRootDelta = animator.transform.position - rootBeforeEvaluation;
                animator.transform.SetPositionAndRotation(rootBeforeEvaluation, rotationBeforeEvaluation);
            }
            if (alignPair && nextWeight > 0f && blendWeight < 1f &&
                Quaternion.Angle(animator.transform.rotation, pairAlignmentRotation) > 0.001f)
                throw new InvalidOperationException("The fixed-world pair alignment requires a stationary root rotation.");
            if (collisionController != null)
            {
                desiredRootDelta = animator.transform.position - rootBeforeEvaluation;
                Vector3 beforeMove = collisionController.transform.position;
                rootCollisionFlags = collisionController.Move(
                    new Vector3(desiredRootDelta.x, 0f, desiredRootDelta.z));
                Vector3 resolved = collisionController.transform.position;
                actualRootDelta = resolved - beforeMove;
                Vector3 animated = animator.transform.position;
                animator.transform.position = new Vector3(resolved.x, animated.y, resolved.z);
            }
            if (captureAnchor)
            {
                StepLiftJob sampledJob = stepPlayable.GetJobData<StepLiftJob>();
                if (sampledJob.anchorCaptured != 1)
                    throw new InvalidOperationException("The step job did not capture its foot goal.");
                anchorPosition = sampledJob.anchor;
                anchorCaptured = true;
            }
            previousTime = time;
            previousRootAlignment = nextRootOffset * nextWeight;
            if (!causalGround) previousOffset = groundOffsets[frame];
            animator.transform.position += Vector3.up *
                (previousRootAlignment + (causalGround ? 0f : previousOffset));
            beforeProxySpine = spine.rotation;
            beforeProxyHead = head.position;
            evaluated = true;
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void LateUpdate()
    {
        if (failed) return;
        try
        {
            if (!evaluated)
                throw new InvalidOperationException("The runtime recovery frame was not evaluated.");
            if (causalGround)
            {
                long sampleStart = System.Diagnostics.Stopwatch.GetTimestamp();
                float minimum = float.PositiveInfinity;
                for (int index = 0; index < skins.Length; index++)
                {
                    skins[index].BakeMesh(meshes[index]);
                    meshes[index].GetVertices(causalVertices[index]);
                    foreach (Vector3 vertex in causalVertices[index])
                        minimum = Mathf.Min(minimum, skins[index].transform.TransformPoint(vertex).y);
                }
                if (agileFootIk)
                {
                    float beforeLeft = CausalFootMinimum(leftFootVertices);
                    float beforeRight = CausalFootMinimum(rightFootVertices);
                    float leftLift = Mathf.Max(0f, 0.001f - beforeLeft);
                    float rightLift = Mathf.Max(0f, 0.001f - beforeRight);
                    if (leftLift > 0.25f || rightLift > 0.25f)
                        throw new InvalidOperationException("The agile foot correction exceeds its diagnostic limit.");
                    float leftWeight = Mathf.SmoothStep(0f, 1f, leftLift / 0.05f) * (1f - blendWeight);
                    float rightWeight = Mathf.SmoothStep(0f, 1f, rightLift / 0.05f) * (1f - blendWeight);
                    var job = new AgileFootLiftJob
                    {
                        leftLift = leftLift,
                        rightLift = rightLift,
                        leftWeight = leftWeight,
                        rightWeight = rightWeight
                    };
                    float bodyLower = 0f;
                    float kneeBefore = 0f;
                    float kneeAfter = 0f;
                    if (leftWeight > 0f || rightWeight > 0f)
                    {
                        agileFootPlayable.SetJobData(job);
                        Vector3 rootBeforeCorrection = animator.transform.position;
                        double sourceBeforeCorrection = sourcePlayable.GetTime();
                        graph.Evaluate(0f);
                        if (Vector3.Distance(animator.transform.position, rootBeforeCorrection) > 0.00001f ||
                            Math.Abs(sourcePlayable.GetTime() - sourceBeforeCorrection) > 0.000001d)
                            throw new InvalidOperationException("The agile foot correction advanced the motion or moved the root.");
                        beforeProxySpine = spine.rotation;
                        beforeProxyHead = head.position;
                        minimum = float.PositiveInfinity;
                        for (int index = 0; index < skins.Length; index++)
                        {
                            skins[index].BakeMesh(meshes[index]);
                            meshes[index].GetVertices(causalVertices[index]);
                            foreach (Vector3 vertex in causalVertices[index])
                                minimum = Mathf.Min(minimum, skins[index].transform.TransformPoint(vertex).y);
                        }
                        if (agileKneeSupport)
                        {
                            kneeBefore = CausalKneeMinimum(rightLegVertices, rightKnee);
                            float sourceTime = (float)sourcePlayable.GetTime();
                            float enter = Mathf.SmoothStep(0f, 1f, (sourceTime - 0.9f) / 0.15f);
                            float leave = 1f - Mathf.SmoothStep(0f, 1f, (sourceTime - 1.2f) / 0.15f);
                            bodyLower = Mathf.Clamp((kneeBefore - 0.005f) * 1.4f, 0f, 0.08f) * enter * leave;
                            if (bodyLower > 0f)
                            {
                                job.bodyLower = bodyLower;
                                agileFootPlayable.SetJobData(job);
                                graph.Evaluate(0f);
                                if (Vector3.Distance(animator.transform.position, rootBeforeCorrection) > 0.00001f ||
                                    Math.Abs(sourcePlayable.GetTime() - sourceBeforeCorrection) > 0.000001d)
                                    throw new InvalidOperationException("The knee correction advanced the motion or moved the root.");
                                beforeProxySpine = spine.rotation;
                                beforeProxyHead = head.position;
                                minimum = float.PositiveInfinity;
                                for (int index = 0; index < skins.Length; index++)
                                {
                                    skins[index].BakeMesh(meshes[index]);
                                    meshes[index].GetVertices(causalVertices[index]);
                                    foreach (Vector3 vertex in causalVertices[index])
                                        minimum = Mathf.Min(minimum, skins[index].transform.TransformPoint(vertex).y);
                                }
                            }
                            kneeAfter = CausalKneeMinimum(rightLegVertices, rightKnee);
                        }
                    }
                    float afterLeft = CausalFootMinimum(leftFootVertices);
                    float afterRight = CausalFootMinimum(rightFootVertices);
                    agileFootEvidence.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},{1:F5},{2:F6},{3:F6},{4:F6},{5:F6},{6:F6},{7:F6},{8:F6},{9:F6},{10:F6},{11:F6},{12:F6}\n",
                        frame, previousTime, beforeLeft, beforeRight, leftLift, rightLift,
                        leftWeight, rightWeight, afterLeft, afterRight, bodyLower, kneeBefore, kneeAfter);
                }
                if (groundLeftFoot && blendWeight < 1f)
                {
                    float beforeLeft = CausalFootMinimum(leftFootVertices);
                    float beforeRight = CausalFootMinimum(rightFootVertices);
                    if (beforeRight > minimum + 0.02f)
                        throw new InvalidOperationException("The right foot is not the reference floor support.");
                    float targetDown = Mathf.Clamp(beforeLeft - beforeRight, 0f, 0.15f);
                    float weight = 1f - blendWeight;
                    float leftDown = targetDown;
                    float rightDown = 0f;
                    float afterLeft = beforeLeft;
                    float afterRight = beforeRight;
                    int solvePasses = 0;
                    int maximumPasses = groundBothFeet ? 3 : 1;
                    for (int pass = 0; pass < maximumPasses; pass++)
                    {
                        bool captureFootAnchor = anchorGroundedLeftFoot && !groundFootAnchorCaptured;
                        bool captureRightFootAnchor = anchorRightFoot && !rightFootAnchorCaptured;
                        footGroundPlayable.SetJobData(new FootGroundJob {
                            down = leftDown,
                            rightDown = rightDown,
                            weight = weight,
                            useAnchor = anchorGroundedLeftFoot ? 1 : 0,
                            captureAnchor = captureFootAnchor ? 1 : 0,
                            anchor = groundFootAnchor,
                            useRotationAnchor = anchorFootRotation ? 1 : 0,
                            anchorRotation = groundFootAnchorRotation,
                            useRightAnchor = anchorRightFoot ? 1 : 0,
                            captureRightAnchor = captureRightFootAnchor ? 1 : 0,
                            rightAnchor = rightFootAnchor,
                            rightAnchorRotation = rightFootAnchorRotation
                        });
                        Vector3 rootBeforeCorrection = animator.transform.position;
                        double sourceBeforeCorrection = sourcePlayable.GetTime();
                        double nextBeforeCorrection = nextClip == null ? 0d : nextPlayable.GetTime();
                        graph.Evaluate(0f);
                        if (Vector3.Distance(animator.transform.position, rootBeforeCorrection) > 0.00001f ||
                            Math.Abs(sourcePlayable.GetTime() - sourceBeforeCorrection) > 0.000001d ||
                            (nextClip != null && Math.Abs(nextPlayable.GetTime() - nextBeforeCorrection) > 0.000001d))
                            throw new InvalidOperationException("The foot correction advanced the source or moved the root.");
                        if (captureFootAnchor || captureRightFootAnchor)
                        {
                            FootGroundJob sampledJob = footGroundPlayable.GetJobData<FootGroundJob>();
                            if (captureFootAnchor && sampledJob.anchorCaptured != 1)
                                throw new InvalidOperationException("The foot-ground job did not capture its goal.");
                            if (captureRightFootAnchor && sampledJob.rightAnchorCaptured != 1)
                                throw new InvalidOperationException("The foot-ground job did not capture the right foot goal.");
                            if (captureFootAnchor)
                            {
                                groundFootAnchor = sampledJob.anchor;
                                groundFootAnchorRotation = sampledJob.anchorRotation;
                                groundFootAnchorCaptured = true;
                            }
                            if (captureRightFootAnchor)
                            {
                                rightFootAnchor = sampledJob.rightAnchor;
                                rightFootAnchorRotation = sampledJob.rightAnchorRotation;
                                rightFootAnchorCaptured = true;
                            }
                        }
                        minimum = float.PositiveInfinity;
                        for (int index = 0; index < skins.Length; index++)
                        {
                            skins[index].BakeMesh(meshes[index]);
                            meshes[index].GetVertices(causalVertices[index]);
                            foreach (Vector3 vertex in causalVertices[index])
                                minimum = Mathf.Min(minimum, skins[index].transform.TransformPoint(vertex).y);
                        }
                        afterLeft = CausalFootMinimum(leftFootVertices);
                        afterRight = CausalFootMinimum(rightFootVertices);
                        solvePasses++;
                        float gap = afterLeft - afterRight;
                        if (!groundBothFeet || Mathf.Abs(gap) <= 0.001f ||
                            weight < 0.05f || pass == maximumPasses - 1) break;
                        float correction = Mathf.Abs(gap) / weight;
                        if (gap > 0f) leftDown = Mathf.Min(0.15f, leftDown + correction);
                        else rightDown = Mathf.Min(0.15f, rightDown + correction);
                    }
                    string rightAnchorEvidence = anchorRightFoot ?
                        string.Format(CultureInfo.InvariantCulture, ",1,{0:F6},{1:F6}",
                            rightFootAnchor.x, rightFootAnchor.z) : "";
                    string rotationEvidence = anchorFootRotation ?
                        string.Format(CultureInfo.InvariantCulture,
                            ",{0:F6},{1:F6},{2:F6},{3:F6},{4:F6},{5:F6},{6:F6},{7:F6}",
                            groundFootAnchorRotation.x, groundFootAnchorRotation.y, groundFootAnchorRotation.z,
                            groundFootAnchorRotation.w, rightFootAnchorRotation.x, rightFootAnchorRotation.y,
                            rightFootAnchorRotation.z, rightFootAnchorRotation.w) : "";
                    string bothGroundEvidence = groundBothFeet ?
                        string.Format(CultureInfo.InvariantCulture, ",{0:F6},{1:F6},{2}",
                            leftDown, rightDown, solvePasses) : "";
                    footGroundEvidence.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},{1:F5},{2:F6},{3:F6},{4:F6},{5:F6},{6:F6},{7:F6},{8},{9:F6},{10:F6}{11}{12}{13}\n",
                        frame, previousTime, weight, targetDown, beforeLeft, beforeRight, afterLeft, afterRight,
                        anchorGroundedLeftFoot ? 1 : 0, groundFootAnchor.x, groundFootAnchor.z,
                        rightAnchorEvidence, rotationEvidence, bothGroundEvidence);
                }
                if (includeWeaponInGround) minimum = Mathf.Min(minimum, WeaponMinimum());
                float requiredOffset = 0.001f - minimum;
                if (float.IsNaN(requiredOffset) || float.IsInfinity(requiredOffset) ||
                    Mathf.Abs(requiredOffset) > 1f)
                    throw new InvalidOperationException("The causal ground correction is outside its fixture bounds.");
                previousOffset = frame == 0 ? requiredOffset :
                    Mathf.Max(requiredOffset, previousOffset - 1.3f * frameStep);
                animator.transform.position += Vector3.up * previousOffset;
                beforeProxyHead += Vector3.up * previousOffset;
                groundSampleTicks.Add(System.Diagnostics.Stopwatch.GetTimestamp() - sampleStart);
            }
            float skinMin = float.PositiveInfinity;
            float skinMax = float.NegativeInfinity;
            float leftFootMin = float.PositiveInfinity;
            float rightFootMin = float.PositiveInfinity;
            float leftHandMin = float.PositiveInfinity;
            float rightHandMin = float.PositiveInfinity;
            float leftKneeRegionMin = float.PositiveInfinity;
            float rightKneeRegionMin = float.PositiveInfinity;
            int leftKneeRegionCount = 0;
            int rightKneeRegionCount = 0;
            int leftHandNearCount = 0;
            int rightHandNearCount = 0;
            int leftNearCount = 0;
            int rightNearCount = 0;
            float leftNearSum = 0f;
            float rightNearSum = 0f;
            float leftNearMax = 0f;
            float rightNearMax = 0f;
            float bodyMinimumZ = float.PositiveInfinity;
            int verticesPastWall = 0;
            for (int index = 0; index < skins.Length; index++)
            {
                if (!causalGround) skins[index].BakeMesh(meshes[index]);
                IReadOnlyList<Vector3> vertices = causalGround ?
                    (IReadOnlyList<Vector3>)causalVertices[index] : meshes[index].vertices;
                if (vertices.Count == 0 || vertices.Count != leftFootVertices[index].Length ||
                    vertices.Count != rightFootVertices[index].Length)
                    throw new InvalidOperationException("The runtime recovery skin pose did not bake correctly.");
                for (int vertex = 0; vertex < vertices.Count; vertex++)
                {
                    Vector3 world = skins[index].transform.TransformPoint(vertices[vertex]);
                    Vector3 previous = previousVertices[index][vertex];
                    float y = world.y;
                    skinMin = Mathf.Min(skinMin, y);
                    skinMax = Mathf.Max(skinMax, y);
                    if (collisionController != null)
                    {
                        bodyMinimumZ = Mathf.Min(bodyMinimumZ, world.z);
                        if (collisionWallReady && WallCrossingDepth(world) > 0f)
                            verticesPastWall++;
                    }
                    if (leftFootVertices[index][vertex]) leftFootMin = Mathf.Min(leftFootMin, y);
                    if (rightFootVertices[index][vertex]) rightFootMin = Mathf.Min(rightFootMin, y);
                    if (kneeRegionEvidence != null)
                    {
                        if (leftLegVertices[index][vertex] &&
                            (world - leftKnee.position).sqrMagnitude <= 0.12f * 0.12f)
                        {
                            leftKneeRegionMin = Mathf.Min(leftKneeRegionMin, y);
                            leftKneeRegionCount++;
                        }
                        if (rightLegVertices[index][vertex] &&
                            (world - rightKnee.position).sqrMagnitude <= 0.12f * 0.12f)
                        {
                            rightKneeRegionMin = Mathf.Min(rightKneeRegionMin, y);
                            rightKneeRegionCount++;
                        }
                    }
                    if (measureWeapon && leftHandVertices[index][vertex])
                    {
                        leftHandMin = Mathf.Min(leftHandMin, y);
                        if (y <= 0.02f) leftHandNearCount++;
                    }
                    if (measureWeapon && rightHandVertices[index][vertex])
                    {
                        rightHandMin = Mathf.Min(rightHandMin, y);
                        if (y <= 0.02f) rightHandNearCount++;
                    }
                    if (frame > 0 && y <= 0.02f && previous.y <= 0.02f)
                    {
                        float delta = new Vector2(world.x - previous.x, world.z - previous.z).magnitude;
                        if (leftFootVertices[index][vertex])
                        {
                            leftNearCount++;
                            leftNearSum += delta;
                            leftNearMax = Mathf.Max(leftNearMax, delta);
                        }
                        if (rightFootVertices[index][vertex])
                        {
                            rightNearCount++;
                            rightNearSum += delta;
                            rightNearMax = Mathf.Max(rightNearMax, delta);
                        }
                    }
                    previousVertices[index][vertex] = world;
                }
            }
            Vector3 root = animator.transform.position;
            Quaternion rotation = spine.rotation;
            evidence.AppendFormat(CultureInfo.InvariantCulture,
                "{0},{1:F5},{2:F5},{3:F5},{4:F5},{5:F6},{6:F6},{7:F6},{8:F6}," +
                "{9:F5},{10:F5},{11:F5},{12:F5},{13:F5},{14:F5},{15:F5},{16:F5},{17:F5}," +
                "{18:F5},{19:F5},{20:F5},{21:F5},{22:F5},{23:F5},{24:F5},{25:F5}," +
                "{26:F5},{27:F5},{28:F5},{29:F5},{30},{31:F5},{32:F5},{33},{34},{35},{36},{37},{38}," +
                "{39:F7},{40},{41:F7},{42:F7},{43},{44:F7},{45:F7},{46:F7},{47:F5},{48:F5},{49:F5},{50:F5}," +
                "{51:F5},{52:F5},{53:F5},{54:F5},{55:F5},{56:F5},{57:F6},{58:F6},{59:F6},{60:F6}," +
                "{61:F5},{62:F5},{63:F5}\n",
                frame, previousTime, root.x, root.y, root.z, rotation.x, rotation.y, rotation.z, rotation.w,
                head.position.x, head.position.y, head.position.z,
                leftHand.position.x, leftHand.position.y, leftHand.position.z,
                rightHand.position.x, rightHand.position.y, rightHand.position.z,
                leftFoot.position.x, leftFoot.position.y, leftFoot.position.z,
                rightFoot.position.x, rightFoot.position.y, rightFoot.position.z, skinMin, skinMax,
                leftFootMin, rightFootMin, previousOffset, blendWeight, proxy.enabled ? 1 : 0,
                Quaternion.Angle(beforeProxySpine, spine.rotation), Vector3.Distance(beforeProxyHead, head.position),
                returnController == null ? 0 : controllerPlayable.GetCurrentAnimatorStateInfo(idleLayer).shortNameHash,
                returnController == null ? 0 : controllerPlayable.GetNextAnimatorStateInfo(idleLayer).shortNameHash,
                returnController != null && controllerPlayable.IsInTransition(idleLayer) ? 1 : 0,
                returnController == null ? 0 : controllerPlayable.GetCurrentAnimatorStateInfo(holdLayer).shortNameHash,
                returnController == null ? 0 : controllerPlayable.GetCurrentAnimatorStateInfo(movementLayer).shortNameHash,
                returnController == null ? 0 : controllerPlayable.GetCurrentAnimatorStateInfo(combatLayer).shortNameHash,
                sourcePlayable.GetTime(), leftNearCount, leftNearSum, leftNearMax,
                rightNearCount, rightNearSum, rightNearMax,
                nextClip == null ? 0d : nextPlayable.GetTime(), nextWeight, previousRootAlignment,
                stepLift, stepWeight,
                leftHip.position.x, leftHip.position.y, leftHip.position.z,
                leftKnee.position.x, leftKnee.position.y, leftKnee.position.z,
                leftFoot.rotation.x, leftFoot.rotation.y, leftFoot.rotation.z, leftFoot.rotation.w,
                anchorWeight, anchorPosition.x, anchorPosition.z);
            if (legEvidence != null)
                legEvidence.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1:F5},{2:F5},{3:F5},{4:F5},{5:F5},{6:F5},{7:F5},{8:F6},{9:F6},{10:F6},{11:F6}," +
                    "{12:F6},{13:F6},{14:F6},{15:F6},{16:F6},{17:F6},{18:F6},{19:F6}\n",
                    frame, previousTime, rightHip.position.x, rightHip.position.y, rightHip.position.z,
                    rightKnee.position.x, rightKnee.position.y, rightKnee.position.z,
                    rightFoot.rotation.x, rightFoot.rotation.y, rightFoot.rotation.z, rightFoot.rotation.w,
                    leftKnee.rotation.x, leftKnee.rotation.y, leftKnee.rotation.z, leftKnee.rotation.w,
                    rightKnee.rotation.x, rightKnee.rotation.y, rightKnee.rotation.z, rightKnee.rotation.w);
            if (aimShotEvidence != null)
                aimShotEvidence.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F5},{2:F7},{3:F5},{4:F5},{5:F7}\n",
                    frame, previousTime, sourcePlayable.GetTime(), aimWeight, shotWeight, shootPlayable.GetTime());
            if (kneelVariantEvidence != null)
            {
                if (selectedKneelVariant != actionKneelVariant)
                    throw new InvalidOperationException("The knee variation changed during its action.");
                kneelVariantEvidence.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F5},{2}\n",
                    frame, previousTime, actionKneelVariant);
            }
            if (exitEvidence != null)
            {
                AnimatorStateInfo movement = controllerPlayable.GetCurrentAnimatorStateInfo(movementLayer);
                AnimatorStateInfo nextMovement = controllerPlayable.GetNextAnimatorStateInfo(movementLayer);
                Vector3 position = playback.subject.position;
                Vector3 forward = playback.subject.forward;
                exitEvidence.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1:F5},{2:F5},{3:F5},{4},{5},{6},{7:F5},{8:F5}," +
                    "{9:F5},{10:F5},{11:F5},{12:F5},{13:F5},{14:F5},{15:F5},{16:F5}\n",
                    frame, previousTime, exitStarted ? MotionPilotInput.SignedSpeed(exitMovement) : 0f,
                    exitSpeed, movement.shortNameHash, nextMovement.shortNameHash,
                    controllerPlayable.IsInTransition(movementLayer) ? 1 : 0,
                    MovementClipWeight("HumanM@Walk01_Forward"), MovementClipWeight("HumanM@Run01_Forward"),
                    position.x, position.y, position.z, forward.x, forward.z,
                    suppressedRootDelta.x, suppressedRootDelta.y, suppressedRootDelta.z);
            }
            if (kneeRegionEvidence != null)
            {
                if (leftKneeRegionCount == 0 || rightKneeRegionCount == 0)
                    throw new InvalidOperationException("The knee screening regions contain no weighted vertices.");
                kneeRegionEvidence.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F5},{2},{3:F5},{4},{5:F5}\n",
                    frame, previousTime, leftKneeRegionCount, leftKneeRegionMin,
                    rightKneeRegionCount, rightKneeRegionMin);
            }
            if (collisionController != null) RecordCollisionEvidence(bodyMinimumZ, verticesPastWall);
            if (measureWeapon)
            {
                if (float.IsNaN(leftHandMin) || float.IsInfinity(leftHandMin) ||
                    float.IsNaN(rightHandMin) || float.IsInfinity(rightHandMin))
                    throw new InvalidOperationException("The recovery hand evidence is not finite.");
                handEvidence.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1:F5},{2:F5},{3:F5},{4},{5}\n",
                    frame, previousTime, leftHandMin, rightHandMin, leftHandNearCount, rightHandNearCount);
                RecordWeaponEvidence(skinMin);
            }
            if (meshSnapshotFrames != null && meshSnapshotFrames.Contains(frame))
                CaptureMeshSnapshot();
            if (exitStarted)
            {
                MotionPilotPlayback.PositionCamera(front, playback.subject, new Vector3(3f, 2f, -4f));
                MotionPilotPlayback.PositionCamera(side, playback.subject, new Vector3(-4.5f, 1.65f, 0f));
            }
            if (captureAll || frame % (frameRate / 2) == 0 || frame == groundOffsets.Length - 1)
            {
                Capture(front, Path.Combine(output, "front", frame.ToString("D4") + ".png"));
                Capture(side, Path.Combine(output, "side", frame.ToString("D4") + ".png"));
            }

            evaluated = false;
            frame++;
            if (frame == groundOffsets.Length)
            {
                if (causalGround)
                {
                    groundSampleTicks.Sort();
                    double scale = 1000d / System.Diagnostics.Stopwatch.Frequency;
                    double mean = groundSampleTicks.Average(value => (double)value) * scale;
                    int p95 = (int)Math.Ceiling(groundSampleTicks.Count * 0.95d) - 1;
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        "RECOVERY GROUND CPU: {0} samples, mean {1:F3} ms, p95 {2:F3} ms, max {3:F3} ms.",
                        groundSampleTicks.Count, mean, groundSampleTicks[p95] * scale,
                        groundSampleTicks[groundSampleTicks.Count - 1] * scale));
                }
                if (returnController != null)
                    Debug.LogFormat("RECOVERY CONTROLLER FINAL: idle {0} transition {1}, hold {2} transition {3}, movement {4} transition {5}, combat {6} transition {7}.",
                        controllerPlayable.GetCurrentAnimatorStateInfo(idleLayer).shortNameHash,
                        controllerPlayable.IsInTransition(idleLayer),
                        controllerPlayable.GetCurrentAnimatorStateInfo(holdLayer).shortNameHash,
                        controllerPlayable.IsInTransition(holdLayer),
                        controllerPlayable.GetCurrentAnimatorStateInfo(movementLayer).shortNameHash,
                        controllerPlayable.IsInTransition(movementLayer),
                        controllerPlayable.GetCurrentAnimatorStateInfo(combatLayer).shortNameHash,
                        controllerPlayable.IsInTransition(combatLayer));
                if (returnController != null &&
                    (!IsIdleState(controllerPlayable.GetCurrentAnimatorStateInfo(idleLayer).shortNameHash) ||
                     (controllerPlayable.IsInTransition(idleLayer) &&
                      !IsIdleState(controllerPlayable.GetNextAnimatorStateInfo(idleLayer).shortNameHash)) ||
                     controllerPlayable.GetCurrentAnimatorStateInfo(holdLayer).shortNameHash != Animator.StringToHash("Rifle") ||
                     controllerPlayable.GetCurrentAnimatorStateInfo(movementLayer).shortNameHash !=
                         Animator.StringToHash(exitMovement == MotionPilotMovement.Idle ? "None" : "LocomotionBlendAligned") ||
                     controllerPlayable.GetCurrentAnimatorStateInfo(combatLayer).shortNameHash != Animator.StringToHash("Lowered") ||
                     controllerPlayable.IsInTransition(holdLayer) || controllerPlayable.IsInTransition(movementLayer) ||
                     controllerPlayable.IsInTransition(combatLayer)))
                    throw new InvalidOperationException("The layered return controller did not settle into the requested states.");
                if (exitMovement != MotionPilotMovement.Idle &&
                    (!exitStarted || Mathf.Abs(exitSpeed - MotionPilotInput.SignedSpeed(exitMovement)) > 0.001f ||
                     MovementClipWeight(exitMovement == MotionPilotMovement.ForwardWalk ?
                         "HumanM@Walk01_Forward" : "HumanM@Run01_Forward") < 0.95f))
                    throw new InvalidOperationException("The requested locomotion exit did not reach its target clip.");
                File.WriteAllText(Path.Combine(output, "runtime-evidence.csv"), evidence.ToString());
                if (measureWeapon)
                {
                    File.WriteAllText(Path.Combine(output, "weapon-evidence.csv"), weaponEvidence.ToString());
                    File.WriteAllText(Path.Combine(output, "hand-evidence.csv"), handEvidence.ToString());
                }
                if (collisionController != null)
                    File.WriteAllText(Path.Combine(output, "collision-evidence.csv"), collisionEvidence.ToString());
                if (weaponCollisionEvidence != null)
                    File.WriteAllText(Path.Combine(output, "weapon-collision-evidence.csv"),
                        weaponCollisionEvidence.ToString());
                if (footGroundEvidence != null)
                    File.WriteAllText(Path.Combine(output, "foot-ground-evidence.csv"),
                        footGroundEvidence.ToString());
                if (agileFootEvidence != null)
                    File.WriteAllText(Path.Combine(output, "agile-foot-evidence.csv"),
                        agileFootEvidence.ToString());
                if (legEvidence != null)
                    File.WriteAllText(Path.Combine(output, "leg-evidence.csv"), legEvidence.ToString());
                if (aimShotEvidence != null)
                    File.WriteAllText(Path.Combine(output, "aim-shot-evidence.csv"), aimShotEvidence.ToString());
                if (kneeRegionEvidence != null)
                    File.WriteAllText(Path.Combine(output, "knee-region-evidence.csv"), kneeRegionEvidence.ToString());
                if (kneelVariantEvidence != null)
                    File.WriteAllText(Path.Combine(output, "kneel-variant-evidence.csv"), kneelVariantEvidence.ToString());
                if (exitEvidence != null)
                    File.WriteAllText(Path.Combine(output, "locomotion-exit-evidence.csv"), exitEvidence.ToString());
                Debug.LogFormat("RECOVERY RUNTIME COMPLETE: {0} frames; proxy enabled {1}.", frame, proxy.enabled);
                EditorApplication.Exit(0);
            }
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private Transform RequireBone(HumanBodyBones bone)
    {
        Transform value = animator.GetBoneTransform(bone);
        if (value == null)
            throw new InvalidOperationException("The runtime recovery target has no " + bone + " bone.");
        return value;
    }

    private void CaptureMeshSnapshot()
    {
        string directory = Path.Combine(output, "mesh-snapshots", "frame-" + frame.ToString("D4"));
        if (Directory.Exists(directory))
            throw new InvalidOperationException("The mesh snapshot directory already exists.");
        Directory.CreateDirectory(directory);
        var body = new StringBuilder();
        var headMesh = new StringBuilder();
        var left = new StringBuilder();
        var right = new StringBuilder();
        int bodyFaces = 0, headFaces = 0, leftFaces = 0, rightFaces = 0, vertexOffset = 0;
        for (int i = 0; i < skins.Length; i++)
        {
            Vector3[] vertices = meshes[i].vertices;
            int[] triangles = meshes[i].triangles;
            Matrix4x4 world = skins[i].transform.localToWorldMatrix;
            bool[] headVertices = WeightedBoneVertexMask(skins[i], head);
            AppendSnapshotMesh(body, vertices, triangles, world, null, vertexOffset, ref bodyFaces);
            AppendSnapshotMesh(headMesh, vertices, triangles, world, headVertices, vertexOffset, ref headFaces);
            AppendSnapshotMesh(left, vertices, triangles, world, leftHandVertices[i], vertexOffset, ref leftFaces);
            AppendSnapshotMesh(right, vertices, triangles, world, rightHandVertices[i], vertexOffset, ref rightFaces);
            vertexOffset += vertices.Length;
        }
        var weapon = new StringBuilder();
        int weaponFaces = 0;
        vertexOffset = 0;
        for (int i = 0; i < weaponRenderers.Length; i++)
        {
            MeshFilter filter = weaponRenderers[i].GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                throw new InvalidOperationException("Mesh snapshots require rigid rifle meshes.");
            var triangles = new List<int>();
            using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh))
            {
                for (int submesh = 0; submesh < data[0].subMeshCount; submesh++)
                {
                    var descriptor = data[0].GetSubMesh(submesh);
                    if (descriptor.topology != MeshTopology.Triangles || descriptor.indexCount % 3 != 0)
                        throw new InvalidOperationException("Mesh snapshots require triangular rifle meshes.");
                    using (var indices = new Unity.Collections.NativeArray<int>(
                        descriptor.indexCount, Unity.Collections.Allocator.Temp))
                    {
                        data[0].GetIndices(indices, submesh);
                        triangles.AddRange(indices.ToArray());
                    }
                }
            }
            AppendSnapshotMesh(weapon, weaponVertices[i], triangles.ToArray(),
                weaponTransforms[i].localToWorldMatrix, null, vertexOffset, ref weaponFaces);
            vertexOffset += weaponVertices[i].Length;
        }
        if (bodyFaces == 0 || headFaces == 0 || leftFaces == 0 || rightFaces == 0 || weaponFaces == 0)
            throw new InvalidOperationException("A mesh snapshot region contains no faces.");
        WriteSnapshot(Path.Combine(directory, "body-sample.obj"), body);
        WriteSnapshot(Path.Combine(directory, "head-sample.obj"), headMesh);
        WriteSnapshot(Path.Combine(directory, "left-sample.obj"), left);
        WriteSnapshot(Path.Combine(directory, "right-sample.obj"), right);
        WriteSnapshot(Path.Combine(directory, "rifle-sample.obj"), weapon);
        Debug.LogFormat("RECOVERY MESH SNAPSHOT: frame {0}, time {1:F5}.", frame, previousTime);
    }

    private static void AppendSnapshotMesh(StringBuilder output, Vector3[] vertices, int[] triangles,
        Matrix4x4 world, bool[] mask, int offset, ref int faces)
    {
        if (triangles.Length % 3 != 0 || (mask != null && mask.Length != vertices.Length))
            throw new InvalidOperationException("A mesh snapshot has invalid topology or weights.");
        foreach (Vector3 vertex in vertices)
        {
            Vector3 point = world.MultiplyPoint3x4(vertex);
            if (float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsNaN(point.z) ||
                float.IsInfinity(point.x) || float.IsInfinity(point.y) || float.IsInfinity(point.z))
                throw new InvalidOperationException("A mesh snapshot contains a non-finite vertex.");
            output.AppendFormat(CultureInfo.InvariantCulture, "v {0:F9} {1:F9} {2:F9}\n",
                point.x, point.y, point.z);
        }
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            if (a < 0 || b < 0 || c < 0 || a >= vertices.Length || b >= vertices.Length || c >= vertices.Length)
                throw new InvalidOperationException("A mesh snapshot contains an invalid triangle.");
            if (mask != null && (!mask[a] || !mask[b] || !mask[c])) continue;
            output.AppendFormat(CultureInfo.InvariantCulture, "f {0} {1} {2}\n",
                offset + a + 1, offset + b + 1, offset + c + 1);
            faces++;
        }
    }

    private static void WriteSnapshot(string path, StringBuilder data)
    {
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            writer.Write(data.ToString());
    }

    private float MovementClipWeight(string name)
    {
        return controllerPlayable.GetCurrentAnimatorClipInfo(movementLayer)
            .Where(item => item.clip != null && item.clip.name == name).Sum(item => item.weight);
    }

    private float CausalFootMinimum(bool[][] selected)
    {
        float minimum = float.PositiveInfinity;
        for (int index = 0; index < skins.Length; index++)
            for (int vertex = 0; vertex < causalVertices[index].Count; vertex++)
                if (selected[index][vertex])
                    minimum = Mathf.Min(minimum,
                        skins[index].transform.TransformPoint(causalVertices[index][vertex]).y);
        if (float.IsNaN(minimum) || float.IsInfinity(minimum))
            throw new InvalidOperationException("The experimental foot minimum is not finite.");
        return minimum;
    }

    private float CausalKneeMinimum(bool[][] selected, Transform knee)
    {
        float minimum = float.PositiveInfinity;
        for (int index = 0; index < skins.Length; index++)
        {
            for (int vertex = 0; vertex < causalVertices[index].Count; vertex++)
            {
                if (!selected[index][vertex]) continue;
                Vector3 world = skins[index].transform.TransformPoint(causalVertices[index][vertex]);
                if ((world - knee.position).sqrMagnitude <= 0.12f * 0.12f)
                    minimum = Mathf.Min(minimum, world.y);
            }
        }
        if (float.IsNaN(minimum) || float.IsInfinity(minimum))
            throw new InvalidOperationException("The experimental knee minimum is not finite.");
        return minimum;
    }

    private void InitializeWeaponEvidence()
    {
        weaponRenderers = rifle.GetComponentsInChildren<Renderer>(true)
            .Where(item => item.enabled && item.gameObject.activeInHierarchy).ToArray();
        if (weaponRenderers.Length == 0)
            throw new InvalidOperationException("The recovery weapon screen has no active rifle renderer.");
        weaponTransforms = new Transform[weaponRenderers.Length];
        weaponVertices = new Vector3[weaponRenderers.Length][];
        int count = 0;
        for (int index = 0; index < weaponRenderers.Length; index++)
        {
            Renderer renderer = weaponRenderers[index];
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (!(renderer is MeshRenderer) || filter == null || filter.sharedMesh == null ||
                !UnderAnimator(filter.transform))
                throw new InvalidOperationException("The recovery weapon screen requires rigid rifle meshes under the animator.");
            weaponTransforms[index] = filter.transform;
            using (Mesh.MeshDataArray meshData = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh))
            using (var vertices = new Unity.Collections.NativeArray<Vector3>(
                meshData[0].vertexCount, Unity.Collections.Allocator.Temp))
            {
                meshData[0].GetVertices(vertices);
                weaponVertices[index] = vertices.ToArray();
            }
            if (weaponVertices[index].Length == 0)
                throw new InvalidOperationException("The recovery weapon mesh has no readable vertices.");
            count += weaponVertices[index].Length;
        }
        weaponEvidence = new StringBuilder(
            "frame,time,weapon_min_y,weapon_vertices_below_ground,left_hand_nearest_vertex_m," +
            "right_hand_nearest_vertex_m,skin_min_y,ground_offset_y\n");
        Debug.LogFormat("RECOVERY WEAPON SCREEN: {0} rigid meshes, {1} vertices; grounding {2}.",
            weaponRenderers.Length, count, includeWeaponInGround);
    }

    private void InitializeCollisionEvidence()
    {
        collisionRoot = new GameObject("Recovery root collision probe");
        Vector3 position = animator.transform.position;
        collisionRoot.transform.position = new Vector3(position.x, 0f, position.z);
        collisionController = collisionRoot.AddComponent<CharacterController>();
        collisionController.height = 1.8f;
        collisionController.radius = 0.35f;
        collisionController.center = new Vector3(0f, 0.9f, 0f);
        collisionController.skinWidth = 0.02f;
        collisionController.stepOffset = 0f;
        collisionController.minMoveDistance = 0f;
        collisionWall = new GameObject("Recovery root collision wall");
        collisionWallCollider = collisionWall.AddComponent<BoxCollider>();
        collisionWallCollider.size = new Vector3(6f, 2f, 0.2f);
        collisionWallCollider.enabled = false;
        if (drawCollisionWall)
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
                throw new InvalidOperationException("The collision wall marker shader is missing.");
            collisionWallMaterial = new Material(shader) { color = new Color(1f, 0.12f, 0.08f) };
            var marker = new GameObject("Wall face marker");
            marker.transform.SetParent(collisionWall.transform, false);
            LineRenderer line = marker.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.widthMultiplier = 0.015f;
            line.sharedMaterial = collisionWallMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 14;
            for (int index = 0; index < 7; index++)
            {
                float x = -1.5f + index * 0.5f;
                float y = index % 2 == 0 ? -1f : 1f;
                line.SetPosition(index * 2, new Vector3(x, y, 0.101f));
                line.SetPosition(index * 2 + 1, new Vector3(x, -y, 0.101f));
            }
        }
        collisionEvidence = new StringBuilder(
            "frame,time,desired_dx,desired_dz,actual_dx,actual_dz,collision_flags," +
            "controller_x,controller_z,wall_face_z,body_min_z,body_vertices_past_wall\n");
        Physics.SyncTransforms();
    }

    private void RecordCollisionEvidence(float bodyMinimumZ, int verticesPastWall)
    {
        if (float.IsNaN(bodyMinimumZ) || float.IsInfinity(bodyMinimumZ))
            throw new InvalidOperationException("The recovery body extent is not finite.");
        if (!collisionWallReady)
        {
            collisionWallFace = bodyMinimumZ - 0.05f;
            Vector3 position = collisionController.transform.position;
            if (position.z - collisionController.radius <= collisionWallFace)
                throw new InvalidOperationException("The collision wall overlaps the starting root capsule.");
            collisionWall.transform.position = new Vector3(position.x, 1f, collisionWallFace - 0.1f);
            collisionWallCollider.enabled = collisionMode == "wall";
            Physics.SyncTransforms();
            collisionWallReady = true;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "RECOVERY ROOT COLLISION: {0}, wall face {1:F5}, radius {2:F2}.",
                collisionMode, collisionWallFace, collisionController.radius));
        }
        Vector3 root = collisionController.transform.position;
        collisionEvidence.AppendFormat(CultureInfo.InvariantCulture,
            "{0},{1:F5},{2:F6},{3:F6},{4:F6},{5:F6},{6},{7:F5},{8:F5},{9:F5},{10:F5},{11}\n",
            frame, previousTime, desiredRootDelta.x, desiredRootDelta.z, actualRootDelta.x,
            actualRootDelta.z, (int)rootCollisionFlags, root.x, root.z, collisionWallFace,
            bodyMinimumZ, verticesPastWall);
    }

    private float WeaponMinimum()
    {
        float minimum = float.PositiveInfinity;
        for (int index = 0; index < weaponVertices.Length; index++)
            foreach (Vector3 vertex in weaponVertices[index])
                minimum = Mathf.Min(minimum, weaponTransforms[index].TransformPoint(vertex).y);
        if (float.IsNaN(minimum) || float.IsInfinity(minimum))
            throw new InvalidOperationException("The recovery weapon minimum is not finite.");
        return minimum;
    }

    private void RecordWeaponEvidence(float skinMin)
    {
        float minimum = float.PositiveInfinity;
        float leftDistanceSquared = float.PositiveInfinity;
        float rightDistanceSquared = float.PositiveInfinity;
        float minimumZ = float.PositiveInfinity;
        float crossingDepth = 0f;
        int belowGround = 0;
        int verticesPastWall = 0;
        for (int index = 0; index < weaponVertices.Length; index++)
        {
            if (!weaponRenderers[index].enabled || !weaponRenderers[index].gameObject.activeInHierarchy)
                throw new InvalidOperationException("A recovery weapon renderer became inactive.");
            foreach (Vector3 vertex in weaponVertices[index])
            {
                Vector3 world = weaponTransforms[index].TransformPoint(vertex);
                minimum = Mathf.Min(minimum, world.y);
                if (world.y < 0f) belowGround++;
                if (weaponCollisionEvidence != null)
                {
                    minimumZ = Mathf.Min(minimumZ, world.z);
                    float depth = WallCrossingDepth(world);
                    if (depth > 0f)
                    {
                        verticesPastWall++;
                        crossingDepth = Mathf.Max(crossingDepth, depth);
                    }
                }
                leftDistanceSquared = Mathf.Min(leftDistanceSquared, (world - leftHand.position).sqrMagnitude);
                rightDistanceSquared = Mathf.Min(rightDistanceSquared, (world - rightHand.position).sqrMagnitude);
            }
        }
        if (float.IsNaN(minimum) || float.IsInfinity(minimum) ||
            float.IsNaN(leftDistanceSquared) || float.IsInfinity(leftDistanceSquared) ||
            float.IsNaN(rightDistanceSquared) || float.IsInfinity(rightDistanceSquared))
            throw new InvalidOperationException("The recovery weapon evidence is not finite.");
        weaponEvidence.AppendFormat(CultureInfo.InvariantCulture,
            "{0},{1:F5},{2:F5},{3},{4:F5},{5:F5},{6:F5},{7:F5}\n",
            frame, previousTime, minimum, belowGround, Mathf.Sqrt(leftDistanceSquared),
            Mathf.Sqrt(rightDistanceSquared), skinMin, previousOffset);
        if (weaponCollisionEvidence != null)
        {
            if (!collisionWallReady || float.IsNaN(minimumZ) || float.IsInfinity(minimumZ))
                throw new InvalidOperationException("The recovery weapon wall evidence is invalid.");
            weaponCollisionEvidence.AppendFormat(CultureInfo.InvariantCulture,
                "{0},{1:F5},{2:F5},{3:F5},{4},{5:F5}\n",
                frame, previousTime, collisionWallFace, minimumZ, verticesPastWall, crossingDepth);
        }
    }

    private float WallCrossingDepth(Vector3 point)
    {
        return point.z < collisionWallFace &&
            Mathf.Abs(point.x - collisionWall.transform.position.x) < 3f &&
            point.y >= 0f && point.y <= 2f ? collisionWallFace - point.z : 0f;
    }

    private bool UnderAnimator(Transform value)
    {
        return value == animator.transform || value.IsChildOf(animator.transform);
    }

    public static int SampleCount(float duration, int rate)
    {
        if (float.IsNaN(duration) || float.IsInfinity(duration) || duration <= EndMargin || rate <= 0)
            throw new InvalidOperationException("The screening sample duration or rate is invalid.");
        return Mathf.CeilToInt((duration - EndMargin) * rate) + 1;
    }

    private void CalibratePairAlignment()
    {
        Vector3 rootPosition = animator.transform.position;
        Quaternion rootRotation = animator.transform.rotation;
        pairAlignmentRotation = rootRotation;
        if (pairEntry)
        {
            mixer.SetInputWeight(0, 1f);
            mixer.SetInputWeight(1, 0f);
        }
        sourcePlayable.SetTime(sourceEnd - EndMargin);
        sourcePlayable.SetSpeed(0d);
        sourceMixer.SetInputWeight(0, 1f);
        sourceMixer.SetInputWeight(1, 0f);
        graph.Evaluate(0f);
        Vector3 sourceLeft = leftFoot.position;
        Vector3 sourceRight = rightFoot.position;
        sourceMixer.SetInputWeight(0, 0f);
        sourceMixer.SetInputWeight(1, 1f);
        graph.Evaluate(0f);
        Vector3 nextLeft = leftFoot.position;
        Vector3 nextRight = rightFoot.position;
        Vector3 worldOffset = ((sourceLeft - nextLeft) + (sourceRight - nextRight)) * 0.5f;
        worldOffset.y = 0f;
        Debug.LogFormat("RECOVERY PAIR ALIGNMENT SAMPLE: translation {0:F5} m, root delta {1:F5} m, rotation {2:F5} degrees.",
            worldOffset.magnitude, Vector3.Distance(animator.transform.position, rootPosition),
            Quaternion.Angle(animator.transform.rotation, rootRotation));
        if (worldOffset.magnitude > 0.5f ||
            Vector3.Distance(animator.transform.position, rootPosition) > 0.00001f ||
            Quaternion.Angle(animator.transform.rotation, rootRotation) > 0.001f)
            throw new InvalidOperationException("The paired pose alignment is outside its fixture bounds.");
        pairAlignmentPlayable.SetJobData(new PairAlignmentJob { worldOffset = worldOffset });
        graph.Evaluate(0f);
        Debug.LogFormat("RECOVERY PAIR ALIGNMENT RESULT: expected {0}, left {1}, right {2}.",
            worldOffset.ToString("F5"), (leftFoot.position - nextLeft).ToString("F5"),
            (rightFoot.position - nextRight).ToString("F5"));
        if (Vector3.Distance(leftFoot.position, nextLeft + worldOffset) > 0.001f ||
            Vector3.Distance(rightFoot.position, nextRight + worldOffset) > 0.001f ||
            Vector3.Distance(animator.transform.position, rootPosition) > 0.00001f)
            throw new InvalidOperationException("The paired pose alignment did not translate both feet as expected.");
        Debug.LogFormat("RECOVERY PAIR ALIGNMENT: world X {0:F5}, Z {1:F5}; translation {2:F5} m.",
            worldOffset.x, worldOffset.z, worldOffset.magnitude);
        sourceMixer.SetInputWeight(0, 1f);
        sourceMixer.SetInputWeight(1, 0f);
        sourcePlayable.SetTime(sourceStart);
        nextPlayable.SetTime(ShallowPairOutStart);
        if (pairEntry)
        {
            mixer.SetInputWeight(0, 0f);
            mixer.SetInputWeight(1, 1f);
        }
        graph.Evaluate(0f);
        if (Vector3.Distance(animator.transform.position, rootPosition) > 0.00001f ||
            Quaternion.Angle(animator.transform.rotation, rootRotation) > 0.001f)
            throw new InvalidOperationException("The paired pose alignment moved the root during setup.");
    }

    private struct PairAlignmentJob : IAnimationJob
    {
        public Vector3 worldOffset;

        public void ProcessAnimation(AnimationStream stream)
        {
            if (!stream.isHumanStream) return;
            AnimationHumanStream human = stream.AsHuman();
            human.bodyPosition += worldOffset;
        }

        public void ProcessRootMotion(AnimationStream stream) { }
    }

    private struct StepLiftJob : IAnimationJob
    {
        public float lift;
        public float weight;
        public float anchorWeight;
        public Vector3 anchor;
        public int captureAnchor;
        public int anchorCaptured;

        public void ProcessRootMotion(AnimationStream stream) { }

        public void ProcessAnimation(AnimationStream stream)
        {
            AnimationHumanStream human = stream.AsHuman();
            Vector3 position = human.GetGoalPositionFromPose(AvatarIKGoal.LeftFoot);
            if (captureAnchor == 1)
            {
                anchor = position;
                anchorCaptured = 1;
            }
            if (weight <= 0f) return;
            position.x = Mathf.Lerp(position.x, anchor.x, anchorWeight);
            position.z = Mathf.Lerp(position.z, anchor.z, anchorWeight);
            Quaternion rotation = human.GetGoalRotationFromPose(AvatarIKGoal.LeftFoot);
            human.SetGoalPosition(AvatarIKGoal.LeftFoot, position + Vector3.up * lift);
            human.SetGoalRotation(AvatarIKGoal.LeftFoot, rotation);
            human.SetGoalWeightPosition(AvatarIKGoal.LeftFoot, weight);
            human.SetGoalWeightRotation(AvatarIKGoal.LeftFoot, weight);
            human.SolveIK();
        }
    }

    private struct FootGroundJob : IAnimationJob
    {
        public float down;
        public float rightDown;
        public float weight;
        public int useAnchor;
        public int captureAnchor;
        public int anchorCaptured;
        public Vector3 anchor;
        public int useRotationAnchor;
        public Quaternion anchorRotation;
        public int useRightAnchor;
        public int captureRightAnchor;
        public int rightAnchorCaptured;
        public Vector3 rightAnchor;
        public Quaternion rightAnchorRotation;

        public void ProcessRootMotion(AnimationStream stream) { }

        public void ProcessAnimation(AnimationStream stream)
        {
            if (weight <= 0f) return;
            AnimationHumanStream human = stream.AsHuman();
            Vector3 position = human.GetGoalPositionFromPose(AvatarIKGoal.LeftFoot);
            Quaternion rotation = human.GetGoalRotationFromPose(AvatarIKGoal.LeftFoot);
            if (captureAnchor == 1)
            {
                anchor = position;
                anchorRotation = rotation;
                anchorCaptured = 1;
            }

            if (useAnchor == 1)
            {
                position.x = anchor.x;
                position.z = anchor.z;
            }
            if (down <= 0f && useAnchor == 0) return;
            if (useRotationAnchor == 1) rotation = anchorRotation;
            human.SetGoalPosition(AvatarIKGoal.LeftFoot, position + Vector3.down * down);
            human.SetGoalRotation(AvatarIKGoal.LeftFoot, rotation);
            human.SetGoalWeightPosition(AvatarIKGoal.LeftFoot, weight);
            human.SetGoalWeightRotation(AvatarIKGoal.LeftFoot, weight);
            if (useRightAnchor == 1)
            {
                Vector3 rightPosition = human.GetGoalPositionFromPose(AvatarIKGoal.RightFoot);
                Quaternion rightRotation = human.GetGoalRotationFromPose(AvatarIKGoal.RightFoot);
                if (captureRightAnchor == 1)
                {
                    rightAnchor = rightPosition;
                    rightAnchorRotation = rightRotation;
                    rightAnchorCaptured = 1;
                }
                rightPosition.x = rightAnchor.x;
                rightPosition.z = rightAnchor.z;
                rightPosition.y -= rightDown;
                if (useRotationAnchor == 1) rightRotation = rightAnchorRotation;
                human.SetGoalPosition(AvatarIKGoal.RightFoot, rightPosition);
                human.SetGoalRotation(AvatarIKGoal.RightFoot, rightRotation);
                human.SetGoalWeightPosition(AvatarIKGoal.RightFoot, weight);
                human.SetGoalWeightRotation(AvatarIKGoal.RightFoot, weight);
            }
            human.SolveIK();
        }
    }

    private struct AgileFootLiftJob : IAnimationJob
    {
        public float leftLift;
        public float rightLift;
        public float leftWeight;
        public float rightWeight;
        public float bodyLower;

        public void ProcessRootMotion(AnimationStream stream) { }

        public void ProcessAnimation(AnimationStream stream)
        {
            if (leftWeight <= 0f && rightWeight <= 0f) return;
            AnimationHumanStream human = stream.AsHuman();
            Vector3 leftPosition = human.GetGoalPositionFromPose(AvatarIKGoal.LeftFoot);
            Vector3 rightPosition = human.GetGoalPositionFromPose(AvatarIKGoal.RightFoot);
            Quaternion leftRotation = human.GetGoalRotationFromPose(AvatarIKGoal.LeftFoot);
            Quaternion rightRotation = human.GetGoalRotationFromPose(AvatarIKGoal.RightFoot);
            human.bodyPosition -= Vector3.up * bodyLower;
            human.SetGoalWeightPosition(AvatarIKGoal.LeftFoot, leftWeight);
            human.SetGoalWeightRotation(AvatarIKGoal.LeftFoot, leftWeight);
            human.SetGoalWeightPosition(AvatarIKGoal.RightFoot, rightWeight);
            human.SetGoalWeightRotation(AvatarIKGoal.RightFoot, rightWeight);
            if (leftWeight > 0f)
            {
                AvatarIKGoal goal = AvatarIKGoal.LeftFoot;
                human.SetGoalPosition(goal, leftPosition + Vector3.up * leftLift);
                human.SetGoalRotation(goal, leftRotation);
            }
            if (rightWeight > 0f)
            {
                AvatarIKGoal goal = AvatarIKGoal.RightFoot;
                human.SetGoalPosition(goal, rightPosition + Vector3.up * rightLift);
                human.SetGoalRotation(goal, rightRotation);
            }
            human.SolveIK();
        }
    }

    private void SetControllerStates()
    {
        controllerPlayable.Play(stableIdle ? "Idles.Idle" : "Idles.Military Idle", idleLayer, 0f);
        controllerPlayable.Play("Movement.None", movementLayer, 0f);
        controllerPlayable.Play("Weapon Hold Arms.Rifle", holdLayer, 0f);
        controllerPlayable.Play("Motion Pilot Combat.Lowered", combatLayer, 0f);
    }

    private static bool IsIdleState(int hash)
    {
        return hash == Animator.StringToHash("Idle") || hash == Animator.StringToHash("Military Idle") ||
            hash == Animator.StringToHash("Idle - Military Idle") ||
            hash == Animator.StringToHash("Military Idle - Idle");
    }

    public static bool[] WeightedBoneVertexMask(SkinnedMeshRenderer renderer, Transform root)
    {
        Mesh mesh = renderer.sharedMesh;
        if (mesh == null)
            throw new InvalidOperationException("The runtime recovery mesh is missing.");
        BoneWeight[] weights = mesh.boneWeights;
        Transform[] bones = renderer.bones;
        if (weights.Length != mesh.vertexCount)
            throw new InvalidOperationException("The runtime recovery mesh has incomplete bone weights.");
        bool[] selectedBones = bones.Select(bone => bone != null && (bone == root || bone.IsChildOf(root))).ToArray();
        bool[] result = new bool[weights.Length];
        for (int index = 0; index < weights.Length; index++)
        {
            BoneWeight weight = weights[index];
            float amount =
                (selectedBones[weight.boneIndex0] ? weight.weight0 : 0f) +
                (selectedBones[weight.boneIndex1] ? weight.weight1 : 0f) +
                (selectedBones[weight.boneIndex2] ? weight.weight2 : 0f) +
                (selectedBones[weight.boneIndex3] ? weight.weight3 : 0f);
            result[index] = amount >= 0.5f;
        }
        return result;
    }

    private void Capture(Camera camera, string path)
    {
        RenderTexture previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
            pixels.Apply(false, false);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
        }
    }

    private void Fail(Exception exception)
    {
        failed = true;
        Debug.LogException(exception);
        EditorApplication.Exit(1);
    }

    private void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        if (collisionRoot != null) Destroy(collisionRoot);
        if (collisionWall != null) Destroy(collisionWall);
        if (collisionWallMaterial != null) Destroy(collisionWallMaterial);
        if (visuals != null)
            foreach (GameObject visual in visuals)
                if (visual != null) Destroy(visual);
        if (meshes != null)
            foreach (Mesh mesh in meshes)
                if (mesh != null) Destroy(mesh);
        if (target != null) target.Release();
        if (target != null) Destroy(target);
        if (pixels != null) Destroy(pixels);
    }
}
#endif
