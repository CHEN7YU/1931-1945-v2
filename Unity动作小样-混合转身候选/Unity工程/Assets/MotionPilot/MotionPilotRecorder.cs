using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using KevinIglesias;
using UnityEngine;

[DefaultExecutionOrder(10000)]
public sealed class MotionPilotRecorder : MonoBehaviour
{
    public MotionPilotPlayback playback;
    public HumanSoldierController authorDemo;
    public Animator animator;
    public Transform rifle;
    public Camera frontCamera;
    public Camera sideCamera;

#if UNITY_EDITOR
    private const int OutputFrameRate = 30;
    private const int Width = 840;
    private const int Height = 720;
    private const int OutputFrameCount = 540;
    private int frameRate;
    private int outputInterval;
    private int captureFrameCount;
    private string output;
    private RenderTexture target;
    private Texture2D pixels;
    private StringBuilder evidence;
    private int movementLayer;
    private int holdLayer;
    private int warmup;
    private int frame;
    private bool sawForwardWalk;
    private bool sawForwardRun;
    private bool sawBackwardWalk;
    private bool sawBackwardRun;
    private bool sawStop;
    private bool sawTurn;
    private bool sawTurnLeft;
    private bool sawTurnRight;
    private float minimumX;
    private float maximumX;
    private float startingYaw;
    private float previousYaw;
    private Vector3 previousPosition;
    private Vector3 finalStopPosition;
    private bool recordedFinalStopPosition;
    private float finalStopDrift;
    private int inputForward;
    private int inputTurn;
    private bool inputRun;
    private Transform[] visibleBones;
    private Renderer[] rifleRenderers;
    private Transform leftFoot;
    private Transform rightFoot;
    private MotionPilotGroundProbe groundProbe;
    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private Transform chest;
    private Transform spineProxy;
    private int previousForward;
    private bool sawForwardToBackward;
    private bool sawMovingTurnForward;
    private bool sawMovingTurnBackward;

