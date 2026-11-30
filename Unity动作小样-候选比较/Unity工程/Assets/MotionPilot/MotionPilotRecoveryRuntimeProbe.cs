#if UNITY_EDITOR
using System;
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
    public string clipPath;
    public string output;
    public bool proxyEnabled;
    public bool captureAll;
    public int frameRate;
    public float sourceStart;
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
    private SkinnedMeshRenderer[] skins;
    private Mesh[] meshes;
    private GameObject[] visuals;
    private bool[][] leftFootVertices;
    private bool[][] rightFootVertices;
    private Vector3[][] previousVertices;
    private Camera front;
    private Camera side;
    private RenderTexture target;
    private Texture2D pixels;
    private PlayableGraph graph;
    private AnimationClipPlayable sourcePlayable;
    private AnimationClipPlayable nextPlayable;
    private AnimationClipPlayable idlePlayable;
    private AnimatorControllerPlayable controllerPlayable;
    private AnimationMixerPlayable sourceMixer;
    private AnimationMixerPlayable mixer;
    private AnimationScriptPlayable stepPlayable;
    private StringBuilder evidence;
    private int frame;
    private float previousTime;
    private float previousOffset;
    private float previousRootAlignment;
    private float blendWeight;
    private float nextWeight;
    private float sourceDuration;
    private float nextBlendStart;
    private float stepLift;
    private float stepWeight;
    private Quaternion beforeProxySpine;
    private Vector3 beforeProxyHead;
    private bool evaluated;
    private bool failed;
    private int idleLayer;
    private int movementLayer;
    private int holdLayer;
    private int combatLayer;

    private void Start()
    {
        try
        {
            if (clip == null || playback == null || proxy == null || proxy.enabled != proxyEnabled ||
                duration <= 0f || sourceStart < 0f || sourceStart >= clip.length ||
                (frameRate != 30 && frameRate != 60 && frameRate != 120 && frameRate != 240 && frameRate != 480) ||
                groundOffsets == null || groundOffsets.Length != Mathf.CeilToInt(duration * frameRate) + 1 ||
                (returnClip != null && returnController != null) ||
                (stableIdle && returnController == null) ||
                (stepHeight < 0f || stepHeight > 0.15f || (stepHeight > 0f && !stableIdle)) ||
                (nextClip != null &&
                 (reverseClip || nextSkip < 0f || nextSkip >= nextClip.length ||
                  nextBlendLead <= 0f || nextBlendDuration <= 0f ||
                  clip.length - sourceStart <= nextBlendLead ||
                  nextClip.length - nextSkip <= nextBlendDuration)) ||
                ((returnClip != null || returnController != null) &&
                 (returnBlendLead <= 0f || returnBlendDuration <= 0f)))
                throw new InvalidOperationException("The runtime recovery probe is not configured.");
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
            previousVertices = new Vector3[skins.Length][];
            int leftVertexCount = 0;
            int rightVertexCount = 0;
            for (int index = 0; index < skins.Length; index++)
            {
                SkinnedMeshRenderer skin = skins[index];
                leftFootVertices[index] = FootVertexMask(skin, leftFoot);
                rightFootVertices[index] = FootVertexMask(skin, rightFoot);
                previousVertices[index] = new Vector3[skin.sharedMesh.vertexCount];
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

            graph = PlayableGraph.Create("Runtime recovery proxy comparison");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            sourcePlayable = AnimationClipPlayable.Create(graph, clip);
            sourcePlayable.SetApplyFootIK(false);
            sourcePlayable.SetTime(reverseClip ? clip.length - 0.0001f : sourceStart);
            sourceDuration = clip.length - sourceStart;
            Playable recoveryPlayable = sourcePlayable;
            if (nextClip != null)
            {
                nextBlendStart = sourceDuration - nextBlendLead;
                sourceDuration = nextBlendStart + nextClip.length - nextSkip;
                nextPlayable = AnimationClipPlayable.Create(graph, nextClip);
                nextPlayable.SetApplyFootIK(false);
                nextPlayable.SetTime(nextClip.length - nextSkip - 0.0001f);
                nextPlayable.SetSpeed(0d);
                sourceMixer = AnimationMixerPlayable.Create(graph, 2);
                if (!graph.Connect(sourcePlayable, 0, sourceMixer, 0) ||
                    !graph.Connect(nextPlayable, 0, sourceMixer, 1))
                    throw new InvalidOperationException("Could not connect the recovery sequence clips.");
                sourceMixer.SetInputWeight(0, 1f);
                sourceMixer.SetInputWeight(1, 0f);
                recoveryPlayable = sourceMixer;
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
                    if (!graph.Connect(controllerPlayable, 0, mixer, 1))
                        throw new InvalidOperationException("Could not connect the pilot controller.");
                }
                if (!mixer.IsValid())
                    throw new InvalidOperationException("Could not connect the recovery and idle clips.");
                mixer.SetInputWeight(0, 1f);
                mixer.SetInputWeight(1, 0f);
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
                mixer.SetInputWeight(0, 1f);
                mixer.SetInputWeight(1, 0f);
                animator.transform.SetPositionAndRotation(rootPosition, rootRotation);
            }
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
                "left_foot_qx,left_foot_qy,left_foot_qz,left_foot_qw\n");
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
            float time = Mathf.Min(frame / (float)frameRate, duration - 0.0001f);
            float step = time - previousTime;
            animator.transform.position -= Vector3.up * (previousOffset + previousRootAlignment);
            if (nextClip != null)
            {
                nextWeight = Mathf.SmoothStep(0f, 1f, (time - nextBlendStart) / nextBlendDuration);
                sourceMixer.SetInputWeight(0, 1f - nextWeight);
                sourceMixer.SetInputWeight(1, nextWeight);
                if (step > 0f)
                {
                    float nextEnd = nextClip.length - nextSkip - 0.0001f;
                    float current = Mathf.Max(0f, nextEnd - Mathf.Max(0f, time - nextBlendStart));
                    float previous = Mathf.Max(0f, nextEnd - Mathf.Max(0f, previousTime - nextBlendStart));
                    nextPlayable.SetSpeed((current - previous) / step);
                }
            }
            if (returnClip != null || returnController != null)
            {
                float blendStart = sourceDuration - returnBlendLead;
                blendWeight = Mathf.SmoothStep(0f, 1f, (time - blendStart) / returnBlendDuration);
                mixer.SetInputWeight(0, 1f - blendWeight);
                mixer.SetInputWeight(1, blendWeight);
                if (stepHeight > 0f)
                {
                    float phase = Mathf.Clamp01((time - blendStart) / returnBlendDuration);
                    float arc = Mathf.Sin(Mathf.PI * phase);
                    stepLift = stepHeight * arc * arc;
                    stepWeight = Mathf.SmoothStep(0f, 1f, phase / 0.15f) *
                        Mathf.SmoothStep(0f, 1f, (1f - phase) / 0.15f);
                    stepPlayable.SetJobData(new StepLiftJob { lift = stepLift, weight = stepWeight });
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
                float sourceEnd = clip.length - 0.0001f;
                float current = reverseClip ?
                    Mathf.Max(sourceStart, sourceEnd - time) : Mathf.Min(sourceStart + time, sourceEnd);
                float previous = reverseClip ?
                    Mathf.Max(sourceStart, sourceEnd - previousTime) : Mathf.Min(sourceStart + previousTime, sourceEnd);
                sourcePlayable.SetSpeed((current - previous) / step);
            }
            graph.Evaluate(step);
            previousTime = time;
            previousOffset = groundOffsets[frame];
            previousRootAlignment = nextRootOffset * nextWeight;
            animator.transform.position += Vector3.up * (previousOffset + previousRootAlignment);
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
            float skinMin = float.PositiveInfinity;
            float skinMax = float.NegativeInfinity;
            float leftFootMin = float.PositiveInfinity;
            float rightFootMin = float.PositiveInfinity;
            int leftNearCount = 0;
            int rightNearCount = 0;
            float leftNearSum = 0f;
            float rightNearSum = 0f;
            float leftNearMax = 0f;
            float rightNearMax = 0f;
            for (int index = 0; index < skins.Length; index++)
            {
                skins[index].BakeMesh(meshes[index]);
                Vector3[] vertices = meshes[index].vertices;
                if (vertices.Length == 0 || vertices.Length != leftFootVertices[index].Length ||
                    vertices.Length != rightFootVertices[index].Length)
                    throw new InvalidOperationException("The runtime recovery skin pose did not bake correctly.");
                for (int vertex = 0; vertex < vertices.Length; vertex++)
                {
                    Vector3 world = skins[index].transform.TransformPoint(vertices[vertex]);
                    Vector3 previous = previousVertices[index][vertex];
                    float y = world.y;
                    skinMin = Mathf.Min(skinMin, y);
                    skinMax = Mathf.Max(skinMax, y);
                    if (leftFootVertices[index][vertex]) leftFootMin = Mathf.Min(leftFootMin, y);
                    if (rightFootVertices[index][vertex]) rightFootMin = Mathf.Min(rightFootMin, y);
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
                "{51:F5},{52:F5},{53:F5},{54:F5},{55:F5},{56:F5},{57:F6},{58:F6},{59:F6},{60:F6}\n",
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
                leftFoot.rotation.x, leftFoot.rotation.y, leftFoot.rotation.z, leftFoot.rotation.w);
            if (captureAll || frame % (frameRate / 2) == 0 || frame == groundOffsets.Length - 1)
            {
                Capture(front, Path.Combine(output, "front", frame.ToString("D4") + ".png"));
                Capture(side, Path.Combine(output, "side", frame.ToString("D4") + ".png"));
            }

            evaluated = false;
            frame++;
            if (frame == groundOffsets.Length)
            {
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
                     controllerPlayable.GetCurrentAnimatorStateInfo(movementLayer).shortNameHash != Animator.StringToHash("None") ||
                     controllerPlayable.GetCurrentAnimatorStateInfo(combatLayer).shortNameHash != Animator.StringToHash("Lowered") ||
                     controllerPlayable.IsInTransition(holdLayer) || controllerPlayable.IsInTransition(movementLayer) ||
                     controllerPlayable.IsInTransition(combatLayer)))
                    throw new InvalidOperationException("The layered return controller did not settle into the requested states.");
                File.WriteAllText(Path.Combine(output, "runtime-evidence.csv"), evidence.ToString());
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

    private struct StepLiftJob : IAnimationJob
    {
        public float lift;
        public float weight;

        public void ProcessRootMotion(AnimationStream stream) { }

        public void ProcessAnimation(AnimationStream stream)
        {
            if (weight <= 0f) return;
            AnimationHumanStream human = stream.AsHuman();
            Vector3 position = human.GetGoalPositionFromPose(AvatarIKGoal.LeftFoot);
            Quaternion rotation = human.GetGoalRotationFromPose(AvatarIKGoal.LeftFoot);
            human.SetGoalPosition(AvatarIKGoal.LeftFoot, position + Vector3.up * lift);
            human.SetGoalRotation(AvatarIKGoal.LeftFoot, rotation);
            human.SetGoalWeightPosition(AvatarIKGoal.LeftFoot, weight);
            human.SetGoalWeightRotation(AvatarIKGoal.LeftFoot, weight);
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

    public static bool[] FootVertexMask(SkinnedMeshRenderer renderer, Transform foot)
    {
        Mesh mesh = renderer.sharedMesh;
        if (mesh == null)
            throw new InvalidOperationException("The runtime recovery mesh is missing.");
        BoneWeight[] weights = mesh.boneWeights;
        Transform[] bones = renderer.bones;
        if (weights.Length != mesh.vertexCount)
            throw new InvalidOperationException("The runtime recovery mesh has incomplete bone weights.");
        bool[] footBones = bones.Select(bone => bone != null && (bone == foot || bone.IsChildOf(foot))).ToArray();
        bool[] result = new bool[weights.Length];
        for (int index = 0; index < weights.Length; index++)
        {
            BoneWeight weight = weights[index];
            float amount =
                (footBones[weight.boneIndex0] ? weight.weight0 : 0f) +
                (footBones[weight.boneIndex1] ? weight.weight1 : 0f) +
                (footBones[weight.boneIndex2] ? weight.weight2 : 0f) +
                (footBones[weight.boneIndex3] ? weight.weight3 : 0f);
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
