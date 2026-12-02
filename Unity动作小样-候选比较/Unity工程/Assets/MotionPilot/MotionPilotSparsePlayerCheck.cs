using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

[DefaultExecutionOrder(1000)]
public sealed class MotionPilotSparsePlayerCheck : MonoBehaviour
{
    [Serializable]
    public struct VertexSample
    {
        public Vector3 position;
        public BoneWeight weights;
    }

    public MotionPilotKneelAction action;
    public bool expectGrounding;
    public SkinnedMeshRenderer skin;
    public Mesh expectedMesh;
    public Transform[] expectedBones;
    public Matrix4x4[] bindPoses;
    public VertexSample[] original;
    public VertexSample[] agile;

    private Mesh baked;
    private string output;
    private StringBuilder evidence;
    private int variant;
    private int frames;
    private int frameLimit;
    private int combatLayer;
    private int shotEntries;
    private bool started;
    private bool shooting;
    private bool useDiagnosticIk;
    private bool testInterruption;
    private bool interrupted;
    private bool groundingInterrupted;
    private int pass;
    private int cooldownFrames;
    private int rate;
    private MotionPilotKneelGrounding grounding;
    private KevinIglesias.SpineProxy spineProxy;
    private bool spineProxyStart;
    private Vector3 rigStart;
    private Vector3 rootStart;
    private Vector3 frontStart;
    private Vector3 sideStart;
    private readonly float[] maximumError = new float[2];
    private readonly float[] maximumSingleError = new float[2];
    private FieldInfo randomField;
    private FieldInfo elapsedField;
    private FieldInfo shotTimeField;
    private string captureDirectory;
    private RenderTexture captureTarget;
    private Texture2D capturePixels;

    private void Start()
    {
        try
        {
            output = Environment.GetEnvironmentVariable("MOTION_SPARSE_PLAYER_EVIDENCE");
            if (string.IsNullOrEmpty(output) || File.Exists(output))
                throw new InvalidOperationException("Set MOTION_SPARSE_PLAYER_EVIDENCE to a new file.");
            if (action == null || skin == null || expectedMesh == null ||
                skin.sharedMesh != expectedMesh || expectedMesh.isReadable)
                throw new InvalidOperationException("The expected unreadable body mesh is missing.");
            Transform[] bones = skin.bones;
            if (expectedBones == null || bindPoses == null || bones.Length != expectedBones.Length ||
                bones.Length != bindPoses.Length || original == null || original.Length == 0 ||
                agile == null || agile.Length == 0)
                throw new InvalidOperationException("The serialized skinning data is incomplete.");
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] == null || bones[i] != expectedBones[i])
                    throw new InvalidOperationException("The player skeleton does not match the recorded mesh.");
            for (int i = 0; i < expectedMesh.blendShapeCount; i++)
                if (Mathf.Abs(skin.GetBlendShapeWeight(i)) > 0.0001f)
                    throw new InvalidOperationException("The diagnostic does not support active blend shapes.");