    private void Start()
    {
        output = Environment.GetEnvironmentVariable("MOTION_PILOT_OUTPUT");
        if (string.IsNullOrEmpty(output))
        {
            enabled = false;
            return;
        }

        try
        {
            string requestedFrameRate = Environment.GetEnvironmentVariable("MOTION_PILOT_FRAME_RATE");
            if (!int.TryParse(requestedFrameRate, out frameRate) ||
                (frameRate != 30 && frameRate != 60 && frameRate != 120))
                throw new InvalidOperationException("Set MOTION_PILOT_FRAME_RATE to 30, 60 or 120.");
            outputInterval = frameRate / OutputFrameRate;
            captureFrameCount = OutputFrameCount * outputInterval;
            if (playback == null || authorDemo == null || animator == null || rifle == null ||
                frontCamera == null || sideCamera == null)
                throw new InvalidOperationException("Motion pilot recorder references are missing.");
            movementLayer = animator.GetLayerIndex("Movement");
            holdLayer = animator.GetLayerIndex("Weapon Hold Arms");
            if (movementLayer < 0 || holdLayer < 0)
                throw new InvalidOperationException("The original controller is missing its movement or rifle-hold layer.");
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            SpineProxy proxy = playback.subject.GetComponentInChildren<SpineProxy>(true);
            if (leftUpperArm == null || rightUpperArm == null || chest == null || proxy == null)
                throw new InvalidOperationException("The torso-orientation probe is missing a humanoid bone or proxy.");
            spineProxy = proxy.transform;
            visibleBones = new[]
            {
                animator.GetBoneTransform(HumanBodyBones.Head),
                animator.GetBoneTransform(HumanBodyBones.LeftHand),
                animator.GetBoneTransform(HumanBodyBones.RightHand),
                leftFoot,
                rightFoot
            };
            if (visibleBones.Any(bone => bone == null))
                throw new InvalidOperationException("The humanoid avatar is missing a required head, hand or foot.");
            rifleRenderers = rifle.GetComponentsInChildren<Renderer>(true)
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).ToArray();
            if (rifleRenderers.Length == 0)
                throw new InvalidOperationException("The rifle has no enabled renderer.");
            groundProbe = new MotionPilotGroundProbe(animator, playback.subject);

            playback.enabled = false;
            Time.captureFramerate = frameRate;
            frontCamera.enabled = false;
            sideCamera.enabled = false;
            frontCamera.rect = new Rect(0f, 0f, 1f, 1f);
            sideCamera.rect = new Rect(0f, 0f, 1f, 1f);
            frontCamera.aspect = (float)Width / Height;
            sideCamera.aspect = (float)Width / Height;
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            if (!target.Create())
                throw new InvalidOperationException("Could not create the capture render texture.");
            pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            evidence = new StringBuilder(
                "frame,time,forward,turn,run,requested,movement_state,hold_state,clips,position_x,position_z,yaw,rifle_active," +
                "left_foot_x,left_foot_y,left_foot_z,right_foot_x,right_foot_y,right_foot_z," +
                "upper_arm_line_yaw_relative,upper_arm_span,chest_yaw_relative,proxy_yaw_relative\n");
            minimumX = playback.subject.position.x;
            maximumX = minimumX;
            startingYaw = playback.subject.eulerAngles.y;
            previousYaw = startingYaw;
            previousPosition = playback.subject.position;
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void SetInputForFrame(int inputFrame)
    {
        float time = inputFrame / (float)frameRate;
        inputForward = time >= 1f && time < 3f ? 1 :
            time >= 3f && time < 5f ? -1 :
            time >= 14f && time < 15.5f ? 1 : 0;
        inputTurn = time >= 1f && time < 2f ? 1 :
            time >= 3f && time < 4f ? -1 :
            time >= 5f && time < 6f ? 1 :
            time >= 6f && time < 7f ? -1 : 0;
        if (inputFrame >= 7 * frameRate && inputFrame < 9 * frameRate)
            inputTurn = ((inputFrame - 7 * frameRate) / (frameRate / 5)) % 2 == 0 ? 1 : -1;
        else if (inputFrame >= 9 * frameRate && inputFrame < 11 * frameRate)
            inputTurn = ((inputFrame - 9 * frameRate) / (frameRate / 10)) % 2 == 0 ? 1 : -1;
        else if (inputFrame >= 11 * frameRate && inputFrame < 13 * frameRate)
        {
            int segment = (inputFrame - 11 * frameRate) / (frameRate / 10);
            inputTurn = segment % 2 != 0 ? 0 : segment / 2 % 2 == 0 ? 1 : -1;
        }
        inputRun = time >= 2f && time < 3f || time >= 4f && time < 5f;
        playback.SetReviewInput(inputForward, inputTurn, inputRun);
    }

    private void LateUpdate()
    {
        try
        {
            if (warmup < frameRate)
            {
                warmup++;
                if (warmup == frameRate)
                {
                    SetInputForFrame(0);
                    playback.enabled = true;
                }
                return;
            }

            AnimatorStateInfo movement = animator.GetCurrentAnimatorStateInfo(movementLayer);
            AnimatorStateInfo hold = animator.GetCurrentAnimatorStateInfo(holdLayer);
            string clips = string.Join("+", animator.GetCurrentAnimatorClipInfo(movementLayer)
                .Select(info => info.clip.name.Replace(',', '_')).ToArray());
            Vector3 position = playback.subject.position;
            float signedDistance = Vector3.Dot(position - previousPosition, playback.subject.forward);
            previousPosition = position;
            if (Time.deltaTime <= 0f ||
                Mathf.Abs(signedDistance / Time.deltaTime - MotionPilotInput.SignedSpeed(playback.CurrentMovement)) > 0.02f)
                throw new InvalidOperationException("Unexpected movement speed at frame " + frame + ".");
            if (playback.CurrentMovement != MotionPilotInput.Movement(inputForward, inputTurn, inputRun))
                throw new InvalidOperationException("The selected movement does not match the test input at frame " + frame + ".");
            float yaw = playback.subject.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(previousYaw, yaw);
            if (inputForward != 0)
            {
                if (Mathf.Abs(yawDelta - inputTurn * 120f * Time.deltaTime) > 0.02f)
                    throw new InvalidOperationException("Unexpected moving turn at frame " + frame + ".");
            }
            else if (inputTurn == 0 && Mathf.Abs(yawDelta) > 0.02f)
            {
                throw new InvalidOperationException("The subject rotated without turn input at frame " + frame + ".");
            }
            previousYaw = yaw;
            sawForwardToBackward |= previousForward > 0 && inputForward < 0 && signedDistance < 0f;
            sawMovingTurnForward |= inputForward > 0 && inputTurn != 0 && signedDistance > 0f;
            sawMovingTurnBackward |= inputForward < 0 && inputTurn != 0 && signedDistance < 0f;
            previousForward = inputForward;
            sawForwardWalk |= playback.CurrentMovement == MotionPilotMovement.ForwardWalk &&
                movement.shortNameHash == Animator.StringToHash("Walk") &&
                clips.Contains("HumanM@Walk01_Forward") && signedDistance > 0f;
            sawForwardRun |= playback.CurrentMovement == MotionPilotMovement.ForwardRun &&
                movement.shortNameHash == Animator.StringToHash("Run") &&
                clips.Contains("HumanM@Run01_Forward") && signedDistance > 0f;
            sawBackwardWalk |= playback.CurrentMovement == MotionPilotMovement.BackwardWalk &&
                movement.shortNameHash == Animator.StringToHash("WalkBackward") &&
                clips.Contains("HumanM@Walk01_Backward") && signedDistance < 0f;
            sawBackwardRun |= playback.CurrentMovement == MotionPilotMovement.BackwardRun &&
                movement.shortNameHash == Animator.StringToHash("RunBackward") &&
                clips.Contains("HumanM@Run01_Backward") && signedDistance < 0f;
            sawStop |= frame > 17f * frameRate && playback.CurrentMovement == MotionPilotMovement.Idle &&
                movement.shortNameHash == Animator.StringToHash("None");
            sawTurn |= Mathf.Abs(Mathf.DeltaAngle(startingYaw, playback.subject.eulerAngles.y)) > 60f;
            sawTurnLeft |= playback.CurrentMovement == MotionPilotMovement.TurnLeft &&
                movement.shortNameHash == Animator.StringToHash("TurnLeft") &&
                clips.Contains("ProxyCorrectedTurnLeft");
            sawTurnRight |= playback.CurrentMovement == MotionPilotMovement.TurnRight &&
                movement.shortNameHash == Animator.StringToHash("TurnRight") &&
                clips.Contains("ProxyCorrectedTurnRight");
            minimumX = Mathf.Min(minimumX, position.x);
            maximumX = Mathf.Max(maximumX, position.x);
            if (frame > 15.6f * frameRate)
            {
                if (!recordedFinalStopPosition)
                {
                    finalStopPosition = position;
                    recordedFinalStopPosition = true;
                }
                finalStopDrift = Mathf.Max(finalStopDrift, Vector3.Distance(finalStopPosition, position));
            }
            if (!rifle.gameObject.activeInHierarchy)
                throw new InvalidOperationException("The original rifle became inactive during capture.");
            if (hold.shortNameHash != Animator.StringToHash("Rifle"))
                throw new InvalidOperationException("The rifle-hold state was lost at frame " + frame + ".");
            bool saveImage = frame % outputInterval == 0;
            string imageName = (frame / outputInterval).ToString("D4") + ".png";
            Capture(frontCamera, Path.Combine(output, "front", imageName), saveImage);
            Capture(sideCamera, Path.Combine(output, "side", imageName), saveImage);
            VerifyVisibility(frontCamera);
            VerifyVisibility(sideCamera);
            groundProbe.Sample(frame);

            Vector3 leftFootPosition = leftFoot.position;
            Vector3 rightFootPosition = rightFoot.position;
            Vector3 shoulderLine = rightUpperArm.position - leftUpperArm.position;
            shoulderLine.y = 0f;
            if (shoulderLine.sqrMagnitude < 0.0001f)
                throw new InvalidOperationException("The upper-arm line cannot determine torso orientation.");
            float shoulderYaw = Vector3.SignedAngle(playback.subject.right, shoulderLine, Vector3.up);
            float chestYaw = Mathf.DeltaAngle(playback.subject.eulerAngles.y, chest.eulerAngles.y);
            float proxyYaw = Mathf.DeltaAngle(playback.subject.eulerAngles.y, spineProxy.eulerAngles.y);
            evidence.AppendFormat(CultureInfo.InvariantCulture,
                "{0},{1:F3},{2},{3},{4},{5},{6},{7},{8},{9:F3},{10:F3},{11:F3},{12}," +
                "{13:F4},{14:F4},{15:F4},{16:F4},{17:F4},{18:F4},{19:F3},{20:F4},{21:F3},{22:F3}\n",
                frame, frame / (float)frameRate, inputForward, inputTurn, inputRun, playback.CurrentMovement,
                movement.shortNameHash, hold.shortNameHash, clips, position.x, position.z,
                playback.subject.eulerAngles.y, rifle.gameObject.activeInHierarchy,
                leftFootPosition.x, leftFootPosition.y, leftFootPosition.z,
                rightFootPosition.x, rightFootPosition.y, rightFootPosition.z, shoulderYaw,
                shoulderLine.magnitude, chestYaw, proxyYaw);
            frame++;

            if (frame == captureFrameCount)
            {
                File.WriteAllText(Path.Combine(output, "state-evidence.csv"), evidence.ToString());
                groundProbe.Save(output);
                if (!sawForwardWalk || !sawForwardRun || !sawBackwardWalk || !sawBackwardRun ||
                    !sawStop || !sawTurn || !sawTurnLeft || !sawTurnRight || maximumX - minimumX < 1f ||
                    !recordedFinalStopPosition || finalStopDrift > 0.001f || !sawForwardToBackward ||
                    !sawMovingTurnForward || !sawMovingTurnBackward)
                    throw new InvalidOperationException("Expected pilot behavior missing: forward walk=" + sawForwardWalk +
                        ", forward run=" + sawForwardRun + ", backward walk=" + sawBackwardWalk +
                        ", backward run=" + sawBackwardRun + ", stop=" + sawStop +
                        ", turn=" + sawTurn + ", left clip=" + sawTurnLeft + ", right clip=" + sawTurnRight +
                        ", lateral distance=" +
                        (maximumX - minimumX).ToString("F2", CultureInfo.InvariantCulture) + ", stop drift=" +
                        finalStopDrift.ToString("F4", CultureInfo.InvariantCulture) + ", reverse=" +
                        sawForwardToBackward + ", forward moving turn=" + sawMovingTurnForward +
                        ", backward moving turn=" + sawMovingTurnBackward);
                Debug.Log("MOTION PILOT: sampled " + frame + " frames at " + frameRate +
                    " Hz and captured " + OutputFrameCount + " images per view in Play Mode.");
                UnityEditor.EditorApplication.Exit(0);
            }
            else
            {
                SetInputForFrame(frame);
            }
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    private void VerifyVisibility(Camera camera)
    {
        foreach (Transform bone in visibleBones)
            VerifyPoint(camera, bone.position, bone.name);
        foreach (Renderer renderer in rifleRenderers)
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                throw new InvalidOperationException("A rifle renderer became inactive at frame " + frame + ".");
            Bounds bounds = renderer.bounds;
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            for (int z = 0; z < 2; z++)
                VerifyPoint(camera, new Vector3(
                    x == 0 ? bounds.min.x : bounds.max.x,
                    y == 0 ? bounds.min.y : bounds.max.y,
                    z == 0 ? bounds.min.z : bounds.max.z), renderer.name);
        }
    }

    private void VerifyPoint(Camera camera, Vector3 position, string subjectName)
    {
        Vector3 viewport = camera.WorldToViewportPoint(position);
        if (!(viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f))
            throw new InvalidOperationException(subjectName + " is outside " + camera.name + " at frame " + frame +
                ": viewport=" + viewport.ToString("F3") + ", world=" + position.ToString("F3") + ".");
    }

    private void Capture(Camera camera, string path, bool saveImage)
    {
        RenderTexture previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            if (saveImage)
            {
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
                pixels.Apply(false, false);
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
        }
    }

    private static void Fail(Exception exception)
    {
        Debug.LogException(exception);
        UnityEditor.EditorApplication.Exit(1);
    }

    private void OnDestroy()
    {
        Time.captureFramerate = 0;
        if (frontCamera != null)
        {
            frontCamera.targetTexture = null;
            frontCamera.ResetAspect();
        }
        if (sideCamera != null)
        {
            sideCamera.targetTexture = null;
            sideCamera.ResetAspect();
        }
        if (RenderTexture.active == target) RenderTexture.active = null;
        if (target != null)
        {
            target.Release();
            Destroy(target);
        }
        if (pixels != null) Destroy(pixels);
        if (groundProbe != null) groundProbe.Dispose();
    }
#endif
}
