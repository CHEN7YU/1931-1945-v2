using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Shanhe.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Shanhe.Editor
{
    [InitializeOnLoad]
    public static class NraSoldierReview
    {
        private const string ActiveKey = "Shanhe.RiflemanReview.Active";
        private const string OutputKey = "Shanhe.RiflemanReview.Output";
        private const string CycleKey = "Shanhe.RiflemanReview.Cycle";
        private const string BlendKey = "Shanhe.RiflemanReview.Blends";
        private const string PatrolKey = "Shanhe.RiflemanReview.Patrol";
        private const string TurnsKey = "Shanhe.RiflemanReview.Turns";
        private const string LocomotionKey = "Shanhe.RiflemanReview.Locomotion";
        private const string AimKey = "Shanhe.RiflemanReview.Aim";
        private const string AuthoredArmsKey = "Shanhe.RiflemanReview.AuthoredArms";
        private const string ControllerOverrideKey = "Shanhe.RiflemanReview.ControllerOverride";
        private const string ApplyRootMotionKey = "Shanhe.RiflemanReview.ApplyRootMotion";
        private const string LocomotionEvidenceKey = "Shanhe.RiflemanReview.LocomotionEvidence";
        private const string StraightKey = "Shanhe.RiflemanReview.Straight";
        private const int TurnFrames = 96;
        private const int StraightFramesPerGait = 120;
        private static readonly float[] CyclePhases = { 0, 0.5f, 0.75f };
        private static NraSoldierStudy study;
        private static int capture, readyFrame;
        private static double started;
        private static AsyncOperation loading;

        static NraSoldierReview()
        {
            if (SessionState.GetBool(ActiveKey, false))
            {
                started = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
            }
        }

        public static void Capture() => Begin(false);

        public static void CaptureCycle() => Begin(true);

        public static void CaptureBlends() => Begin(false, true);

        public static void CapturePatrol() => Begin(false, false, true);

        public static void CaptureTurns() => Begin(false, turns: true);

        public static void CaptureLocomotion() => Begin(false, patrol: true, locomotion: true);

        public static void CapturePalmStreetHeatLocomotion() =>
            Begin(false, patrol: true, locomotion: true,
                controllerOverridePath: NraPalmStreetHeatReview.CandidateControllerPath);

        public static void CapturePalmStreetHeatFullBodyBaseline() =>
            Begin(false, patrol: true, locomotion: true, applyRootMotion: false, locomotionEvidence: true);

        public static void CapturePalmStreetHeatFullBodyLocomotion() =>
            Begin(false, patrol: true, locomotion: true,
                controllerOverridePath: NraPalmStreetHeatReview.FullBodyCandidateControllerPath,
                applyRootMotion: false, locomotionEvidence: true);

        public static void CapturePalmStreetHeatFullBodyStraightBaseline() =>
            Begin(false, patrol: true, locomotion: true, applyRootMotion: false, locomotionEvidence: true, straight: true);

        public static void CapturePalmStreetHeatFullBodyStraightCandidate() =>
            Begin(false, patrol: true, locomotion: true,
                controllerOverridePath: NraPalmStreetHeatReview.FullBodyCandidateControllerPath,
                applyRootMotion: false, locomotionEvidence: true, straight: true);

        public static void CapturePalmStreetHeatSharedAvatarStraightCandidate() =>
            Begin(false, patrol: true, locomotion: true,
                controllerOverridePath: NraPalmStreetHeatReview.SharedAvatarCandidateControllerPath,
                applyRootMotion: false, locomotionEvidence: true, straight: true);

        public static void CaptureAuthoredLocomotion() =>
            Begin(false, patrol: true, locomotion: true, authoredArms: true);

        public static void CaptureAim() => Begin(false, aim: true);

        private static void Begin(bool cycle, bool blends = false, bool patrol = false, bool turns = false,
            bool locomotion = false, bool aim = false, bool authoredArms = false,
            string controllerOverridePath = null, bool applyRootMotion = true, bool locomotionEvidence = false,
            bool straight = false)
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Run the review capture in a separate batch editor, not an unsaved interactive scene.");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Review rendering needs a graphics device; omit -nographics.");
            string output = null;
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < arguments.Length; i++)
                if (arguments[i] == "-shanheReviewPath") output = arguments[i + 1];
            if (string.IsNullOrWhiteSpace(output))
                throw new ArgumentException("Supply -shanheReviewPath with a directory for the rendered review images.");
            Directory.CreateDirectory(output);
            SessionState.SetString(OutputKey, Path.GetFullPath(output));
            SessionState.SetBool(CycleKey, cycle);
            SessionState.SetBool(BlendKey, blends);
            SessionState.SetBool(PatrolKey, patrol);
            SessionState.SetBool(TurnsKey, turns);
            SessionState.SetBool(LocomotionKey, locomotion);
            SessionState.SetBool(AimKey, aim);
            SessionState.SetBool(AuthoredArmsKey, authoredArms);
            SessionState.SetString(ControllerOverrideKey, controllerOverridePath ?? "");
            SessionState.SetBool(ApplyRootMotionKey, applyRootMotion);
            SessionState.SetBool(LocomotionEvidenceKey, locomotionEvidence);
            SessionState.SetBool(StraightKey, straight);
            SessionState.SetBool(ActiveKey, true);
            capture = 0;
            study = null;
            loading = null;
            EditorSceneManager.OpenScene("Assets/Scenes/WarehouseSoldierStudy.unity");
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            try
            {
                bool patrol = SessionState.GetBool(PatrolKey, false);
                if (EditorApplication.timeSinceStartup - started > (patrol ? 360 : 180))
                    throw new TimeoutException($"The rifleman review did not finish: playing={EditorApplication.isPlaying}, frame={Time.frameCount}, study={study}.");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                Application.runInBackground = true;
                EditorApplication.QueuePlayerLoopUpdate();
                if (loading == null)
                {
                    if (Time.frameCount < 30) return;
                    loading = SceneManager.LoadSceneAsync("WarehouseSoldierStudy");
                    if (loading == null) throw new InvalidOperationException("The review scene could not be loaded.");
                    return;
                }
                if (!loading.isDone) return;
                if (study == null)
                {
                    study = UnityEngine.Object.FindFirstObjectByType<NraSoldierStudy>();
                    if (study == null) throw new InvalidOperationException("The loaded review scene has no rifleman study.");
                    var street = study.GetComponent<WarehouseStreetStudy>();
                    if (street.FatalError != null) throw new InvalidOperationException(street.FatalError);
                    if (!study.IsReady) { study = null; return; }
                    study.enabled = false;
                    street.enabled = false;
                    if (SessionState.GetBool(AuthoredArmsKey, false))
                    {
                        study.Soldier.Animator.applyRootMotion = false;
                        study.Soldier.SetProceduralHandPoseEnabledForReview(false);
                    }
                    string controllerOverridePath = SessionState.GetString(ControllerOverrideKey, "");
                    if (!string.IsNullOrEmpty(controllerOverridePath))
                    {
                        RuntimeAnimatorController controller =
                            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerOverridePath);
                        if (controller == null)
                            throw new InvalidOperationException("The review controller is missing: " + controllerOverridePath);
                        study.Soldier.Animator.runtimeAnimatorController = controller;
                        study.Soldier.Animator.Rebind();
                        study.Soldier.Animator.Update(0);
                    }
                    study.Soldier.Animator.applyRootMotion = SessionState.GetBool(ApplyRootMotionKey, true);
                    study.Soldier.Animator.speed = 0;
                    PreparePose();
                    return;
                }
                if (Time.frameCount < readyFrame) return;
                int combination = capture % (NraSoldierStudy.ReviewViewCount * 3);
                int motion = combination / NraSoldierStudy.ReviewViewCount;
                int angle = capture % NraSoldierStudy.ReviewViewCount;
                bool cycle = SessionState.GetBool(CycleKey, false);
                string phase = cycle ? $"-phase{capture / (NraSoldierStudy.ReviewViewCount * 3)}" : "";
                string path = Path.Combine(SessionState.GetString(OutputKey, ""),
                    $"{(RiflemanMotion)motion}-{angle}{phase}.png");
                bool blends = SessionState.GetBool(BlendKey, false);
                if (blends)
                    path = Path.Combine(SessionState.GetString(OutputKey, ""),
                        $"Blend{(capture / 4 == 0 ? "0.5" : "1.5")}-view{(capture % 4 / 2 == 0 ? 0 : 3)}-phase{capture % 2}.png");
                if (patrol) path = Path.Combine(SessionState.GetString(OutputKey, ""), $"frame{capture:D4}.png");
                bool turns = SessionState.GetBool(TurnsKey, false);
                if (turns) path = Path.Combine(SessionState.GetString(OutputKey, ""), $"turn{capture / TurnFrames}-phase{capture % TurnFrames:D3}.png");
                bool locomotion = SessionState.GetBool(LocomotionKey, false);
                bool aim = SessionState.GetBool(AimKey, false);
                if (aim) path = Path.Combine(SessionState.GetString(OutputKey, ""),
                    $"AimPhase{capture / NraSoldierStudy.ReviewViewCount}-view{angle}.png");
                if (SessionState.GetBool(LocomotionEvidenceKey, false)) RecordLocomotionEvidence();
                Render(Camera.main, path, patrol && !locomotion ? 960 : 1440);
                capture++;
                int count = SessionState.GetBool(StraightKey, false) ? StraightFramesPerGait * 2 :
                    aim ? NraSoldierStudy.ReviewViewCount * 5 : locomotion ? 480 :
                    turns ? TurnFrames * 4 : patrol ? 240 : blends ? 8 : NraSoldierStudy.ReviewViewCount * 3 * (cycle ? CyclePhases.Length : 1);
                if (capture == count)
                {
                    Debug.Log($"RIFLEMAN REVIEW: rendered all {count} motion/view/phase combinations.");
                    Finish(0);
                }
                else PreparePose();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(1);
            }
        }

        private static void PreparePose()
        {
            if (SessionState.GetBool(AimKey, false))
            {
                study.SetMotion(RiflemanMotion.Idle);
                study.ShowViewpoint(capture % NraSoldierStudy.ReviewViewCount);
                Animator animator = study.Soldier.Animator;
                animator.speed = 1;
                animator.Play("Locomotion", 0, 0.2f);
                animator.Update(0);
                study.Soldier.SetAiming(false);
                study.Soldier.AdvancePose(1);
                animator.Update(0);
                study.Soldier.SetAiming(true);
                int steps = Mathf.RoundToInt(capture / NraSoldierStudy.ReviewViewCount *
                    NraRifleman.AimTransitionDuration * 60 / 4);
                for (int i = 0; i < steps; i++)
                {
                    animator.Update(1f / 60);
                    study.Soldier.AdvancePose(1f / 60);
                }
                int view = capture % NraSoldierStudy.ReviewViewCount;
                study.ShowViewpoint(view);
                if (capture == NraSoldierStudy.ReviewViewCount * 4)
                {
                    foreach (HumanBodyBones bone in new[] { HumanBodyBones.Head, HumanBodyBones.Neck,
                        HumanBodyBones.RightEye, HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm,
                        HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperArm,
                        HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand })
                    {
                        Transform joint = animator.GetBoneTransform(bone);
                        string point = joint == null ? "unmapped" :
                            study.Soldier.transform.InverseTransformPoint(joint.position).ToString("F4");
                        Debug.Log($"AIM JOINT {bone}: {point}");
                    }
                    Transform rifle = study.Soldier.Rifle;
                    Debug.Log($"AIM RIFLE: root position {study.Soldier.transform.InverseTransformPoint(rifle.position):F4}, " +
                        $"heading error {Vector3.Angle(rifle.forward, study.Soldier.transform.forward):F3}deg, " +
                        $"grip errors {Vector3.Distance(study.Soldier.RightHand.position, study.Soldier.RightGrip):F4}/" +
                        $"{Vector3.Distance(study.Soldier.LeftHand.position, study.Soldier.LeftGrip):F4}m.");
                }
                animator.speed = 0;
                readyFrame = Time.frameCount + 2;
                return;
            }
            if (SessionState.GetBool(TurnsKey, false))
            {
                Animator animator = study.Soldier.Animator;
                animator.speed = 1;
                if (capture % TurnFrames == 0)
                {
                    study.SetMotion(RiflemanMotion.Walk);
                    study.ShowViewpoint(0);
                    animator.Play("Locomotion", 0, 0);
                    animator.Update(0);
                    int turn = capture / TurnFrames;
                    float heading = turn == 0 ? 90 : turn == 2 ? 270 : 0;
                    study.Soldier.BeginTurn(Quaternion.Euler(0, heading, 0), preferLeft: turn == 3);
                    Vector3 origin = study.Soldier.transform.position;
                    Camera.main.transform.SetPositionAndRotation(origin + new Vector3(1.6f, 1.1f, -2.8f),
                        Quaternion.LookRotation(new Vector3(-1.6f, -0.18f, 2.8f)));
                }
                for (int frame = 0; frame < 2; frame++) animator.Update(1f / 48);
                animator.speed = 0;
                readyFrame = Time.frameCount + 2;
                return;
            }
            if (SessionState.GetBool(StraightKey, false))
            {
                NraRifleman soldier = study.Soldier;
                Animator animator = soldier.Animator;
                float speed = capture < StraightFramesPerGait ? NraRifleman.WalkingSpeed : NraRifleman.JoggingSpeed;
                if (capture % StraightFramesPerGait == 0)
                {
                    study.ShowViewpoint(0);
                    Vector3 start = new Vector3(-4.5f, 0, -12);
                    start.y = PrototypeArt.StreetHeight(start.x, start.z) + 0.005f;
                    soldier.transform.SetPositionAndRotation(start, Quaternion.identity);
                    animator.Play("Locomotion", 0, 0);
                    animator.Update(0);
                    for (int i = 0; i < 20; i++)
                        soldier.DriveCombat(1f / 24, speed, false, soldier.transform);
                }
                else
                {
                    Vector3 position = soldier.transform.position + Vector3.forward * (speed / 24);
                    position.y = PrototypeArt.StreetHeight(position.x, position.z) + 0.005f;
                    soldier.transform.position = position;
                }
                soldier.DriveCombat(1f / 24, speed, false, soldier.transform);
                Vector3 target = soldier.transform.position + Vector3.up;
                Vector3 offset = new Vector3(3.2f, 0.25f, -0.65f);
                Camera.main.transform.SetPositionAndRotation(target + offset, Quaternion.LookRotation(-offset));
                readyFrame = Time.frameCount + 2;
                return;
            }
            if (SessionState.GetBool(PatrolKey, false))
            {
                bool locomotion = SessionState.GetBool(LocomotionKey, false);
                if (capture == 0 || (locomotion && capture == 240))
                {
                    study.SetMotion(locomotion && capture == 0 ? RiflemanMotion.Walk : RiflemanMotion.Jog);
                    study.ShowViewpoint(0);
                    study.Soldier.Animator.Play("Locomotion", 0, 0);
                    study.Soldier.Animator.Update(0);
                }
                study.Soldier.Animator.speed = 1;
                study.MovePatrol(1f / 24);
                study.Soldier.Animator.Update(1f / 24);
                study.Soldier.Animator.speed = 0;
                if (locomotion)
                {
                    Vector3 origin = study.Soldier.transform.position;
                    Camera.main.transform.SetPositionAndRotation(origin + new Vector3(1, 1.25f, -3.2f),
                        Quaternion.LookRotation(new Vector3(-1, -0.3f, 3.2f)));
                }
                readyFrame = Time.frameCount + 2;
                return;
            }
            if (SessionState.GetBool(BlendKey, false))
            {
                study.SetMotion(capture / 4 == 0 ? RiflemanMotion.Walk : RiflemanMotion.Jog);
                study.ShowViewpoint(capture % 4 / 2 == 0 ? 0 : 3);
                study.Soldier.Animator.SetFloat("Speed", capture / 4 == 0 ? 0.5f : 1.5f);
                study.Soldier.Animator.Play("Locomotion", 0, capture % 2 == 0 ? 0.25f : 0.75f);
                study.Soldier.Animator.Update(0);
                readyFrame = Time.frameCount + 3;
                return;
            }
            int combination = capture % (NraSoldierStudy.ReviewViewCount * 3);
            int motion = combination / NraSoldierStudy.ReviewViewCount;
            study.SetMotion((RiflemanMotion)motion);
            float phase = SessionState.GetBool(CycleKey, false) ?
                CyclePhases[capture / (NraSoldierStudy.ReviewViewCount * 3)] : 0.25f;
            study.Soldier.Animator.Play("Locomotion", 0, phase);
            study.Soldier.Animator.Update(0);
            study.ShowViewpoint(capture % NraSoldierStudy.ReviewViewCount);
            readyFrame = Time.frameCount + 3;
        }

        private static void RecordLocomotionEvidence()
        {
            NraRifleman soldier = study.Soldier;
            Animator animator = soldier.Animator;
            Transform root = soldier.transform;
            int upper = animator.GetLayerIndex("Rifle upper body");
            int legs = animator.GetLayerIndex("Free soldier legs");
            int torso = animator.GetLayerIndex("Free soldier torso");
            if (upper < 0 || legs < 0 || torso < 0)
                throw new InvalidOperationException("Locomotion evidence requires the original named animation layers.");
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (leftFoot == null || rightFoot == null)
                throw new InvalidOperationException("Locomotion evidence requires both humanoid feet.");
            Vector3 left = root.InverseTransformPoint(leftFoot.position);
            Vector3 right = root.InverseTransformPoint(rightFoot.position);
            Vector3 rifleForward = root.InverseTransformDirection(soldier.Rifle.forward);
            float riflePitch = Mathf.Asin(Mathf.Clamp(rifleForward.y, -1, 1)) * Mathf.Rad2Deg;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            string stateName = state.IsName("Locomotion") ? "Locomotion" :
                state.IsName("TurnLeft90") ? "TurnLeft90" :
                state.IsName("TurnRight90") ? "TurnRight90" :
                state.IsName("TurnLeft180") ? "TurnLeft180" :
                state.IsName("TurnRight180") ? "TurnRight180" : state.shortNameHash.ToString(CultureInfo.InvariantCulture);
            string path = Path.Combine(SessionState.GetString(OutputKey, ""), "locomotion-evidence.csv");
            if (capture == 0)
                File.WriteAllText(path, "frame,motion,state,normalized_time,root_motion,root_x,root_y,root_z," +
                    "heading_y,speed,locomotion_x,locomotion_y,upper_weight,legs_weight,torso_weight," +
                    "base_clips,upper_clips,legs_clips,torso_clips,left_foot_x,left_foot_y,left_foot_z," +
                    "right_foot_x,right_foot_y,right_foot_z,left_grip_error,right_grip_error," +
                    "rifle_forward_x,rifle_forward_y,rifle_forward_z,rifle_pitch_deg" + Environment.NewLine);
            var fields = new List<string>
            {
                capture.ToString(CultureInfo.InvariantCulture), soldier.Motion.ToString(), stateName,
                Number(state.normalizedTime), animator.applyRootMotion ? "true" : "false",
                Number(root.position.x), Number(root.position.y), Number(root.position.z), Number(root.eulerAngles.y),
                Number(animator.GetFloat("Speed")), Number(animator.GetFloat("LocomotionX")),
                Number(animator.GetFloat("LocomotionY")), Number(animator.GetLayerWeight(upper)),
                Number(animator.GetLayerWeight(legs)), Number(animator.GetLayerWeight(torso)),
                ClipEvidence(animator, 0), ClipEvidence(animator, upper), ClipEvidence(animator, legs),
                ClipEvidence(animator, torso), Number(left.x), Number(left.y), Number(left.z),
                Number(right.x), Number(right.y), Number(right.z),
                Number(Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip)),
                Number(Vector3.Distance(soldier.RightHand.position, soldier.RightGrip)),
                Number(rifleForward.x), Number(rifleForward.y), Number(rifleForward.z), Number(riflePitch)
            };
            File.AppendAllText(path, string.Join(",", fields) + Environment.NewLine);
        }

        private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string ClipEvidence(Animator animator, int layer)
        {
            var clips = new List<string>();
            foreach (AnimatorClipInfo info in animator.GetCurrentAnimatorClipInfo(layer))
                clips.Add(info.clip.name.Replace("\"", "\"\"") + ":" + Number(info.weight));
            return "\"" + string.Join("|", clips) + "\"";
        }

        private static void Render(Camera camera, string path, int width = 1440)
        {
            if (camera == null) throw new InvalidOperationException("The study has no review camera.");
            var target = new RenderTexture(width, width * 2 / 3, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { antiAliasing = 4 };
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            float aspect = camera.aspect;
            try
            {
                if (!target.Create()) throw new InvalidOperationException("The review render target could not be created.");
                camera.aspect = target.width / (float)target.height;
                RenderPipeline.SubmitRenderRequest(camera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log("RIFLEMAN REVIEW: " + path);
            }
            finally
            {
                camera.aspect = aspect;
                RenderTexture.active = previous;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static void Finish(int exitCode)
        {
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(exitCode);
        }
    }
}