            randomField = typeof(MotionPilotKneelAction).GetField("random",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (randomField == null)
                throw new InvalidOperationException("The diagnostic variant selector is missing.");
            elapsedField = typeof(MotionPilotKneelAction).GetField("elapsed",
                BindingFlags.Instance | BindingFlags.NonPublic);
            string ik = Environment.GetEnvironmentVariable("MOTION_SPARSE_PLAYER_IK");
            if ((!string.IsNullOrEmpty(ik) && ik != "0" && ik != "1") || elapsedField == null)
                throw new InvalidOperationException("The diagnostic IK settings are invalid.");
            useDiagnosticIk = ik == "1";
            grounding = action.animator.GetComponent<MotionPilotKneelGrounding>();
            if (expectGrounding && (useDiagnosticIk || grounding == null || !grounding.enabled ||
                grounding.action != action || grounding.rig == null || grounding.floor == null ||
                action.playback == null || action.playback.subject == null ||
                action.playback.frontCamera == null || action.playback.sideCamera == null))
                throw new InvalidOperationException("The saved playable grounding is not ready for the diagnostic.");
            string interruption = Environment.GetEnvironmentVariable("MOTION_SPARSE_PLAYER_INTERRUPT");
            if (!string.IsNullOrEmpty(interruption) && interruption != "0" && interruption != "1")
                throw new InvalidOperationException("The interruption diagnostic must be 0 or 1.");
            testInterruption = interruption == "1";
            if (testInterruption)
            {
                if (!expectGrounding)
                    throw new InvalidOperationException("Interruption checks require playable grounding.");
                KevinIglesias.SpineProxy[] proxies =
                    action.playback.subject.GetComponentsInChildren<KevinIglesias.SpineProxy>(true);
                if (proxies.Length != 1)
                    throw new InvalidOperationException("The interruption check requires one spine proxy.");
                spineProxy = proxies[0];
                shotTimeField = typeof(MotionPilotKneelAction).GetField("shotTime",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (shotTimeField == null || shotTimeField.FieldType != typeof(double))
                    throw new InvalidOperationException("The diagnostic shot schedule is missing.");
            }
            combatLayer = action.animator.GetLayerIndex("Motion Pilot Combat");
            if (combatLayer < 0)
                throw new InvalidOperationException("The diagnostic combat layer is missing.");
            string requestedRate = Environment.GetEnvironmentVariable("MOTION_SPARSE_PLAYER_RATE");
            rate = 30;
            if (!string.IsNullOrEmpty(requestedRate) &&
                (!int.TryParse(requestedRate, out rate) || rate < 15 || rate > 240))
                throw new InvalidOperationException("The diagnostic frame rate must be between 15 and 240.");
            string requestedCapture = Environment.GetEnvironmentVariable("MOTION_SPARSE_PLAYER_CAPTURE");
            if (!string.IsNullOrEmpty(requestedCapture))
            {
                if (!expectGrounding || testInterruption ||
                    SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                    throw new InvalidOperationException(
                        "Image capture requires graphics, playable grounding and no interruption checks.");
                captureDirectory = Path.GetFullPath(requestedCapture);
                if (Directory.Exists(captureDirectory) || File.Exists(captureDirectory))
                    throw new InvalidOperationException("The image capture directory must be new.");
                for (int i = 0; i < 2; i++)
                {
                    Directory.CreateDirectory(Path.Combine(captureDirectory, i.ToString(), "front"));
                    Directory.CreateDirectory(Path.Combine(captureDirectory, i.ToString(), "side"));
                }
                captureTarget = new RenderTexture(840, 720, 24);
                if (!captureTarget.Create())
                    throw new InvalidOperationException("Could not create the Player capture target.");
                capturePixels = new Texture2D(840, 720, TextureFormat.RGB24, false);
            }
            baked = new Mesh();
            action.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Application.runInBackground = true;
            Time.captureFramerate = rate;
            frameLimit = rate * 20;
            evidence = new StringBuilder("variant,frame,body_min_y,sparse_min_y,single_min_y,error," +
                "full_ticks,sparse_ticks,frequency");
            if (expectGrounding) evidence.Append(",raw_min_y,ground_offset");
            if (testInterruption) evidence.Append(",pass");
            if (captureDirectory != null) evidence.Append(",elapsed,shooting");
            evidence.Append('\n');
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void LateUpdate()
    {
        if (evidence == null) return;
        try
        {
            if (!started)
            {
                int seed = 0;
                while (seed < 1024 && new System.Random(seed).Next(2) != variant) seed++;
                if (seed == 1024)
                    throw new InvalidOperationException("Could not select the diagnostic variant.");
                randomField.SetValue(action, new System.Random(seed));
                if (testInterruption) spineProxyStart = spineProxy.enabled;
                if (!action.TryStartRandom() || action.SelectedVariant != variant)
                    throw new InvalidOperationException("Could not start the diagnostic kneel.");
                if (expectGrounding)
                {
                    rigStart = grounding.rig.localPosition;
                    rootStart = action.playback.subject.position;
                    frontStart = action.playback.frontCamera.transform.position;
                    sideStart = action.playback.sideCamera.transform.position;
                }
                started = true;
                frames = 0;
                shotEntries = 0;
                shooting = false;
                interrupted = false;
                groundingInterrupted = false;
                return;
            }

            AnimatorStateInfo current = action.animator.GetCurrentAnimatorStateInfo(combatLayer);
            AnimatorStateInfo next = action.animator.IsInTransition(combatLayer)
                ? action.animator.GetNextAnimatorStateInfo(combatLayer) : current;
            int shootingHash = Animator.StringToHash("Shooting");
            bool nowShooting = current.shortNameHash == shootingHash || next.shortNameHash == shootingHash;
            if (nowShooting && !shooting) shotEntries++;
            shooting = nowShooting;
            if (action.IsActive)
            {
                if (++frames > frameLimit)
                    throw new InvalidOperationException("The diagnostic kneel did not finish.");
                long fullStart = System.Diagnostics.Stopwatch.GetTimestamp();
                skin.BakeMesh(baked);
                Vector3[] vertices = baked.vertices;
                if (vertices.Length != expectedMesh.vertexCount)
                    throw new InvalidOperationException("The baked body vertex count changed.");
                float actual = float.PositiveInfinity;
                Matrix4x4 skinWorld = skin.transform.localToWorldMatrix;
                foreach (Vector3 vertex in vertices)
                    actual = Mathf.Min(actual, skinWorld.MultiplyPoint3x4(vertex).y);
                if (expectGrounding)
                {
                    if (!grounding.enabled || actual < grounding.floor.bounds.max.y + 0.0009f)
                        throw new InvalidOperationException("The playable grounding failed its body clearance.");
                    if (Vector3.Distance(action.playback.subject.position, rootStart) >= 0.0001f ||
                        Vector3.Distance(action.playback.frontCamera.transform.position, frontStart) >= 0.0001f ||
                        Vector3.Distance(action.playback.sideCamera.transform.position, sideStart) >= 0.0001f)
                        throw new InvalidOperationException("The playable grounding moved the root or a camera.");
                }
                long fullTicks = System.Diagnostics.Stopwatch.GetTimestamp() - fullStart;
                long sparseStart = System.Diagnostics.Stopwatch.GetTimestamp();
                VertexSample[] samples = variant == 0 ? original : agile;
                float sparse = float.PositiveInfinity;
                float single = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    float y = SkinVertex(samples[i]).y;
                    if (i == 0) single = y;
                    sparse = Mathf.Min(sparse, y);
                }
                long sparseTicks = System.Diagnostics.Stopwatch.GetTimestamp() - sparseStart;
                float error = sparse - actual;
                if (float.IsNaN(error) || float.IsInfinity(error) || error < -0.001f)
                    throw new InvalidOperationException("The sparse skinning result is invalid.");
                maximumError[variant] = Mathf.Max(maximumError[variant], error);
                maximumSingleError[variant] = Mathf.Max(maximumSingleError[variant], single - actual);
                evidence.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1},{2:F6},{3:F6},{4:F6},{5:F6},{6},{7},{8}",
                    variant, frames, actual, sparse, single, error,
                    fullTicks, sparseTicks, System.Diagnostics.Stopwatch.Frequency);
                if (expectGrounding)
                    evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F6},{1:F6}",
                        grounding.MinimumBeforeCorrection, grounding.AppliedOffset);
                if (testInterruption)
                    evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0}", pass);
                if (captureDirectory != null)
                {
                    evidence.AppendFormat(CultureInfo.InvariantCulture, ",{0:F6},{1}",
                        action.Elapsed, nowShooting);
                    CaptureFrame(action.playback.frontCamera, "front");
                    CaptureFrame(action.playback.sideCamera, "side");
                }
                evidence.Append('\n');
                bool interruptionDue = testInterruption &&
                    (((pass == 1 || pass == 2) && action.Elapsed >= 0.6f) ||
                    (pass == 3 && action.Elapsed >= (double)shotTimeField.GetValue(action) && nowShooting));
                if (interruptionDue)
                {
                    if (Mathf.Abs(grounding.AppliedOffset) <= 0.02f)
                        throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                            "Interruption did not exercise a rig offset: pass {0}, variant {1}, " +
                            "elapsed {2:F4}, offset {3:F6}.", pass, variant, action.Elapsed,
                            grounding.AppliedOffset));
                    if (pass == 2)
                    {
                        float shotTime = (float)(double)shotTimeField.GetValue(action);
                        action.Advance(shotTime - action.Elapsed + 0.01f);
                        if (!action.IsActive || !action.FirePending)
                            throw new InvalidOperationException("Could not queue the diagnostic shot.");
                    }
                    action.enabled = false;
                    if (action.IsActive || action.FirePending || spineProxy.enabled != spineProxyStart)
                        throw new InvalidOperationException("Interrupted action state was not cleaned up.");
                    interrupted = true;
                    cooldownFrames = Mathf.CeilToInt(rate * 0.5f);
                }
                if (testInterruption && pass == 4 && !groundingInterrupted && action.Elapsed >= 0.6f)
                {
                    if (Mathf.Abs(grounding.AppliedOffset) <= 0.02f)
                        throw new InvalidOperationException("Grounding interruption did not exercise an offset.");
                    grounding.enabled = false;
                    if (Vector3.Distance(grounding.rig.localPosition, rigStart) >= 0.0001f ||
                        Mathf.Abs(grounding.AppliedOffset) >= 0.0001f)
                        throw new InvalidOperationException("Disabling grounding did not restore the rig.");
                    grounding.enabled = true;
                    groundingInterrupted = true;
                }
                return;
            }

            if (frames == 0)
                throw new InvalidOperationException("The diagnostic kneel contained no active frames.");
            if (expectGrounding && Vector3.Distance(grounding.rig.localPosition, rigStart) >= 0.0001f)
                throw new InvalidOperationException("The playable grounding did not restore the rig.");
            if (testInterruption && pass == 4 && !groundingInterrupted)
                throw new InvalidOperationException("The grounding interruption was not exercised.");
            if (testInterruption && pass >= 1 && pass <= 3)
            {
                bool invalidShot = pass == 3 ? shotEntries != 1 : nowShooting || shotEntries != 0;
                if (!interrupted || action.FirePending || invalidShot || spineProxy.enabled != spineProxyStart)
                    throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                        "Invalid interrupted state: pass {0}, variant {1}, interrupted {2}, pending {3}, " +
                        "shooting {4}, shot entries {5}, proxy {6}, expected proxy {7}.",
                        pass, variant, interrupted, action.FirePending, nowShooting, shotEntries,
                        spineProxy.enabled, spineProxyStart));
                if (cooldownFrames-- > 0) return;
                if (pass == 3 && nowShooting)
                {
                    if (cooldownFrames < -rate * 3)
                        throw new InvalidOperationException("The interrupted shooting state did not finish.");
                    return;
                }
                action.enabled = true;
            }
            else if (shotEntries != 1)
                throw new InvalidOperationException("Expected one shooting state entry; observed " + shotEntries + ".");
            if (maximumError[variant] > 0.001f)
                throw new InvalidOperationException("The sparse support error exceeded one millimeter: " +
                    maximumError[variant]);
            if (maximumSingleError[variant] <= 0.001f)
                throw new InvalidOperationException("The single-vertex negative control did not fail.");
            variant++;
            started = false;
            if (variant < 2) return;
            if (testInterruption && pass < 4)
            {
                pass++;
                variant = 0;
                return;
            }
            File.WriteAllText(output, evidence.ToString());
            Debug.LogFormat("SPARSE PLAYER CHECK: unreadable mesh, both variants and one shot each, " +
                "maximum errors {0:F6}/{1:F6} m; single-vertex errors {2:F6}/{3:F6} m.",
                maximumError[0], maximumError[1], maximumSingleError[0], maximumSingleError[1]);
            if (testInterruption)
                Debug.Log("GROUNDED PLAYER INTERRUPTION CHECK: both variants interrupted before a shot, " +
                    "after a deliberately queued shot and during shooting, then restarted with grounding toggled.");
            Time.captureFramerate = 0;
            Application.Quit(0);
            evidence = null;
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!useDiagnosticIk || layerIndex != combatLayer) return;
        float time = (float)elapsedField.GetValue(action);
        float weight = action.IsActive && action.SelectedVariant == 1
            ? Mathf.SmoothStep(0f, 1f, (time - 0.45f) / 0.2f) *
                (1f - Mathf.SmoothStep(0f, 1f, (time - 1.8f) / 0.2f))
            : 0f;
        action.animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, weight);
        action.animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, weight);
        action.animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
        action.animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
        if (weight <= 0f) return;
        Vector3 left = action.animator.GetIKPosition(AvatarIKGoal.LeftFoot);
        Vector3 right = action.animator.GetIKPosition(AvatarIKGoal.RightFoot);
        action.animator.bodyPosition -= Vector3.up * (0.26f * weight);
        action.animator.SetIKPosition(AvatarIKGoal.LeftFoot, left - Vector3.up * 0.1f);
        action.animator.SetIKPosition(AvatarIKGoal.RightFoot, right);
    }

    private Vector3 SkinVertex(VertexSample sample)
    {
        BoneWeight weights = sample.weights;
        Vector3 result = Vector3.zero;
        result += Influence(sample.position, weights.boneIndex0, weights.weight0);
        result += Influence(sample.position, weights.boneIndex1, weights.weight1);
        result += Influence(sample.position, weights.boneIndex2, weights.weight2);
        result += Influence(sample.position, weights.boneIndex3, weights.weight3);
        return result;
    }

    private void CaptureFrame(Camera camera, string view)
    {
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        Rect previousRect = camera.rect;
        try
        {
            camera.targetTexture = captureTarget;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.Render();
            RenderTexture.active = captureTarget;
            capturePixels.ReadPixels(new Rect(0, 0, captureTarget.width, captureTarget.height), 0, 0);
            capturePixels.Apply();
            File.WriteAllBytes(Path.Combine(captureDirectory, variant.ToString(), view,
                frames.ToString("D4") + ".png"), capturePixels.EncodeToPNG());
        }
        finally
        {
            camera.rect = previousRect;
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
        }
    }

    private void OnDestroy()
    {
        if (captureTarget != null)
        {
            captureTarget.Release();
            Destroy(captureTarget);
        }
        if (capturePixels != null) Destroy(capturePixels);
        if (baked != null) Destroy(baked);
    }

    private Vector3 Influence(Vector3 position, int index, float weight)
    {
        if (weight <= 0f) return Vector3.zero;
        if (index < 0 || index >= expectedBones.Length || expectedBones[index] == null)
            throw new InvalidOperationException("A diagnostic vertex refers to a missing bone.");
        return (expectedBones[index].localToWorldMatrix * bindPoses[index])
            .MultiplyPoint3x4(position) * weight;
    }

    private void Fail(Exception exception)
    {
        enabled = false;
        Debug.LogException(exception);
        if (!string.IsNullOrEmpty(output) && !File.Exists(output))
            File.WriteAllText(output, "ERROR: " + exception);
        evidence = null;
        Time.captureFramerate = 0;
        Application.Quit(1);
    }
}
