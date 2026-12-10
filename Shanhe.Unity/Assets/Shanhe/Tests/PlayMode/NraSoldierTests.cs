using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Shanhe.Core;
using Shanhe.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class NraSoldierTests
{
    private static readonly float[] AimIdlePhases = { 0, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f };
    private static readonly int[] AimDetailViews = { 3, 4, 5 };
    private NraSoldierStudy study;
    private WarehouseStreetStudy street;
    private readonly List<Object> transientGaitAssets = new List<Object>();

    [UnitySetUp]
    public IEnumerator Load()
    {
        yield return SceneManager.LoadSceneAsync("WarehouseSoldierStudy");
        for (int i = 0; i < 30; i++)
        {
            study = Object.FindFirstObjectByType<NraSoldierStudy>();
            if (study != null && study.IsReady) break;
            yield return null;
        }
        Assert.That(study, Is.Not.Null);
        street = study.GetComponent<WarehouseStreetStudy>();
        Assert.That(street.FatalError, Is.Null);
        Assert.That(study.IsReady, Is.True);
        string coherentReview = System.Environment.GetEnvironmentVariable("SHANHE_GAIT_COHERENT_REVIEW");
        if (!string.IsNullOrEmpty(coherentReview))
            PrototypeSmokeTests.ConfigureCoherentGaitReview(study.Soldier.Animator, coherentReview, transientGaitAssets);
        study.enabled = false;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        Cursor.lockState = CursorLockMode.None;
        Scene empty = SceneManager.CreateScene("Rifleman test cleanup");
        Scene scene = study.gameObject.scene;
        SceneManager.SetActiveScene(empty);
        yield return SceneManager.UnloadSceneAsync(scene);
        foreach (Object asset in transientGaitAssets) Object.Destroy(asset);
        transientGaitAssets.Clear();
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator MixedPaceReusedLegsStayGroundedAndFollowTravel()
    {
        const float travelSpeed = 2.7f;
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        int layer = animator.GetLayerIndex("Free soldier legs");
        Assert.That(layer, Is.GreaterThan(0));
        SkinnedMeshRenderer soles = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Layered shoe soles") soles = renderer;
        Assert.That(soles, Is.Not.Null);
        var mesh = new Mesh();
        float savedSpeed = animator.speed;
        try
        {
            animator.speed = 0;
            soldier.SetMotion(RiflemanMotion.Jog);
            animator.SetFloat("Speed", 1 + (travelSpeed - NraRifleman.WalkingSpeed) /
                (NraRifleman.JoggingSpeed - NraRifleman.WalkingSpeed));
            animator.SetFloat("LocomotionY", travelSpeed / NraRifleman.WalkingSpeed);
            var positions = new[] { new Vector3[49], new Vector3[49] };
            float[] lowest = { float.PositiveInfinity, float.PositiveInfinity };
            float minimumSole = float.PositiveInfinity, maximumSole = float.NegativeInfinity;
            float duration = 0;
            for (int sample = 0; sample <= 48; sample++)
            {
                animator.Play("Locomotion", 0, sample / 48f);
                animator.Update(0);
                yield return null;
                if (sample == 0)
                {
                    foreach (AnimatorClipInfo clip in animator.GetCurrentAnimatorClipInfo(0))
                        duration += clip.clip.length * clip.weight;
                    float walk = 0, jog = 0;
                    foreach (AnimatorClipInfo clip in animator.GetCurrentAnimatorClipInfo(layer))
                    {
                        if (clip.clip.name == "HumanM@Walk01_Forward") walk += clip.weight;
                        if (clip.clip.name == "HumanM@Run01_Forward") jog += clip.weight;
                    }
                    Assert.That(walk, Is.GreaterThan(0.1f));
                    Assert.That(jog, Is.GreaterThan(0.1f));
                }
                for (int side = 0; side < 2; side++)
                {
                    HumanBodyBones bone = side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
                    positions[side][sample] = soldier.transform.InverseTransformPoint(animator.GetBoneTransform(bone).position);
                    lowest[side] = Mathf.Min(lowest[side], positions[side][sample].y);
                }
                soles.BakeMesh(mesh, false);
                float clearance = float.PositiveInfinity;
                foreach (Vector3 vertex in mesh.vertices)
                    clearance = Mathf.Min(clearance, soles.transform.TransformPoint(vertex).y - soldier.transform.position.y);
                minimumSole = Mathf.Min(minimumSole, clearance);
                maximumSole = Mathf.Max(maximumSole, clearance);
            }
            Assert.That(duration, Is.GreaterThan(0));
            var supportSpeeds = new List<float>();
            for (int side = 0; side < 2; side++)
                for (int i = 1; i < positions[side].Length; i++)
                    if (Mathf.Max(positions[side][i - 1].y, positions[side][i].y) < lowest[side] + 0.02f)
                    {
                        float backward = -(positions[side][i].z - positions[side][i - 1].z) * 48 / duration;
                        if (backward > 0) supportSpeeds.Add(backward);
                    }
            Assert.That(supportSpeeds.Count, Is.GreaterThanOrEqualTo(6));
            supportSpeeds.Sort();
            float support = supportSpeeds[supportSpeeds.Count / 2];
            Assert.That(Mathf.Abs(support - travelSpeed), Is.LessThan(0.35f));
            Assert.That(minimumSole, Is.GreaterThan(-0.02f));
            Assert.That(maximumSole, Is.LessThan(0.05f));
            Debug.Log($"MIXED SOLDIER GAIT: planted median {support:F3}m/s at {travelSpeed:F2}m/s; " +
                $"lowest sole {minimumSole:F3}..{maximumSole:F3}m.");
        }
        finally
        {
            animator.speed = savedSpeed;
            Object.Destroy(mesh);
        }
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator CombatLegBlendFollowsTheSoldiersLocalTravelDirection()
    {
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        Transform intent = new GameObject("Directional gait aim intent").transform;
        int layer = animator.GetLayerIndex("Free soldier legs");
        Assert.That(layer, Is.GreaterThan(0));
        try
        {
            foreach (var sample in new[] {
                (name: "right", velocity: soldier.transform.right * NraRifleman.WalkingSpeed,
                    x: 1f, y: 0f, clip: "HumanM@Walk01_Right"),
                (name: "backward", velocity: -soldier.transform.forward * NraRifleman.WalkingSpeed,
                    x: 0f, y: -1f, clip: "HumanM@Walk01_Backward")
            })
            {
                for (int frame = 0; frame < 24; frame++)
                {
                    soldier.DriveCombat(1f / 30, sample.velocity, false, intent, Stance.Standing);
                    yield return null;
                }
                Assert.That(animator.GetFloat("LocomotionX"), Is.EqualTo(sample.x).Within(0.03f), sample.name);
                Assert.That(animator.GetFloat("LocomotionY"), Is.EqualTo(sample.y).Within(0.03f), sample.name);
                bool selected = false;
                foreach (AnimatorClipInfo clip in animator.GetCurrentAnimatorClipInfo(layer))
                    if (clip.clip.name == sample.clip && clip.weight > 0.5f) selected = true;
                Assert.That(selected, Is.True, sample.name + " should use its matching authored lower-body clip.");
            }
        }
        finally { Object.Destroy(intent.gameObject); }
    }

    [UnityTest]
    public IEnumerator ForwardTorsoUsesTheDirectionalGait()
    {
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        float savedSpeed = animator.speed;
        int torsoLayer = animator.GetLayerIndex("Free soldier torso");
        Assert.That(torsoLayer, Is.GreaterThan(0));
        float difference = 0;
        try
        {
            animator.speed = 0;
            soldier.SetMotion(RiflemanMotion.Walk);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            for (int sample = 0; sample < 8; sample++)
            {
                Quaternion[] chestPoses = new Quaternion[2];
                for (int variant = 0; variant < 2; variant++)
                {
                    soldier.SetLocomotionDirection(soldier.transform.forward * NraRifleman.WalkingSpeed);
                    if (variant == 1) animator.SetLayerWeight(torsoLayer, 0);
                    animator.Play("Locomotion", 0, sample / 8f);
                    animator.Update(0);
                    yield return null;
                    chestPoses[variant] = Quaternion.Inverse(soldier.transform.rotation) * chest.rotation;
                }
                difference = Mathf.Max(difference, Quaternion.Angle(chestPoses[0], chestPoses[1]));
            }
            Debug.Log($"FORWARD TORSO: source gait changes chest by {difference:F2}deg.");
            Assert.That(difference, Is.GreaterThan(1),
                "The forward source gait should contribute to the torso.");
        }
        finally
        {
            animator.speed = savedSpeed;
        }
    }

#if UNITY_EDITOR
    [UnityTest, Timeout(360000)]
    public IEnumerator PalmSharedAvatarTrialRetainsItsClipsAndMovesBothFeet()
    {
        if (System.Environment.GetEnvironmentVariable("SHANHE_PALM_SHARED_AVATAR_REVIEW") != "1")
            Assert.Ignore("This diagnostic requires the isolated shared-Avatar trial.");

        const string root = "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/Motel/";
        const string controllerPath = "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/" +
            "Rifleman_PalmStreetHeatSharedAvatarReview.controller";
        RuntimeAnimatorController candidate =
            UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
        Assert.That(candidate, Is.Not.Null, "Prepare the isolated shared-Avatar trial first.");
        Avatar sourceAvatar = null;
        foreach (Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(
            root + "Models/Character_v2/SK_Motel_Character_01.fbx"))
            if (asset is Avatar avatar && avatar.isHuman && avatar.isValid) sourceAvatar = avatar;
        Assert.That(sourceAvatar, Is.Not.Null);

        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        RuntimeAnimatorController original = animator.runtimeAnimatorController;
        bool rootMotion = animator.applyRootMotion;
        float speed = animator.speed;
        try
        {
            animator.runtimeAnimatorController = candidate;
            animator.Rebind();
            animator.applyRootMotion = false;
            animator.speed = 0;
            soldier.SetProceduralHandPoseEnabledForReview(false);
            foreach (var trial in new[] {
                (folder: "Walk", clip: "PalmStreet_Walk_M4",
                    motion: RiflemanMotion.Walk, travelSpeed: NraRifleman.WalkingSpeed),
                (folder: "Run", clip: "PalmStreet_Run_M4",
                    motion: RiflemanMotion.Jog, travelSpeed: NraRifleman.JoggingSpeed)
            })
            {
                string path = root + "SharedAvatarTrials/" + trial.folder + "/root.fbx";
                var importer = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.ModelImporter;
                Assert.That(importer, Is.Not.Null, path);
                Assert.That(importer.avatarSetup, Is.EqualTo(UnityEditor.ModelImporterAvatarSetup.CopyFromOther), path);
                Assert.That(importer.sourceAvatar, Is.EqualTo(sourceAvatar), path);
                AnimationClip expected = null;
                foreach (Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is AnimationClip clip && clip.name == trial.clip) expected = clip;
                Assert.That(expected, Is.Not.Null, path);
                Assert.That(expected.humanMotion && expected.isLooping, Is.True, path);

                soldier.SetMotion(trial.motion);
                soldier.SetLocomotionDirection(soldier.transform.forward * trial.travelSpeed);
                Transform left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                Assert.That(left, Is.Not.Null);
                Assert.That(right, Is.Not.Null);
                float leftMin = float.PositiveInfinity, leftMax = float.NegativeInfinity;
                float rightMin = float.PositiveInfinity, rightMax = float.NegativeInfinity;
                for (int sample = 0; sample < 8; sample++)
                {
                    animator.Play("Locomotion", 0, sample / 8f);
                    animator.Update(0);
                    yield return null;
                    float leftY = animator.transform.InverseTransformPoint(left.position).y;
                    float rightY = animator.transform.InverseTransformPoint(right.position).y;
                    leftMin = Mathf.Min(leftMin, leftY);
                    leftMax = Mathf.Max(leftMax, leftY);
                    rightMin = Mathf.Min(rightMin, rightY);
                    rightMax = Mathf.Max(rightMax, rightY);
                    foreach (string layerName in new[] {
                        null, "Rifle upper body", "Free soldier legs", "Free soldier torso"
                    })
                    {
                        int layer = layerName == null ? 0 : animator.GetLayerIndex(layerName);
                        Assert.That(layer, Is.GreaterThanOrEqualTo(0), layerName);
                        if (layer > 0) Assert.That(animator.GetLayerWeight(layer), Is.GreaterThan(0.99f), layerName);
                        float matchingWeight = 0;
                        foreach (AnimatorClipInfo info in animator.GetCurrentAnimatorClipInfo(layer))
                            if (info.clip == expected) matchingWeight += info.weight;
                        Assert.That(matchingWeight, Is.GreaterThan(0.99f), layerName ?? "base");
                    }
                }
                Assert.That(leftMax - leftMin, Is.GreaterThan(0.03f), trial.clip + " left foot");
                Assert.That(rightMax - rightMin, Is.GreaterThan(0.03f), trial.clip + " right foot");
            }
        }
        finally
        {
            animator.runtimeAnimatorController = original;
            animator.Rebind();
            animator.applyRootMotion = rootMotion;
            animator.speed = speed;
            soldier.SetProceduralHandPoseEnabledForReview(true);
        }
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator PalmFullBodyReviewActuallyDrivesTheWholeLocomotionPose()
    {
        if (System.Environment.GetEnvironmentVariable("SHANHE_PALM_FULLBODY_REVIEW") != "1")
            Assert.Ignore("This optional review requires an explicitly prepared isolated Palm Street Heat candidate.");

        const string path = "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/" +
            "Rifleman_PalmStreetHeatFullBodyReview.controller";
        RuntimeAnimatorController candidate =
            UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        Assert.That(candidate, Is.Not.Null, "Prepare the isolated full-body candidate first.");
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        RuntimeAnimatorController original = animator.runtimeAnimatorController;
        bool rootMotion = animator.applyRootMotion;
        float speed = animator.speed;
        var bones = new[] { HumanBodyBones.Chest, HumanBodyBones.LeftUpperArm,
            HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg };
        try
        {
            soldier.SetProceduralHandPoseEnabledForReview(false);
            foreach (var trial in new[] {
                (motion: RiflemanMotion.Walk, speed: NraRifleman.WalkingSpeed, clip: "PalmStreet_Walk_M4"),
                (motion: RiflemanMotion.Jog, speed: NraRifleman.JoggingSpeed, clip: "PalmStreet_Run_M4")
            })
            {
                float maximumLegDifference = 0;
                float maximumOverlayDifference = 0;
                for (int sample = 0; sample < 8; sample++)
                {
                    Quaternion[] baseline = new Quaternion[bones.Length];
                    Quaternion[] layered = new Quaternion[bones.Length];
                    for (int variant = 0; variant < 2; variant++)
                    {
                        animator.runtimeAnimatorController = variant == 0 ? original : candidate;
                        animator.Rebind();
                        animator.applyRootMotion = false;
                        animator.speed = 0;
                        soldier.SetMotion(trial.motion);
                        soldier.SetLocomotionDirection(soldier.transform.forward * trial.speed);
                        animator.Play("Locomotion", 0, sample / 8f);
                        animator.Update(0);
                        yield return null;
                        Quaternion[] result = variant == 0 ? baseline : layered;
                        for (int i = 0; i < bones.Length; i++)
                            result[i] = animator.GetBoneTransform(bones[i]).localRotation;
                    }

                    foreach (string name in new[] { "Rifle upper body", "Free soldier legs", "Free soldier torso" })
                    {
                        int layer = animator.GetLayerIndex(name);
                        Assert.That(layer, Is.GreaterThan(0), name);
                        Assert.That(animator.GetLayerWeight(layer), Is.GreaterThan(0.99f), name);
                        float matchingWeight = 0;
                        foreach (AnimatorClipInfo clip in animator.GetCurrentAnimatorClipInfo(layer))
                            if (clip.clip.name == trial.clip) matchingWeight += clip.weight;
                        Assert.That(matchingWeight, Is.GreaterThan(0.99f),
                            name + " must actually evaluate the same candidate clip as the base layer.");
                        animator.SetLayerWeight(layer, 0);
                    }
                    float baseWeight = 0;
                    foreach (AnimatorClipInfo clip in animator.GetCurrentAnimatorClipInfo(0))
                        if (clip.clip.name == trial.clip) baseWeight += clip.weight;
                    Assert.That(baseWeight, Is.GreaterThan(0.99f), "The base layer must evaluate the candidate clip.");
                    animator.Update(0);
                    yield return null;
                    for (int i = 0; i < bones.Length; i++)
                    {
                        Quaternion baseOnly = animator.GetBoneTransform(bones[i]).localRotation;
                        maximumOverlayDifference = Mathf.Max(maximumOverlayDifference,
                            Quaternion.Angle(layered[i], baseOnly));
                        if (i >= 3)
                            maximumLegDifference = Mathf.Max(maximumLegDifference,
                                Quaternion.Angle(baseline[i], layered[i]));
                    }
                }
                Debug.Log($"PALM FULL-BODY EVIDENCE: {trial.clip}; max leg difference from baseline " +
                    $"{maximumLegDifference:F2}deg; max active-overlay difference from candidate base " +
                    $"{maximumOverlayDifference:F2}deg.");
                Assert.That(maximumLegDifference, Is.GreaterThan(5),
                    "The candidate must change actual leg bones, not just controller references.");
                Assert.That(maximumOverlayDifference, Is.LessThan(1),
                    "The active overlays should not replace or desynchronize the candidate's full-body pose.");
            }
        }
        finally
        {
            animator.runtimeAnimatorController = original;
            animator.Rebind();
            animator.applyRootMotion = rootMotion;
            animator.speed = speed;
            soldier.SetProceduralHandPoseEnabledForReview(true);
        }
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator PalmFullBodyReviewMeetsGroundAndGripLimits()
    {
        if (System.Environment.GetEnvironmentVariable("SHANHE_PALM_FULLBODY_REVIEW") != "1")
            Assert.Ignore("This optional review requires an explicitly prepared isolated Palm Street Heat candidate.");

        const string path = "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/" +
            "Rifleman_PalmStreetHeatFullBodyReview.controller";
        RuntimeAnimatorController candidate =
            UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        Assert.That(candidate, Is.Not.Null, "Prepare the isolated full-body candidate first.");
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        RuntimeAnimatorController original = animator.runtimeAnimatorController;
        bool rootMotion = animator.applyRootMotion;
        float animationSpeed = animator.speed;
        Vector3 origin = soldier.transform.position;
        Quaternion heading = soldier.transform.rotation;
        SkinnedMeshRenderer soles = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Layered shoe soles") soles = renderer;
        Assert.That(soles, Is.Not.Null);
        var posedSoles = new Mesh();
        var intent = new GameObject("Palm full-body gait aim intent");
        intent.transform.rotation = heading;
        var failures = new List<string>();
        const float delta = 1f / 60;
        const int frames = 180;
        try
        {
            foreach (var trial in new[] {
                (speed: NraRifleman.WalkingSpeed, median: 0.16f, percentile: 0.26f, maxHeight: 0.05f),
                (speed: NraRifleman.JoggingSpeed, median: 0.19f, percentile: 0.54f, maxHeight: 0.2f)
            })
            {
                foreach (bool useCandidate in new[] { false, true })
                {
                    string label = (useCandidate ? "candidate" : "baseline") + " " + trial.speed.ToString("F2");
                    animator.runtimeAnimatorController = useCandidate ? candidate : original;
                    animator.Rebind();
                    animator.applyRootMotion = false;
                    soldier.transform.SetPositionAndRotation(origin, heading);
                    animator.Play("Locomotion", 0, 0);
                    animator.Update(0);
                    for (int warmup = 0; warmup < 20; warmup++)
                        soldier.DriveCombat(delta, trial.speed, false, intent.transform);

                    var drift = new List<float>();
                    var signedDrift = new List<float>();
                    Vector3[] previous = null;
                    float[] previousHeight = null;
                    float lowest = float.PositiveInfinity, highest = float.NegativeInfinity, grip = 0;
                    for (int frame = 0; frame <= frames; frame++)
                    {
                        if (frame > 0) soldier.transform.position += heading * Vector3.forward * (trial.speed * delta);
                        soldier.DriveCombat(delta, trial.speed, false, intent.transform);
                        yield return null;
                        grip = Mathf.Max(grip, Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip),
                            Vector3.Distance(soldier.RightHand.position, soldier.RightGrip));
                        soles.BakeMesh(posedSoles, false);
                        Vector3[] current = posedSoles.vertices;
                        var heights = new float[current.Length];
                        float frameLowest = float.PositiveInfinity;
                        for (int vertex = 0; vertex < current.Length; vertex++)
                        {
                            current[vertex] = soles.transform.TransformPoint(current[vertex]);
                            heights[vertex] = current[vertex].y - soldier.transform.position.y;
                            frameLowest = Mathf.Min(frameLowest,
                                current[vertex].y - PrototypeArt.StreetHeight(current[vertex].x, current[vertex].z));
                            if (previous != null && Mathf.Max(heights[vertex], previousHeight[vertex]) < 0.02f)
                            {
                                float signed = Vector3.Dot(current[vertex] - previous[vertex],
                                    heading * Vector3.forward) / delta;
                                drift.Add(Mathf.Abs(signed));
                                signedDrift.Add(signed);
                            }
                        }
                        lowest = Mathf.Min(lowest, frameLowest);
                        highest = Mathf.Max(highest, frameLowest);
                        previous = current;
                        previousHeight = heights;
                    }
                    if (drift.Count <= 300)
                    {
                        Debug.Log($"PALM GAIT QUALITY {label}: only {drift.Count} near-ground samples; " +
                            $"lowest sole {lowest:F3}..{highest:F3}m; max grip gap {grip:F3}m.");
                        failures.Add(label + " has insufficient near-ground sole samples.");
                        continue;
                    }
                    drift.Sort();
                    signedDrift.Sort();
                    float median = drift[drift.Count / 2];
                    float percentile = drift[Mathf.FloorToInt((drift.Count - 1) * 0.9f)];
                    Debug.Log($"PALM GAIT QUALITY {label}: near-ground sole drift median {median:F3}m/s, " +
                        $"p90 {percentile:F3}m/s, samples {drift.Count}; lowest sole {lowest:F3}..{highest:F3}m; " +
                        $"max grip gap {grip:F3}m; signed drift median {signedDrift[signedDrift.Count / 2]:F3}m/s.");
                    if (median >= trial.median || percentile >= trial.percentile ||
                        lowest < -0.02f || highest > trial.maxHeight || grip >= 0.035f)
                        failures.Add(label + " exceeded existing ground, foot-drift or grip limits.");
                }
            }
            Assert.That(failures, Is.Empty, string.Join(" ", failures));
        }
        finally
        {
            animator.runtimeAnimatorController = original;
            animator.Rebind();
            animator.applyRootMotion = rootMotion;
            animator.speed = animationSpeed;
            soldier.transform.SetPositionAndRotation(origin, heading);
            Object.Destroy(posedSoles);
            Object.Destroy(intent);
        }
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator PalmFullBodyReviewMeetsCarryLimits()
    {
        if (System.Environment.GetEnvironmentVariable("SHANHE_PALM_FULLBODY_REVIEW") != "1")
            Assert.Ignore("This optional review requires an explicitly prepared isolated Palm Street Heat candidate.");

        const string path = "Assets/Art/Characters/NraStudy/Candidates/PalmStreetHeat/" +
            "Rifleman_PalmStreetHeatFullBodyReview.controller";
        RuntimeAnimatorController candidate =
            UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        Assert.That(candidate, Is.Not.Null, "Prepare the isolated full-body candidate first.");
        Animator animator = study.Soldier.Animator;
        RuntimeAnimatorController original = animator.runtimeAnimatorController;
        bool rootMotion = animator.applyRootMotion;
        float speed = animator.speed;
        IEnumerator carry = null;
        try
        {
            animator.runtimeAnimatorController = candidate;
            animator.Rebind();
            carry = MovingCombatCarryFacesForwardWithoutCrossingTorso(false);
            while (carry.MoveNext()) yield return carry.Current;
        }
        finally
        {
            (carry as System.IDisposable)?.Dispose();
            animator.runtimeAnimatorController = original;
            animator.Rebind();
            animator.applyRootMotion = rootMotion;
            animator.speed = speed;
        }
    }
#endif

    [UnityTest, Timeout(360000)]
    public IEnumerator ForwardGaitKeepsNearGroundSolesCloseToTravel()
    {
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        var intent = new GameObject("Foot drift aim intent");
        SkinnedMeshRenderer soles = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Layered shoe soles") soles = renderer;
        Assert.That(soles, Is.Not.Null);
        var posedSoles = new Mesh();
        Vector3 start = soldier.transform.position;
        Quaternion heading = soldier.transform.rotation;
        intent.transform.rotation = heading;
        const float delta = 1f / 60;
        const int frames = 180;
        try
        {
            foreach (var sample in new[] {
                (speed: 1.5f, medianLimit: 0.16f, percentileLimit: 0.26f),
                (speed: 2.1f, medianLimit: 0.17f, percentileLimit: 0.25f),
                (speed: 2.4f, medianLimit: 0.22f, percentileLimit: 0.36f),
                (speed: 2.7f, medianLimit: 0.21f, percentileLimit: 0.43f),
                (speed: 3.15f, medianLimit: 0.19f, percentileLimit: 0.54f)
            })
            {
                soldier.transform.SetPositionAndRotation(start, heading);
                animator.Play("Locomotion", 0, 0);
                animator.Update(0);
                for (int warmup = 0; warmup < 20; warmup++)
                    soldier.DriveCombat(delta, sample.speed, false, intent.transform);
                var soleDrift = new List<float>();
                Vector3[] previousSole = null;
                float[] previousHeight = null;
                for (int frame = 0; frame <= frames; frame++)
                {
                    if (frame > 0)
                    {
                        soldier.transform.position += heading * Vector3.forward * (sample.speed * delta);
                        soldier.DriveCombat(delta, sample.speed, false, intent.transform);
                    }
                    yield return null;
                    soles.BakeMesh(posedSoles, false);
                    Vector3[] currentSole = posedSoles.vertices;
                    var currentHeight = new float[currentSole.Length];
                    for (int vertex = 0; vertex < currentSole.Length; vertex++)
                    {
                        currentSole[vertex] = soles.transform.TransformPoint(currentSole[vertex]);
                        currentHeight[vertex] = currentSole[vertex].y - soldier.transform.position.y;
                        if (previousSole != null && Mathf.Max(currentHeight[vertex], previousHeight[vertex]) < 0.02f)
                            soleDrift.Add(Mathf.Abs(Vector3.Dot(currentSole[vertex] - previousSole[vertex],
                                heading * Vector3.forward)) / delta);
                    }
                    previousSole = currentSole;
                    previousHeight = currentHeight;
                }
                Assert.That(soleDrift.Count, Is.GreaterThan(300),
                    $"The {sample.speed:F2}m/s trial must include enough near-ground sole vertices.");
                soleDrift.Sort();
                float median = soleDrift[soleDrift.Count / 2];
                float percentile = soleDrift[Mathf.FloorToInt((soleDrift.Count - 1) * 0.9f)];
                Debug.Log($"FORWARD SOLE DRIFT: travel {sample.speed:F2}m/s; " +
                    $"median {median:F3}m/s, 90th percentile {percentile:F3}m/s, {soleDrift.Count} vertices.");
                Assert.That(median, Is.LessThan(sample.medianLimit),
                    $"Near-ground soles drift too far forward/backward at {sample.speed:F2}m/s.");
                Assert.That(percentile, Is.LessThan(sample.percentileLimit),
                    $"Near-ground sole drift has excessive peaks at {sample.speed:F2}m/s.");
            }
        }
        finally
        {
            soldier.transform.SetPositionAndRotation(start, heading);
            Object.Destroy(posedSoles);
            Object.Destroy(intent);
        }
    }

    [UnityTest]
    public IEnumerator CombatJogUsesAuthoredRifleHoldingMotionAndKeepsActualGrips()
    {
        NraRifleman soldier = study.Soldier;
        var intent = new GameObject("Rifle jog aim intent");
        Transform thigh = soldier.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Quaternion initial = thigh.localRotation;
        float stride = 0;
        study.ShowViewpoint(0);
        try
        {
            intent.transform.rotation = soldier.transform.rotation;
            int upperLayer = soldier.Animator.GetLayerIndex("Rifle upper body");
            Assert.That(upperLayer, Is.GreaterThan(0), "Rifle jogging must leave the verified leg layer intact.");
            for (int frame = 0; frame < 12; frame++)
                soldier.DriveCombat(1f / 30, NraRifleman.JoggingSpeed, false, intent.transform);
            for (int frame = 0; frame < 60; frame++)
            {
                soldier.DriveCombat(1f / 30, NraRifleman.JoggingSpeed, false, intent.transform);
                yield return null;
                float authoredRifleJog = 0;
                foreach (AnimatorClipInfo clip in soldier.Animator.GetCurrentAnimatorClipInfo(upperLayer))
                    if (clip.clip.name == "Running_HoldingRifle") authoredRifleJog += clip.weight;
                Assert.That(authoredRifleJog, Is.GreaterThan(0.99f),
                    "Actual combat jogging must use the licensed holding-rifle upper-body motion.");
                stride = Mathf.Max(stride, Quaternion.Angle(initial, thigh.localRotation));
                Assert.That(Vector3.Distance(soldier.RightHand.position, soldier.RightGrip), Is.LessThan(0.025f));
                Assert.That(Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip), Is.LessThan(0.025f));
                PrototypeSmokeTests.SaveRifleView("rifle-jog-" + frame.ToString("D4"));
            }
            Assert.That(stride, Is.GreaterThan(15), "The new clip must drive the real humanoid legs.");
            Debug.Log($"REUSED RIFLE JOG: 60 actual combat-pose frames; rendered thigh excursion {stride:F2}deg.");
        }
        finally { Object.Destroy(intent); }
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator MovingCombatCarryFacesForwardWithoutCrossingTorso([Values(false, true)] bool opposing)
    {
        NraRifleman soldier = study.Soldier;
        GameObject alternate = null;
        if (opposing)
        {
            alternate = Object.Instantiate(Resources.Load<GameObject>("Characters/OpposingRifleman"),
                soldier.transform.position, soldier.transform.rotation);
            soldier.gameObject.SetActive(false);
            soldier = alternate.GetComponent<NraRifleman>();
            soldier.Initialize(study.GetComponent<PrototypeArt>());
            string coherentReview = System.Environment.GetEnvironmentVariable("SHANHE_GAIT_COHERENT_REVIEW");
            if (!string.IsNullOrEmpty(coherentReview))
                PrototypeSmokeTests.ConfigureCoherentGaitReview(soldier.Animator, coherentReview, transientGaitAssets);
        }
        var intent = new GameObject("Moving carry aim intent");
        intent.transform.rotation = soldier.transform.rotation;
        SkinnedMeshRenderer tunic = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Tunic and long sleeves") tunic = renderer;
        Assert.That(tunic, Is.Not.Null);
        SkinnedMeshRenderer hands = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Articulated hands") hands = renderer;
        Assert.That(hands, Is.Not.Null);
        var tips = FingertipSkinVertices(hands);
        var wood = RifleWoodSurface(soldier.Rifle);
        int[] torsoTriangles = TorsoTriangles(tunic);
        var weapon = VisibleRifleGeometry(soldier.Rifle);
        var probe = new GameObject("Combat carry torso probe");
        var collider = probe.AddComponent<MeshCollider>();
        var posed = new Mesh();
        var posedHands = new Mesh();
        int crossings = 0;
        string firstCrossing = null;
        float maxLeftWrist = 0, maxRightWrist = 0, maxElbowElevation = 0;
        try
        {
            foreach (float speed in new[] { 1.5f, 2.1f, 2.7f, 3.15f })
            {
                var yawSamples = new List<float>();
                for (int frame = 0; frame < 60; frame++)
                {
                    soldier.DriveCombat(1f / 30, speed, false, intent.transform);
                    yield return null;
                    if (frame >= 12)
                        yawSamples.Add(Vector3.SignedAngle(soldier.transform.forward,
                            Vector3.ProjectOnPlane(soldier.Rifle.forward, Vector3.up), Vector3.up));
                    Assert.That(Vector3.Distance(soldier.RightHand.position, soldier.RightGrip), Is.LessThan(0.025f));
                    Assert.That(Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip), Is.LessThan(0.025f));
                    if (frame >= 12 && frame % 12 == 0)
                    {
                        hands.BakeMesh(posedHands, false);
                        Vector3[] skin = posedHands.vertices;
                        foreach (var tip in tips)
                        {
                            Vector3 point = Vector3.zero;
                            foreach (int index in tip.indices) point += skin[index];
                            point = soldier.Rifle.InverseTransformPoint(
                                hands.transform.TransformPoint(point / tip.indices.Count));
                            float clearance = WoodClearance(point, wood);
                            Assert.That(clearance, Is.InRange(-0.003f, tip.name.EndsWith("0") ? 0.018f : 0.014f),
                                $"{speed:F2}m/s frame {frame}: {tip.name} skin must remain at the stock.");
                            if (tip.name == "R1")
                                Assert.That(point.x, Is.GreaterThanOrEqualTo(0.022f),
                                    "The carrying index finger must stay outside the trigger guard.");
                        }
                        foreach (Vector3 vertex in skin)
                        {
                            Vector3 point = soldier.Rifle.InverseTransformPoint(hands.transform.TransformPoint(vertex));
                            Assert.That(WoodClearance(point, wood), Is.GreaterThan(-0.003f),
                                $"{speed:F2}m/s frame {frame}: hand skin must not penetrate the stock.");
                        }
                    }
                    foreach (bool left in new[] { false, true })
                    {
                        Transform wrist = left ? soldier.LeftHand : soldier.RightHand;
                        Transform finger = null;
                        foreach (Transform joint in wrist.GetComponentsInChildren<Transform>())
                            if (joint.name.EndsWith(left ? " L Finger2" : " R Finger2")) finger = joint;
                        Assert.That(finger, Is.Not.Null);
                        float bend = Vector3.Angle(wrist.position - wrist.parent.position, finger.position - wrist.position);
                        if (left) maxLeftWrist = Mathf.Max(maxLeftWrist, bend);
                        else maxRightWrist = Mathf.Max(maxRightWrist, bend);
                    }
                    Transform upper = soldier.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    Transform elbow = soldier.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    maxElbowElevation = Mathf.Max(maxElbowElevation,
                        Vector3.Angle(-soldier.transform.up, elbow.position - upper.position));
                    if (RifleCrossesTorso(tunic, collider, posed, torsoTriangles, weapon,
                        out string part, out Vector3 contact))
                    {
                        crossings++;
                        if (firstCrossing == null)
                            firstCrossing = $"{speed:F2}m/s frame {frame}, {part}, " +
                                $"{soldier.transform.InverseTransformPoint(contact):F3}";
                    }
                }
                yawSamples.Sort();
                float medianYaw = yawSamples[yawSamples.Count / 2];
                Debug.Log($"MOVING COMBAT CARRY YAW: {speed:F2}m/s, median {medianYaw:F1}deg.");
                Assert.That(medianYaw, Is.GreaterThan(-52),
                    "A moving rifle should not remain nearly sideways across the soldier.");
            }
            Debug.Log($"MOVING COMBAT CARRY: torso crossings {crossings}, first {firstCrossing}; " +
                $"wrist angles L/R {maxLeftWrist:F1}/{maxRightWrist:F1}deg, elbow elevation {maxElbowElevation:F1}deg.");
            Assert.That(crossings, Is.Zero, "The moving rifle must not cross the posed torso.");
            Assert.That(maxLeftWrist, Is.LessThan(55));
            Assert.That(maxRightWrist, Is.LessThan(55));
            Assert.That(maxElbowElevation, Is.LessThan(65));
        }
        finally
        {
            Object.Destroy(posed);
            Object.Destroy(posedHands);
            Object.Destroy(probe);
            Object.Destroy(intent);
            if (alternate != null)
            {
                Object.Destroy(alternate);
                study.Soldier.gameObject.SetActive(true);
            }
        }
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator DirectionalCombatCarryKeepsGripsAndClearsTorso([Values(false, true)] bool opposing)
    {
        NraRifleman soldier = study.Soldier;
        GameObject alternate = null;
        if (opposing)
        {
            alternate = Object.Instantiate(Resources.Load<GameObject>("Characters/OpposingRifleman"),
                soldier.transform.position, soldier.transform.rotation);
            soldier.gameObject.SetActive(false);
            soldier = alternate.GetComponent<NraRifleman>();
            soldier.Initialize(study.GetComponent<PrototypeArt>());
            string coherentReview = System.Environment.GetEnvironmentVariable("SHANHE_GAIT_COHERENT_REVIEW");
            if (!string.IsNullOrEmpty(coherentReview))
                PrototypeSmokeTests.ConfigureCoherentGaitReview(soldier.Animator, coherentReview, transientGaitAssets);
        }
        var intent = new GameObject("Directional carry aim intent");
        var probe = new GameObject("Directional carry torso probe");
        var collider = probe.AddComponent<MeshCollider>();
        var posed = new Mesh();
        try
        {
            SkinnedMeshRenderer tunic = null;
            foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (renderer.name == "Tunic and long sleeves") tunic = renderer;
            Assert.That(tunic, Is.Not.Null);
            int[] torsoTriangles = TorsoTriangles(tunic);
            var weapon = VisibleRifleGeometry(soldier.Rifle);
            intent.transform.rotation = soldier.transform.rotation;
            float peakTwist = 0, peakBodyYaw = 0;
            string peakTwistContext = null;
            foreach (float speed in new[] { NraRifleman.WalkingSpeed, NraRifleman.JoggingSpeed })
            for (int direction = 0; direction < 8; direction++)
            {
                float angle = direction * 45 * Mathf.Deg2Rad;
                Vector3 velocity = soldier.transform.TransformDirection(
                    new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle))) * speed;
                for (int frame = 0; frame < 32; frame++)
                {
                    soldier.DriveCombat(1f / 30, velocity, false, intent.transform);
                    yield return null;
                    string context = $"speed {speed:F2}, direction {direction * 45}, frame {frame}";
                    Animator body = soldier.Animator;
                    Vector3 hipAxis = Vector3.ProjectOnPlane(
                        body.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position -
                        body.GetBoneTransform(HumanBodyBones.RightUpperLeg).position, soldier.transform.up);
                    Vector3 shoulderAxis = Vector3.ProjectOnPlane(
                        body.GetBoneTransform(HumanBodyBones.LeftUpperArm).position -
                        body.GetBoneTransform(HumanBodyBones.RightUpperArm).position, soldier.transform.up);
                    float twist = Mathf.Abs(Vector3.SignedAngle(hipAxis, shoulderAxis, soldier.transform.up));
                    if (twist > peakTwist) { peakTwist = twist; peakTwistContext = context; }
                    peakBodyYaw = Mathf.Max(peakBodyYaw,
                        Mathf.Abs(Vector3.SignedAngle(-soldier.transform.right, shoulderAxis, soldier.transform.up)));
                    if (frame < 16) continue;
                    Assert.That(Vector3.Distance(soldier.RightHand.position, soldier.RightGrip), Is.LessThan(0.025f), context);
                    Assert.That(Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip), Is.LessThan(0.025f), context);
                    Assert.That(RifleCrossesTorso(tunic, collider, posed, torsoTriangles, weapon,
                        out string part, out Vector3 contact), Is.False,
                        $"{context}: {part} at {soldier.transform.InverseTransformPoint(contact):F3}");
                }
            }
            Debug.Log($"DIRECTIONAL CARRY: peak shoulder-to-hip twist {peakTwist:F2}deg ({peakTwistContext}), " +
                $"shoulder yaw relative to heading {peakBodyYaw:F2}deg.");
            Assert.That(peakTwist, Is.LessThan(40), "Directional movement should not visibly twist the torso.");
            Assert.That(peakBodyYaw, Is.LessThan(45), "Directional movement should not turn the torso away from the heading.");
        }
        finally
        {
            Object.Destroy(posed);
            Object.Destroy(probe);
            Object.Destroy(intent);
            if (alternate != null)
            {
                Object.Destroy(alternate);
                study.Soldier.gameObject.SetActive(true);
            }
        }
    }

    [UnityTest]
    public IEnumerator CombatCarryTransitionsThroughMovementAimAndStances()
    {
        NraRifleman soldier = study.Soldier;
        var intent = new GameObject("Carry transition aim intent");
        Quaternion heading = soldier.transform.rotation;
        var phases = new[] {
            (name: "idle", speed: 0f, aiming: false, stance: Stance.Standing, frames: 20),
            (name: "start", speed: 2.7f, aiming: false, stance: Stance.Standing, frames: 30),
            (name: "turn", speed: 2.7f, aiming: false, stance: Stance.Standing, frames: 45),
            (name: "stop", speed: 0f, aiming: false, stance: Stance.Standing, frames: 30),
            (name: "aim", speed: 0f, aiming: true, stance: Stance.Standing, frames: 30),
            (name: "crouch", speed: 0.8f, aiming: false, stance: Stance.Crouching, frames: 30),
            (name: "prone", speed: 0.35f, aiming: false, stance: Stance.Prone, frames: 30),
            (name: "stand", speed: 0f, aiming: false, stance: Stance.Standing, frames: 30)
        };
        Vector3? previousPosition = null;
        Quaternion previousRotation = Quaternion.identity;
        float maxPositionStep = 0, maxRotationStep = 0, maxGripGap = 0;
        string positionPhase = null, rotationPhase = null, gripPhase = null;
        try
        {
            foreach (var phase in phases)
            {
                float phasePosition = 0, phaseRotation = 0;
                for (int frame = 0; frame < phase.frames; frame++)
                {
                    if (phase.name == "turn")
                        soldier.transform.rotation *= Quaternion.Euler(0, 1, 0);
                    intent.transform.rotation = soldier.transform.rotation;
                    soldier.DriveCombat(1f / 60, phase.speed, phase.aiming, intent.transform, phase.stance);
                    yield return null;
                    Vector3 position = soldier.transform.InverseTransformPoint(soldier.Rifle.position);
                    Quaternion rotation = Quaternion.Inverse(soldier.transform.rotation) * soldier.Rifle.rotation;
                    if (previousPosition.HasValue)
                    {
                        float positionStep = Vector3.Distance(previousPosition.Value, position);
                        float rotationStep = Quaternion.Angle(previousRotation, rotation);
                        phasePosition = Mathf.Max(phasePosition, positionStep);
                        phaseRotation = Mathf.Max(phaseRotation, rotationStep);
                        if (positionStep > maxPositionStep) { maxPositionStep = positionStep; positionPhase = phase.name; }
                        if (rotationStep > maxRotationStep) { maxRotationStep = rotationStep; rotationPhase = phase.name; }
                    }
                    previousPosition = position;
                    previousRotation = rotation;
                    float gap = Mathf.Max(Vector3.Distance(soldier.RightHand.position, soldier.RightGrip),
                        Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip));
                    if (gap > maxGripGap) { maxGripGap = gap; gripPhase = phase.name; }
                }
                Debug.Log($"COMBAT CARRY {phase.name}: peak step {phasePosition:F3}m/{phaseRotation:F1}deg.");
                if (phase.name == "stop")
                    Assert.That(phasePosition, Is.LessThan(0.08f),
                        "A standing stop should not snap the carried rifle to the idle pose.");
            }
            Debug.Log($"COMBAT CARRY TRANSITIONS: largest frame position {maxPositionStep:F3}m ({positionPhase}), " +
                $"rotation {maxRotationStep:F1}deg ({rotationPhase}), grip gap {maxGripGap:F3}m ({gripPhase}).");
            Assert.That(maxGripGap, Is.LessThan(0.035f));
        }
        finally
        {
            soldier.transform.rotation = heading;
            Object.Destroy(intent);
        }
    }

    private static int[] TorsoTriangles(SkinnedMeshRenderer tunic)
    {
        BoneWeight[] weights = tunic.sharedMesh.boneWeights;
        bool IsTorso(int index)
        {
            BoneWeight weight = weights[index];
            foreach ((int bone, float amount) in new[] { (weight.boneIndex0, weight.weight0), (weight.boneIndex1, weight.weight1),
                (weight.boneIndex2, weight.weight2), (weight.boneIndex3, weight.weight3) })
                if (amount > 0 && !tunic.bones[bone].name.Contains("Spine") && !tunic.bones[bone].name.EndsWith(" Pelvis")) return false;
            return true;
        }
        var triangles = new List<int>();
        int[] source = tunic.sharedMesh.triangles;
        for (int i = 0; i < source.Length; i += 3)
            if (IsTorso(source[i]) && IsTorso(source[i + 1]) && IsTorso(source[i + 2]))
                triangles.AddRange(new[] { source[i], source[i + 1], source[i + 2] });
        Assert.That(triangles.Count, Is.GreaterThan(0));
        return triangles.ToArray();
    }

    private static List<(Transform transform, Vector3[] vertices, int[] triangles)> VisibleRifleGeometry(Transform rifle)
    {
        var weapon = new List<(Transform transform, Vector3[] vertices, int[] triangles)>();
        foreach (MeshFilter filter in rifle.GetComponentsInChildren<MeshFilter>())
            if (filter.GetComponent<MeshRenderer>().enabled)
                weapon.Add((filter.transform, filter.sharedMesh.vertices, filter.sharedMesh.triangles));
        Assert.That(weapon.Count, Is.GreaterThan(0));
        return weapon;
    }

    private static bool RifleCrossesTorso(SkinnedMeshRenderer tunic, MeshCollider collider, Mesh posed,
        int[] torsoTriangles, List<(Transform transform, Vector3[] vertices, int[] triangles)> weapon,
        out string partName, out Vector3 point)
    {
        collider.sharedMesh = null;
        tunic.BakeMesh(posed, false);
        Vector3[] body = posed.vertices;
        for (int i = 0; i < body.Length; i++) body[i] = tunic.transform.TransformPoint(body[i]);
        posed.vertices = body;
        posed.triangles = torsoTriangles;
        collider.sharedMesh = posed;
        foreach (var part in weapon)
            for (int triangle = 0; triangle < part.triangles.Length; triangle += 3)
                for (int edge = 0; edge < 3; edge++)
                {
                    Vector3 a = part.transform.TransformPoint(part.vertices[part.triangles[triangle + edge]]);
                    Vector3 b = part.transform.TransformPoint(part.vertices[part.triangles[triangle + (edge + 1) % 3]]);
                    float distance = Vector3.Distance(a, b);
                    if (distance < 0.00001f) continue;
                    if (collider.Raycast(new Ray(a, (b - a) / distance), out RaycastHit contact, distance) ||
                        collider.Raycast(new Ray(b, (a - b) / distance), out contact, distance))
                    {
                        partName = part.transform.name;
                        point = contact.point;
                        return true;
                    }
                }
        partName = null;
        point = Vector3.zero;
        return false;
    }

    [UnityTest]
    public IEnumerator HiddenScalpStaysInsideTheActualHelmetDuringAiming(
        [Values(false, true)] bool opposing, [Values(false, true)] bool aiming)
    {
        NraRifleman soldier = study.Soldier;
        GameObject alternate = null;
        if (opposing)
        {
            alternate = Object.Instantiate(Resources.Load<GameObject>("Characters/OpposingRifleman"),
                soldier.transform.position, soldier.transform.rotation);
            soldier.gameObject.SetActive(false);
            soldier = alternate.GetComponent<NraRifleman>();
            soldier.Initialize(study.GetComponent<PrototypeArt>());
        }
        SkinnedMeshRenderer skin = null, helmet = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (renderer.name == "Licensed human skin") skin = renderer;
            if (renderer.name == (opposing ? "Type 90 inspired helmet" : "M1935 helmet shell")) helmet = renderer;
        }
        Assert.That(skin, Is.Not.Null);
        Assert.That(helmet, Is.Not.Null);
        var skinMesh = new Mesh();
        var helmetMesh = new Mesh();
        try
        {
            float worst = float.NegativeInfinity;
            Vector3 worstRest = Vector3.zero;
            int checkedVertices = 0;
            foreach (float phase in new[] { 0f, 0.35f, 0.7f })
            {
                soldier.Animator.Play("Locomotion", 0, phase);
                soldier.Animator.Update(0);
                soldier.SetAiming(aiming);
                soldier.AdvancePose(1);
                skin.BakeMesh(skinMesh, false);
                helmet.BakeMesh(helmetMesh, false);
                Vector3[] shell = helmetMesh.vertices;
                var bounds = new Bounds();
                for (int i = 0; i < shell.Length; i++)
                {
                    shell[i] = soldier.transform.InverseTransformPoint(helmet.transform.TransformPoint(shell[i]));
                    if (i == 0) bounds = new Bounds(shell[i], Vector3.zero);
                    else bounds.Encapsulate(shell[i]);
                }
                int[] triangles = helmetMesh.triangles;
                Vector3[] posed = skinMesh.vertices, reference = skin.sharedMesh.vertices;
                for (int i = 0; i < posed.Length; i++)
                {
                    Vector3 rest = soldier.transform.InverseTransformPoint(skin.transform.TransformPoint(reference[i]));
                    if (rest.y <= 1.66f) continue;
                    Vector3 point = soldier.transform.InverseTransformPoint(skin.transform.TransformPoint(posed[i]));
                    Vector3 offset = point - bounds.center;
                    float surface = float.PositiveInfinity;
                    for (int t = 0; t < triangles.Length; t += 3)
                        surface = Mathf.Min(surface, HelmetRayDistance(bounds.center, offset.normalized,
                            shell[triangles[t]], shell[triangles[t + 1]], shell[triangles[t + 2]]));
                    if (float.IsInfinity(surface) && rest.y <= 1.735f) continue;
                    Assert.That(float.IsInfinity(surface), Is.False, "The crown ray must intersect the actual helmet shell.");
                    if (offset.magnitude - surface > worst)
                    {
                        worst = offset.magnitude - surface;
                        worstRest = rest;
                    }
                    checkedVertices++;
                }
                yield return null;
            }
            Assert.That(checkedVertices, Is.GreaterThan(0));
            Debug.Log($"HELMET SCALP ({(opposing ? "opposing" : "NRA")}, aim {aiming}): {checkedVertices} posed cap vertices; worst inner-shell residual {worst * 1000:F2}mm at rest {worstRest:F4}.");
            Assert.That(worst, Is.LessThanOrEqualTo(-0.001f),
                "Hidden scalp must stay at least 1mm inside actual helmet triangles, not merely below its crown.");
            Transform head = soldier.Animator.GetBoneTransform(HumanBodyBones.Head);
            Camera.main.transform.position = head.position + soldier.transform.right * 0.55f +
                soldier.transform.forward * 0.55f + Vector3.up * 0.15f;
            Camera.main.transform.LookAt(head.position + Vector3.up * 0.09f);
            yield return null;
            PrototypeSmokeTests.SaveRifleView($"helmet-fit-{(opposing ? "opposing" : "nra")}-{(aiming ? "aim" : "idle")}");
        }
        finally
        {
            Object.Destroy(skinMesh);
            Object.Destroy(helmetMesh);
            if (alternate != null) Object.Destroy(alternate);
        }
    }

    private static float HelmetRayDistance(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 edge1 = b - a, edge2 = c - a;
        Vector3 cross = Vector3.Cross(direction, edge2);
        float determinant = Vector3.Dot(edge1, cross);
        if (Mathf.Abs(determinant) < 0.00000001f) return float.PositiveInfinity;
        float inverse = 1 / determinant;
        Vector3 start = origin - a;
        float u = Vector3.Dot(start, cross) * inverse;
        if (u < 0 || u > 1) return float.PositiveInfinity;
        Vector3 q = Vector3.Cross(start, edge1);
        float v = Vector3.Dot(direction, q) * inverse;
        if (v < 0 || u + v > 1) return float.PositiveInfinity;
        float distance = Vector3.Dot(edge2, q) * inverse;
        return distance > 0 ? distance : float.PositiveInfinity;
    }

    [UnityTest]
    public IEnumerator DressedHumanoidHasHumanScaleAndNoOriginalModernEquipment()
    {
        NraRifleman soldier = study.Soldier;
        Assert.That(soldier.Animator.isHuman, Is.True);
        Assert.That(soldier.Animator.avatar.isValid, Is.True);
        Vector3 head = soldier.transform.InverseTransformPoint(soldier.Animator.GetBoneTransform(HumanBodyBones.Head).position);
        Assert.That(head.y, Is.InRange(1.45f, 1.75f));
        float min = float.MaxValue, max = float.MinValue;
        var measurements = new StringBuilder();
        var baked = new Mesh();
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Assert.That(renderer.enabled, Is.True);
            Assert.That(renderer.bones.Length, Is.EqualTo(renderer.sharedMesh.bindposes.Length));
            foreach (Material material in renderer.sharedMaterials)
            {
                Assert.That(material.name.StartsWith("sm024_"), Is.False,
                    "No original modern body/helmet/equipment material should survive the wardrobe replacement.");
                Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
            }
            renderer.BakeMesh(baked, false);
            float partMin = float.MaxValue, partMax = float.MinValue;
            foreach (Vector3 vertex in baked.vertices)
            {
                Vector3 p = soldier.transform.InverseTransformPoint(renderer.transform.TransformPoint(vertex));
                Assert.That(float.IsNaN(p.y) || float.IsInfinity(p.y), Is.False);
                min = Mathf.Min(min, p.y);
                max = Mathf.Max(max, p.y);
                partMin = Mathf.Min(partMin, p.y);
                partMax = Mathf.Max(partMax, p.y);
                if (renderer.name == "Licensed human skin" && p.y > head.y + 0.09f)
                    Assert.That(p.z - head.z, Is.LessThan(0.145f), "The original camouflage visor must not remain under the steel helmet.");
            }
            measurements.AppendLine($"{renderer.name}: {partMin:F4}..{partMax:F4}");
            if (renderer.name == "Licensed human skin")
                Assert.That(partMax, Is.LessThan(1.79f), "Hidden donor hair/scalp must not stick through the helmet crown.");
            if (renderer.name == "M1935 helmet shell")
            {
                Vector3 size = renderer.sharedMesh.bounds.size;
                Assert.That(size.x, Is.InRange(0.22f, 0.24f), "The M1935 must not retain the oversized bowl silhouette.");
                Assert.That(size.z, Is.InRange(0.28f, 0.30f));
                Assert.That(size.y, Is.InRange(0.15f, 0.18f), "The sides and rear need a deeper protective skirt.");
            }
            if (renderer.name == "Period trousers")
                Assert.That(partMin, Is.GreaterThan(0.35f), "Trouser cuffs must tuck into the wraps instead of hiding them down to the shoes.");
            if (renderer.name == "Cloth leg wraps")
                Assert.That(partMax, Is.LessThan(0.6f), "Regenerated wraps must follow the calves, not a stale upper-body bone index.");
            if (renderer.name == "Layered shoe soles")
                Assert.That(partMax, Is.LessThan(0.2f), "Regenerated shoes must remain attached to the feet.");
        }
        Object.Destroy(baked);
        Assert.That(max - min, Is.InRange(1.65f, 1.95f), measurements.ToString());
        Assert.That(min, Is.InRange(-0.06f, 0.08f), "Shoes must start at ground level, not float above it.");
        for (int view = 0; view < NraSoldierStudy.ReviewViewCount; view++)
        {
            study.ShowViewpoint(view);
            bool blocked = Physics.Linecast(Camera.main.transform.position,
                soldier.transform.position + Vector3.up * 1.35f, out RaycastHit hit);
            Assert.That(blocked, Is.False, $"Character camera {view} must not look through {hit.collider?.name}.");
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator ShoulderingBlendsWithoutDriftAndSeatsTheStockOnTheActualTunic()
    {
        NraRifleman soldier = study.Soldier;
        study.SetMotion(RiflemanMotion.Idle);
        soldier.Animator.Play("Locomotion", 0, 0.2f);
        soldier.Animator.Update(0);
        soldier.AdvancePose(0);
        Vector3 carry = soldier.Rifle.position;
        Quaternion carryRotation = soldier.Rifle.rotation;
        Vector3 previous = carry;
        Quaternion previousRotation = carryRotation;
        soldier.SetAiming(true);
        for (int frame = 0; frame < 24; frame++)
        {
            soldier.Animator.Update(1f / 60);
            soldier.AdvancePose(1f / 60);
            Assert.That(Vector3.Distance(previous, soldier.Rifle.position), Is.LessThan(0.06f),
                $"Shouldering frame {frame} must not teleport the rifle.");
            Assert.That(Quaternion.Angle(previousRotation, soldier.Rifle.rotation), Is.LessThan(8),
                $"Shouldering frame {frame} must not snap its heading.");
            previous = soldier.Rifle.position;
            previousRotation = soldier.Rifle.rotation;
        }
        Assert.That(Vector3.Angle(soldier.Rifle.forward, soldier.transform.forward), Is.LessThan(3),
            "Wrist correction must not turn a shouldered rifle away from its intended aim.");
        Assert.That(Vector3.Distance(soldier.RightHand.position, soldier.RightGrip), Is.LessThan(0.015f));
        Assert.That(Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip), Is.LessThan(0.015f));
        Transform middle = soldier.Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        Transform elbow = soldier.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        float wrist = Vector3.Angle(soldier.RightHand.position - elbow.position,
            middle.position - soldier.RightHand.position);
        Assert.That(wrist, Is.LessThan(55), "Shouldering must preserve a natural wrist rather than rotating the barrel.");
        var probe = new GameObject("Shouldered stock contact probe");
        var posed = new Mesh();
        try
        {
            SkinnedMeshRenderer tunic = null;
            foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (renderer.name == "Tunic and long sleeves") tunic = renderer;
            Assert.That(tunic, Is.Not.Null);
            tunic.BakeMesh(posed, false);
            Vector3[] vertices = posed.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = tunic.transform.TransformPoint(vertices[i]);
            posed.vertices = vertices;
            var collider = probe.AddComponent<MeshCollider>();
            collider.sharedMesh = posed;
            int contacts = 0;
            float clearance = float.PositiveInfinity;
            foreach (MeshFilter filter in soldier.Rifle.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = filter.transform.TransformPoint(vertex);
                    if (soldier.Rifle.InverseTransformPoint(point).z > -0.4235f) continue;
                    if (!collider.Raycast(new Ray(point + soldier.Rifle.forward * 0.25f,
                        -soldier.Rifle.forward), out RaycastHit contact, 0.6f)) continue;
                    contacts++;
                    clearance = Mathf.Min(clearance, Vector3.Dot(point - contact.point, soldier.Rifle.forward));
                }
            Assert.That(contacts, Is.GreaterThan(0),
                "The rendered butt plate must meet actual posed clothing, not merely a shoulder-bone offset.");
            Debug.Log($"SHOULDER FIT: closest actual butt-plate clearance {clearance:F4}m from {contacts} contacts, wrist {wrist:F3}deg.");
            Assert.That(clearance, Is.InRange(-0.004f, 0.01f),
                "The actual butt plate must neither bury into the shoulder nor float away from it.");
        }
        finally { Object.Destroy(probe); Object.Destroy(posed); }
        for (int i = 0; i < 100; i++) soldier.AdvancePose(0);
        Assert.That(Vector3.Distance(previous, soldier.Rifle.position), Is.LessThan(0.0001f));
        Assert.That(Quaternion.Angle(previousRotation, soldier.Rifle.rotation), Is.LessThan(0.01f));
        for (int i = 0; i < 5; i++)
        {
            soldier.Animator.Update(0);
            soldier.AdvancePose(0);
        }
        Assert.That(Vector3.Distance(previous, soldier.Rifle.position), Is.LessThan(0.0001f),
            "Re-evaluating the animator must not accumulate the neck/clavicle isolation offsets.");
        soldier.SetAiming(false);
        for (int i = 0; i < 24; i++)
        {
            soldier.Animator.Update(1f / 60);
            soldier.AdvancePose(1f / 60);
        }
        soldier.Animator.Play("Locomotion", 0, 0.2f);
        soldier.Animator.Update(0);
        soldier.AdvancePose(0);
        Assert.That(Vector3.Distance(carry, soldier.Rifle.position), Is.LessThan(0.002f));
        Assert.That(Quaternion.Angle(carryRotation, soldier.Rifle.rotation), Is.LessThan(0.2f));
        yield return null;
    }

    [UnityTest]
    public IEnumerator ShoulderingAlignsTheActualEyeSkinWithTheIronSights(
        [ValueSource(nameof(AimIdlePhases))] float phase)
    {
        NraRifleman soldier = study.Soldier;
        soldier.Animator.Play("Locomotion", 0, phase);
        soldier.Animator.Update(0);
        Transform head = soldier.Animator.GetBoneTransform(HumanBodyBones.Head);
        Transform neck = soldier.Animator.GetBoneTransform(HumanBodyBones.Neck);
        Vector3 headUp = head.InverseTransformDirection(soldier.transform.up);
        Vector3 neckUp = neck.InverseTransformDirection(soldier.transform.up);
        Transform actualEye = System.Array.Find(head.GetComponentsInChildren<Transform>(), b => b.name.EndsWith(" REye"));
        Quaternion eyeRest = actualEye.localRotation;
        soldier.SetAiming(true);
        soldier.AdvancePose(1);
        SkinnedMeshRenderer face = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Licensed human skin") face = renderer;
        Assert.That(face, Is.Not.Null);
        int eye = System.Array.FindIndex(face.bones, bone => bone.name.EndsWith(" REye"));
        Assert.That(eye, Is.GreaterThanOrEqualTo(0), "Use the existing facial rig, not an invented eye location.");
        var posed = new Mesh();
        try
        {
            face.BakeMesh(posed, false);
            Vector3 center = Vector3.zero;
            int count = 0;
            Vector3[] skin = posed.vertices;
            BoneWeight[] weights = face.sharedMesh.boneWeights;
            var bounds = new Bounds();
            for (int i = 0; i < skin.Length; i++)
            {
                BoneWeight w = weights[i];
                float amount = (w.boneIndex0 == eye ? w.weight0 : 0) + (w.boneIndex1 == eye ? w.weight1 : 0) +
                    (w.boneIndex2 == eye ? w.weight2 : 0) + (w.boneIndex3 == eye ? w.weight3 : 0);
                if (amount < 0.5f) continue;
                Vector3 point = soldier.Rifle.InverseTransformPoint(face.transform.TransformPoint(skin[i]));
                center += point;
                if (count++ == 0) bounds = new Bounds(point, Vector3.zero);
                else bounds.Encapsulate(point);
            }
            Assert.That(count, Is.GreaterThan(0), "The aiming landmark must include actual visible eye skin.");
            center /= count;
            Debug.Log($"AIM EYE: {count} posed eye vertices, center {center:F4}, bounds {bounds.size:F4} rifle-local; " +
                $"rig eye {soldier.Rifle.InverseTransformPoint(face.bones[eye].position):F4}.");
            int cheek = System.Array.FindIndex(face.bones, bone => bone.name.EndsWith(" RCheek"));
            Assert.That(cheek, Is.GreaterThanOrEqualTo(0));
            var wood = RifleWoodSurface(soldier.Rifle);
            float closestCheek = float.PositiveInfinity, deepest = 0;
            Vector3 deepestPoint = Vector3.zero;
            string deepestBone = "";
            int cheekVertices = 0;
            for (int i = 0; i < skin.Length; i++)
            {
                Vector3 point = soldier.Rifle.InverseTransformPoint(face.transform.TransformPoint(skin[i]));
                float clearance = WoodClearance(point, wood);
                if (clearance < deepest)
                {
                    deepest = clearance;
                    deepestPoint = point;
                    deepestBone = face.bones[weights[i].boneIndex0].name;
                }
                BoneWeight w = weights[i];
                float amount = (w.boneIndex0 == cheek ? w.weight0 : 0) + (w.boneIndex1 == cheek ? w.weight1 : 0) +
                    (w.boneIndex2 == cheek ? w.weight2 : 0) + (w.boneIndex3 == cheek ? w.weight3 : 0);
                if (amount < 0.1f) continue;
                cheekVertices++;
                closestCheek = Mathf.Min(closestCheek, Mathf.Abs(clearance));
            }
            Assert.That(cheekVertices, Is.GreaterThan(0), "Cheek contact must use actual cheek-weighted face skin.");
            Debug.Log($"AIM CHEEK: {cheekVertices} cheek vertices, closest wood gap {closestCheek:F4}m, " +
                $"deepest face penetration {deepest:F4}m at {deepestPoint:F4}, bone {deepestBone}.");
            Assert.That(Mathf.Abs(center.x), Is.LessThan(0.004f), "The actual right eye must line up laterally with the sights.");
            Assert.That(Mathf.Abs(center.y - 0.04f), Is.LessThan(0.004f), "The eye must reach the actual iron-sight height.");
            Assert.That(center.z, Is.LessThan(-0.1f), "The eye must remain behind the receiver and rear sight.");
            Assert.That(deepest, Is.GreaterThanOrEqualTo(-0.003f), "The stock must not cut through the face.");
            Assert.That(closestCheek, Is.LessThan(0.015f), "The cheek must reach the stock, not float above it.");
            float gaze = Quaternion.Angle(eyeRest, actualEye.localRotation);
            float bend = Vector3.Angle(head.TransformDirection(headUp), neck.TransformDirection(neckUp));
            Debug.Log($"AIM ANATOMY: ocular rotation {gaze:F2}deg, neck/head bend {bend:F2}deg.");
            Assert.That(gaze, Is.LessThanOrEqualTo(35), "Eye alignment must not depend on excessive ocular rotation.");
            Assert.That(bend, Is.LessThanOrEqualTo(45), "Eye alignment must not over-bend the cervical joints.");
        }
        finally { Object.Destroy(posed); }
        yield return null;
    }

    [UnityTest]
    public IEnumerator ShoulderingKeepsTheFaceClearWhileLoweringAndCancellingIntoMotion()
    {
        NraRifleman soldier = study.Soldier;
        SkinnedMeshRenderer face = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Licensed human skin") face = renderer;
        Assert.That(face, Is.Not.Null);
        var wood = RifleWoodSurface(soldier.Rifle);
        var posed = new Mesh();
        int samples = 0;
        void Step(string context)
        {
            Vector3 previous = soldier.Rifle.position;
            soldier.Animator.Update(1f / 60);
            soldier.AdvancePose(1f / 60);
            Assert.That(Vector3.Distance(previous, soldier.Rifle.position), Is.LessThan(0.06f),
                $"{context}: cancelling aim must not snap the rifle.");
            face.BakeMesh(posed, false);
            float deepest = 0;
            foreach (Vector3 vertex in posed.vertices)
                deepest = Mathf.Min(deepest, WoodClearance(
                    soldier.Rifle.InverseTransformPoint(face.transform.TransformPoint(vertex)), wood));
            Assert.That(deepest, Is.GreaterThanOrEqualTo(-0.003f),
                $"{context}: the transition must not sweep the stock through the face.");
            samples++;
        }
        try
        {
            soldier.SetAiming(true);
            for (int i = 0; i < 24; i++) Step($"raising {i}/23");
            soldier.SetAiming(false);
            for (int i = 0; i < 24; i++) Step($"lowering {i}/23");
            foreach (RiflemanMotion motion in new[] { RiflemanMotion.Walk, RiflemanMotion.Jog })
            {
                soldier.SetAiming(true);
                for (int i = 0; i < 24; i++) Step($"raising before {motion} {i}/23");
                soldier.SetMotion(motion);
                Assert.That(soldier.IsAiming, Is.False);
                for (int i = 0; i < 24; i++) Step($"{motion} cancellation {i}/23");
                Assert.That(soldier.AimBlend, Is.EqualTo(0));
            }
            soldier.SetAiming(true);
            for (int i = 0; i < 24; i++) Step($"raising before turn {i}/23");
            soldier.BeginTurn(soldier.transform.rotation * Quaternion.Euler(0, 90, 0));
            Assert.That(soldier.IsAiming, Is.False);
            for (int i = 0; i < 24; i++) Step($"turn cancellation {i}/23");
            Assert.That(soldier.AimBlend, Is.EqualTo(0));
            Debug.Log($"AIM TRANSITIONS: {samples} actual face/stock poses checked.");
        }
        finally { Object.Destroy(posed); }
        yield return null;
    }

    [UnityTest]
    public IEnumerator F6ShouldersAndLowersWithoutBreakingMotionAndViewKeys()
    {
        Keyboard previous = Keyboard.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            keyboard.MakeCurrent();
            study.enabled = true;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F6));
            for (int i = 0; i < 10 && !study.Soldier.IsAiming; i++) yield return null;
            Assert.That(study.Soldier.IsAiming, Is.True);
            Assert.That(study.Soldier.Motion, Is.EqualTo(RiflemanMotion.Idle));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Vector3 previousCamera = Camera.main.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F5));
            for (int i = 0; i < 10 && Camera.main.transform.position == previousCamera; i++) yield return null;
            Assert.That(Vector3.Distance(Camera.main.transform.position, previousCamera), Is.GreaterThan(0.1f));
            Assert.That(study.Soldier.IsAiming, Is.True, "Changing the review camera must preserve aiming.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F6));
            for (int i = 0; i < 10 && study.Soldier.IsAiming; i++) yield return null;
            Assert.That(study.Soldier.IsAiming, Is.False);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            study.SetAiming(true);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F4));
            for (int i = 0; i < 10 && study.Soldier.Motion == RiflemanMotion.Idle; i++) yield return null;
            Assert.That(study.Soldier.Motion, Is.EqualTo(RiflemanMotion.Walk));
            Assert.That(study.Soldier.IsAiming, Is.False, "Selecting patrol motion must lower the rifle.");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            if (previous != null && previous.added) previous.MakeCurrent();
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
        }
    }

    [UnityTest]
    public IEnumerator AimDetailCamerasFollowBothHandsAndRestoreTheCarryFraming(
        [ValueSource(nameof(AimDetailViews))] int view)
    {
        NraRifleman soldier = study.Soldier;
        Camera camera = Camera.main;
        float aspect = camera.aspect;
        study.enabled = true;
        study.ShowViewpoint(view);
        Vector3 carryPosition = camera.transform.position;
        Quaternion carryHeading = camera.transform.rotation;
        try
        {
            study.SetAiming(true);
            for (int frame = 0; frame < 24; frame++)
            {
                soldier.Animator.Update(1f / 60);
                soldier.AdvancePose(1f / 60);
                yield return null;
                foreach (float ratio in new[] { 4f / 3, 16f / 10, 16f / 9 })
                {
                    camera.aspect = ratio;
                    foreach (Transform hand in new[] { soldier.RightHand, soldier.LeftHand })
                        foreach (Transform bone in hand.GetComponentsInChildren<Transform>())
                        {
                            Vector3 point = camera.WorldToViewportPoint(bone.position);
                            string context = $"view {view}, frame {frame}, aspect {ratio}, {bone.name}";
                            Assert.That(point.z, Is.GreaterThan(camera.nearClipPlane), context);
                            Assert.That(point.x, Is.InRange(0.04f, 0.96f), context);
                            Assert.That(point.y, Is.InRange(0.04f, 0.96f), context);
                        }
                }
            }
            Assert.That(soldier.IsAiming, Is.True, "Reference review must not restart patrol during aim entry.");
            street.SetReferenceView(false);
            yield return null;
            Assert.That(street.ReferenceView, Is.False, "Aim framing must not take over the free-walk camera.");
            street.SetReferenceView(true);
            study.SetAiming(false);
            soldier.AdvancePose(1);
            yield return null;
            study.ShowViewpoint(view);
            Assert.That(Vector3.Distance(carryPosition, camera.transform.position), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(carryHeading, camera.transform.rotation), Is.LessThan(0.01f));
        }
        finally { camera.aspect = aspect; }
    }

    [UnityTest]
    public IEnumerator DetailCamerasRecenterPatrolWithoutStoppingTheAnimation()
    {
        NraRifleman soldier = study.Soldier;
        Vector3 origin = soldier.transform.position;
        Quaternion heading = soldier.transform.rotation;
        study.enabled = true;
        foreach (RiflemanMotion motion in new[] { RiflemanMotion.Walk, RiflemanMotion.Jog })
        {
            study.SetMotion(motion);
            for (int view = 1; view < NraSoldierStudy.ReviewViewCount; view++)
            {
                soldier.transform.SetPositionAndRotation(origin + Vector3.right * 1.8f, Quaternion.LookRotation(Vector3.right));
                study.ShowViewpoint(view);
                Assert.That(Vector3.Distance(soldier.transform.position, origin), Is.LessThan(0.001f),
                    $"Detail camera {view} must recenter a soldier that has already patrolled away.");
                Assert.That(Quaternion.Angle(soldier.transform.rotation, heading), Is.LessThan(0.1f));
                float phase = soldier.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                yield return new WaitForSeconds(0.2f);
                Assert.That(Vector3.Distance(soldier.transform.position, origin), Is.LessThan(0.001f),
                    "Detail review must animate in place instead of immediately walking out of the close-up.");
                Assert.That(soldier.Motion, Is.EqualTo(motion));
                Assert.That(soldier.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.GreaterThan(phase),
                    "Holding the root for a close-up must not freeze the locomotion animation.");
            }
        }
        study.enabled = false;
        yield return null;
    }

    [UnityTest]
    public IEnumerator HandReviewCameraContainsBothHandsThroughoutBlendedLocomotion()
    {
        NraRifleman soldier = study.Soldier;
        Camera camera = Camera.main;
        float speed = soldier.Animator.speed, aspect = camera.aspect;
        try
        {
            study.ShowViewpoint(3);
            soldier.Animator.speed = 0;
            Vector2 minimum = Vector2.one * float.MaxValue;
            Vector2 maximum = Vector2.one * float.MinValue;
            foreach (float blend in new[] { 0, 0.5f, 1, 1.5f, 2 })
                for (int sample = 0; sample < 8; sample++)
                {
                    soldier.Animator.SetFloat("Speed", blend);
                    soldier.Animator.Play("Locomotion", 0, sample / 8f);
                    soldier.Animator.Update(0);
                    yield return null;
                    foreach (float ratio in new[] { 4f / 3, 16f / 10, 16f / 9 })
                    {
                        camera.aspect = ratio;
                        foreach (Transform hand in new[] { soldier.RightHand, soldier.LeftHand })
                            foreach (Transform bone in hand.GetComponentsInChildren<Transform>())
                            {
                                Vector3 point = camera.WorldToViewportPoint(bone.position);
                                string pose = $"{bone.name}, blend {blend}, phase {sample}/8, aspect {ratio}";
                                Assert.That(point.z, Is.GreaterThan(camera.nearClipPlane), pose);
                                minimum = Vector2.Min(minimum, new Vector2(point.x, point.y));
                                maximum = Vector2.Max(maximum, new Vector2(point.x, point.y));
                            }
            Assert.That(minimum.x, Is.GreaterThanOrEqualTo(0.04f), $"Minimum {minimum:F4}, maximum {maximum:F4}");
            Assert.That(minimum.y, Is.GreaterThanOrEqualTo(0.04f), $"Minimum {minimum:F4}, maximum {maximum:F4}");
            Assert.That(maximum.x, Is.LessThanOrEqualTo(0.96f), $"Minimum {minimum:F4}, maximum {maximum:F4}");
            Assert.That(maximum.y, Is.LessThanOrEqualTo(0.96f), $"Minimum {minimum:F4}, maximum {maximum:F4}");
                    }
                }
        }
        finally
        {
            camera.aspect = aspect;
            soldier.Animator.speed = speed;
        }
    }

    [UnityTest]
    public IEnumerator TurnClipsHaveMeasuredRootYawAndSteppingFeet()
    {
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        Quaternion heading = soldier.transform.rotation;
        bool rootMotion = animator.applyRootMotion;
        float speed = animator.speed;
        try
        {
            animator.applyRootMotion = true;
            animator.speed = 1;
            foreach (var turn in new[] { (name: "TurnLeft90", yaw: -90f), (name: "TurnRight180", yaw: 180f),
                (name: "TurnRight90", yaw: 90f), (name: "TurnLeft180", yaw: -180f) })
            {
                Assert.That(animator.HasState(0, Animator.StringToHash(turn.name)), Is.True,
                    "The review controller must provide both turn directions.");
                soldier.transform.rotation = heading;
                animator.Play(turn.name, 0, 0);
                animator.Update(0);
                float length = animator.GetCurrentAnimatorStateInfo(0).length;
                Vector3 left = soldier.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position);
                float stepping = 0, yaw = 0;
                for (int frame = 0; frame < Mathf.CeilToInt(length * 60) + 1; frame++)
                {
                    animator.Update(1f / 60);
                    yaw += Mathf.DeltaAngle(0, animator.deltaRotation.eulerAngles.y);
                    Vector3 foot = soldier.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position);
                    stepping = Mathf.Max(stepping, Vector3.Distance(left, foot));
                }
                Debug.Log($"TURN CLIP {turn.name}: duration {length:F3}, root yaw {yaw:F2}, local foot travel {stepping:F3}m.");
                Assert.That(Mathf.Abs(yaw - turn.yaw), Is.LessThan(8), "Turn take must supply its real authored root rotation.");
                Assert.That(stepping, Is.GreaterThan(0.06f), "Turning must use stepping feet, not rotate a frozen standing pose.");
            }
        }
        finally
        {
            animator.applyRootMotion = rootMotion;
            animator.speed = speed;
            soldier.transform.rotation = heading;
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator AuthoredPatrolTurnsStayGroundedAndCameraSelectionCancelsThem()
    {
        NraRifleman soldier = study.Soldier;
        var baked = new Mesh();
        SkinnedMeshRenderer soles = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Layered shoe soles") soles = renderer;
        Assert.That(soles, Is.Not.Null);
        study.SetMotion(RiflemanMotion.Walk);
        Vector3 position = soldier.transform.position;
        try
        {
            foreach (var turn in new[] { (yaw: 90f, left: false), (yaw: -90f, left: false),
                (yaw: 0f, left: false), (yaw: 180f, left: true) })
            {
                soldier.BeginTurn(Quaternion.Euler(0, turn.yaw, 0), turn.left);
                float lowest = float.MaxValue, highest = float.MinValue;
                for (int frame = 0; frame < 210 && soldier.IsTurning; frame++)
                {
                    soldier.Animator.Update(1f / 60);
                    soles.BakeMesh(baked, false);
                    float clearance = float.MaxValue;
                    foreach (Vector3 vertex in baked.vertices)
                    {
                        Vector3 point = soles.transform.TransformPoint(vertex);
                        clearance = Mathf.Min(clearance, point.y - PrototypeArt.StreetHeight(point.x, point.z));
                    }
                    lowest = Mathf.Min(lowest, clearance);
                    highest = Mathf.Max(highest, clearance);
                    if (frame % 12 == 0) yield return null;
                }
                Debug.Log($"TURN GROUND {turn.yaw:F0}, prefer left {turn.left}: lower sole {lowest:F4}..{highest:F4}m.");
                Assert.That(soldier.IsTurning, Is.False, "The authored turn must finish rather than leave patrol stalled.");
                Assert.That(Quaternion.Angle(soldier.transform.rotation, Quaternion.Euler(0, turn.yaw, 0)), Is.LessThan(0.1f));
                Assert.That(Vector3.Distance(position, soldier.transform.position), Is.LessThan(0.001f));
                Assert.That(lowest, Is.GreaterThanOrEqualTo(-0.02f));
                Assert.That(highest, Is.LessThanOrEqualTo(0.05f), "A grounded turn must keep a shoe near the street.");
            }
            study.SetMotion(RiflemanMotion.Jog);
            study.MovePatrol(1f / 60);
            soldier.Animator.Update(0.5f);
            Assert.That(soldier.IsTurning, Is.True);
            study.ShowViewpoint(1);
            Quaternion reset = soldier.transform.rotation;
            yield return new WaitForSeconds(0.2f);
            Assert.That(soldier.IsTurning, Is.False);
            Assert.That(Quaternion.Angle(reset, soldier.transform.rotation), Is.LessThan(0.1f),
                "A cancelled root-motion turn must not rotate the recentered close-up.");
            Assert.That(soldier.Animator.GetFloat("Speed"), Is.EqualTo(2));
        }
        finally { Object.Destroy(baked); }
    }

    [UnityTest]
    public IEnumerator TurningSupportFeetDoNotSkateAcrossTheStreet()
    {
        NraRifleman soldier = study.Soldier;
        Animator animator = soldier.Animator;
        float speed = animator.speed;
        SkinnedMeshRenderer soles = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Layered shoe soles") soles = renderer;
        Assert.That(soles, Is.Not.Null);
        var baked = new Mesh();
        BoneWeight[] weights = soles.sharedMesh.boneWeights;
        Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        var sides = new int[weights.Length];
        for (int vertex = 0; vertex < sides.Length; vertex++)
            sides[vertex] = soles.bones[weights[vertex].boneIndex0] == leftFoot ? 0 : 1;
        try
        {
            animator.speed = 0;
            float worstSlide = 0, worstVerticalSpeed = 0;
            foreach (int frameRate in new[] { 30, 60, 120 })
            foreach (RiflemanMotion motion in new[] { RiflemanMotion.Walk, RiflemanMotion.Jog })
            foreach (int turn in new[] { 0, 1, 2 })
            {
                if (turn == 0) study.SetMotion(motion);
                float yaw = turn % 2 == 0 ? 90 : -90;
                for (int approach = 0; approach < frameRate * 8 && !soldier.IsTurning; approach++)
                {
                    study.MovePatrol(1f / frameRate);
                    if (soldier.IsTurning) break;
                    animator.speed = 1;
                    animator.Update(1f / frameRate);
                    animator.speed = 0;
                }
                Assert.That(soldier.IsTurning, Is.True, "The real patrol must reach its next turn.");
                Vector3 root = soldier.transform.position;
                soles.BakeMesh(baked, false);
                Vector3[] previous = baked.vertices;
                for (int vertex = 0; vertex < previous.Length; vertex++)
                    previous[vertex] = soles.transform.TransformPoint(previous[vertex]);
                var distance = new float[2];
                int plantedSamples = 0;
                int releaseFrame = -1;
                float largestSlide = 0, largestYaw = 0, largestVerticalSpeed = 0, yawTravel = 0;
                for (int frame = 0; frame < frameRate * 4; frame++)
                {
                    if (!soldier.IsTurning && releaseFrame < 0) releaseFrame = frame;
                    if (releaseFrame >= 0 && frame - releaseFrame >= Mathf.CeilToInt(frameRate * 0.4f)) break;
                    Quaternion heading = soldier.transform.rotation;
                    animator.speed = 1;
                    animator.Update(1f / frameRate);
                    animator.speed = 0;
                    largestYaw = Mathf.Max(largestYaw, Quaternion.Angle(heading, soldier.transform.rotation));
                    yawTravel += Mathf.DeltaAngle(heading.eulerAngles.y, soldier.transform.eulerAngles.y);
                    soles.BakeMesh(baked, false);
                    Vector3[] vertices = baked.vertices;
                    var contactTravel = new[] { float.MaxValue, float.MaxValue };
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        Vector3 point = soles.transform.TransformPoint(vertices[vertex]);
                        Vector3 delta = point - previous[vertex];
                        largestVerticalSpeed = Mathf.Max(largestVerticalSpeed, Mathf.Abs(delta.y) * frameRate);
                        float clearance = point.y - PrototypeArt.StreetHeight(point.x, point.z);
                        bool planted = clearance < 0.015f && Mathf.Abs(delta.y) * frameRate < 0.09f;
                        if (planted)
                        {
                            delta.y = 0;
                            int side = sides[vertex];
                            contactTravel[side] = Mathf.Min(contactTravel[side], delta.magnitude);
                            plantedSamples++;
                        }
                        previous[vertex] = point;
                    }
                    for (int side = 0; side < distance.Length; side++)
                    {
                        // A rolling or pivoting shoe only needs one stationary contact, not every sole vertex.
                        if (contactTravel[side] < float.MaxValue) distance[side] += contactTravel[side];
                        else distance[side] = 0;
                        largestSlide = Mathf.Max(largestSlide, distance[side]);
                    }
                    if (frame % 12 == 0) yield return null;
                }
                Debug.Log($"TURN SLIDE {motion} {frameRate}fps {yaw:F0}: minimum sole-contact episode travel {largestSlide:F4}m; root offset {soldier.transform.position - root:F4}; " +
                    $"largest heading step {largestYaw:F2}deg; vertical sole speed {largestVerticalSpeed:F3}m/s; planted samples {plantedSamples}.");
                Assert.That(plantedSamples, Is.GreaterThan(30), "The measurement needs actual low, vertically stable foot samples.");
                Assert.That(soldier.IsTurning, Is.False, "The complete turn and closing pair must finish.");
                Assert.That(yawTravel, Is.EqualTo(turn == 0 ? -90 : turn == 1 ? 180 : -180).Within(2),
                    "Patrol endpoint turns must alternate direction rather than always spin clockwise.");
                worstSlide = Mathf.Max(worstSlide, largestSlide);
                worstVerticalSpeed = Mathf.Max(worstVerticalSpeed, largestVerticalSpeed);
                Assert.That(largestYaw, Is.LessThan(5), "The turn must not end with a visible heading snap.");
            }
            Assert.That(worstSlide, Is.LessThan(0.04f), "A support foot must not skate more than 4cm in one grounded episode.");
            Assert.That(worstVerticalSpeed, Is.LessThan(1.25f), "Starting or releasing a closing step must not pop a shoe into the air.");
        }
        finally
        {
            animator.speed = speed;
            Object.Destroy(baked);
        }
    }

    [UnityTest]
    public IEnumerator PatrolBrakesBeforeTurningAndBuildsUpItsStride()
    {
        NraRifleman soldier = study.Soldier;
        Vector3 origin = soldier.transform.position;
        float worstCreep = 0;
        foreach (int frameRate in new[] { 30, 60, 120 })
        foreach (RiflemanMotion motion in new[] { RiflemanMotion.Walk, RiflemanMotion.Jog })
        {
            float seconds = 1f / frameRate;
            study.SetMotion(motion);
            int pivots = 0, traveling = 0, transitions = 0;
            int creeping = 0;
            float longestCreep = 0;
            float previousSpeed = 0;
            for (int frame = 0; frame < frameRate * 15; frame++)
            {
                Vector3 before = soldier.transform.position;
                Quaternion rotation = soldier.transform.rotation;
                study.MovePatrol(seconds);
                soldier.Animator.Update(seconds);
                Vector3 displacement = soldier.transform.position - before;
                displacement.y = 0;
                float actualSpeed = displacement.magnitude / seconds;
                creeping = actualSpeed > 0.0001f && actualSpeed < 0.2f ? creeping + 1 : 0;
                longestCreep = Mathf.Max(longestCreep, creeping * seconds);
                float blend = soldier.Animator.GetFloat("Speed");
                float animatedSpeed = blend <= 1 ? blend * 1.5f : Mathf.Lerp(1.5f, 3.15f, blend - 1);
                if (Quaternion.Angle(rotation, soldier.transform.rotation) > 0.1f)
                {
                    pivots++;
                    Assert.That(blend, Is.LessThan(0.1f), "Stationary patrol pivots must not play the full walking/running stride.");
                    Assert.That(actualSpeed, Is.LessThan(0.1f), "A pivot must not slide sideways.");
                }
                else if (actualSpeed > 0.15f)
                {
                    traveling++;
                    Assert.That(Mathf.Abs(animatedSpeed - actualSpeed), Is.LessThan(0.15f),
                        "The blended stride must follow the actual acceleration and braking speed.");
                    if (actualSpeed < soldier.TravelSpeed - 0.2f) transitions++;
                }
                Assert.That(Mathf.Abs(soldier.transform.position.x - origin.x), Is.LessThanOrEqualTo(1.801f));
                Assert.That(Mathf.Abs(soldier.transform.position.z - origin.z), Is.LessThan(0.001f));
                Assert.That(Mathf.Abs(actualSpeed - previousSpeed) / seconds, Is.LessThan(9.5f),
                    "Patrol must not jump instantly between rest and full travel speed.");
                previousSpeed = actualSpeed;
                if (frame % frameRate == 0) yield return null;
            }
            Assert.That(pivots, Is.GreaterThan(frameRate), $"{motion} at {frameRate}Hz must reach and turn at an endpoint, not stall.");
            Assert.That(traveling, Is.GreaterThan(frameRate * 3), $"{motion} at {frameRate}Hz must actually patrol.");
            Assert.That(transitions, Is.GreaterThan(frameRate / 2), $"{motion} at {frameRate}Hz must visibly accelerate and brake.");
            Debug.Log($"PATROL RHYTHM {motion} {frameRate}Hz: longest sub-0.2m/s approach {longestCreep:F3}s.");
            worstCreep = Mathf.Max(worstCreep, longestCreep);
        }
        Assert.That(worstCreep, Is.LessThan(0.5f),
            "The endpoint approach must settle into the turn, not crawl at a barely moving idle blend for seconds.");
    }

    [UnityTest]
    public IEnumerator FullBodyCameraContainsThePatrolAndRifle()
    {
        NraRifleman soldier = study.Soldier;
        Camera camera = Camera.main;
        Vector3 origin = soldier.transform.position;
        Quaternion heading = soldier.transform.rotation;
        float speed = soldier.Animator.speed, aspect = camera.aspect;
        var baked = new Mesh();
        try
        {
            study.ShowViewpoint(0);
            soldier.Animator.speed = 0;
            float overflow = 0;
            foreach (string state in new[] { "Locomotion", "TurnLeft90", "TurnRight180", "TurnRight90", "TurnLeft180" })
            foreach (RiflemanMotion motion in state == "Locomotion" ?
                new[] { RiflemanMotion.Walk, RiflemanMotion.Jog } : new[] { RiflemanMotion.Idle })
                foreach (float offset in new[] { -1.8f, 0, 1.8f })
                    foreach (float yaw in new[] { -90f, 0, 90f, 180f })
                        for (int sample = 0; sample < 4; sample++)
                        {
                            Vector3 position = origin + Vector3.right * offset;
                            position.y = PrototypeArt.StreetHeight(position.x, position.z) + 0.005f;
                            soldier.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
                            soldier.SetMotion(motion);
                            soldier.Animator.Play(state, 0, sample / 4f);
                            soldier.Animator.Update(0);
                            yield return null;
                            Bounds bounds = new Bounds(soldier.transform.position + Vector3.up, Vector3.zero);
                            foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
                            {
                                renderer.BakeMesh(baked, false);
                                foreach (Vector3 vertex in baked.vertices)
                                    bounds.Encapsulate(renderer.transform.TransformPoint(vertex));
                            }
                            foreach (MeshRenderer renderer in soldier.Rifle.GetComponentsInChildren<MeshRenderer>())
                                if (renderer.enabled) bounds.Encapsulate(renderer.bounds);
                            foreach (float ratio in new[] { 4f / 3, 16f / 10, 16f / 9 })
                            {
                                camera.aspect = ratio;
                                for (int corner = 0; corner < 8; corner++)
                                {
                                    Vector3 point = bounds.center + Vector3.Scale(bounds.extents,
                                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                                    Vector3 viewport = camera.WorldToViewportPoint(point);
                                    Assert.That(viewport.z, Is.GreaterThan(camera.nearClipPlane));
                                    overflow = Mathf.Max(overflow, 0.03f - viewport.x, viewport.x - 0.97f,
                                        0.03f - viewport.y, viewport.y - 0.97f);
                                }
                            }
                            Assert.That(Physics.Linecast(camera.transform.position,
                                bounds.center, out RaycastHit hit), Is.False,
                                $"Patrol camera must not look through {hit.collider?.name} at {offset:F1} m.");
                        }
            Assert.That(overflow, Is.LessThanOrEqualTo(0),
                "The full soldier and rifle need a 3% frame margin throughout patrol, including its endpoint turns.");
        }
        finally
        {
            camera.aspect = aspect;
            soldier.Animator.speed = speed;
            soldier.transform.SetPositionAndRotation(origin, heading);
            Object.Destroy(baked);
        }
    }

    [UnityTest]
    public IEnumerator RifleAndHandsStayClearOfChestDuringLocomotion()
    {
        NraRifleman soldier = study.Soldier;
        SkinnedMeshRenderer tunic = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Tunic and long sleeves") tunic = renderer;
        Assert.That(tunic, Is.Not.Null);
        int[] torsoTriangles = TorsoTriangles(tunic);
        var weapon = VisibleRifleGeometry(soldier.Rifle);
        var probe = new GameObject("Posed torso clearance probe");
        var collider = probe.AddComponent<MeshCollider>();
        var posed = new Mesh();
        float playbackSpeed = soldier.Animator.speed;
        var clearanceFailures = new List<string>();
        try
        {
            foreach (string state in new[] { "Locomotion", "TurnLeft90", "TurnRight180", "TurnRight90", "TurnLeft180",
                "Shouldering", "Lowering" })
            foreach (float blend in state == "Locomotion" ? new[] { 0f, 0.5f, 1f, 1.5f, 2f } : new[] { 0f })
            {
                bool aiming = state == "Shouldering" || state == "Lowering";
                soldier.Animator.speed = aiming ? 0 : playbackSpeed;
                var motion = (RiflemanMotion)Mathf.CeilToInt(blend);
                soldier.transform.position += Vector3.right * 1.8f;
                study.SetMotion(motion);
                study.ShowViewpoint(0);
                soldier.Animator.SetFloat("Speed", blend);
                soldier.Animator.Play(aiming ? "Locomotion" : state, 0, 0);
                Vector3 viewport = Camera.main.WorldToViewportPoint(soldier.transform.position + Vector3.up);
                Assert.That(viewport.x, Is.InRange(0.35f, 0.65f), "Choosing a pose must recenter the character after its patrol.");
                for (int sample = 0; sample < (state == "Locomotion" ? 12 : 24); sample++)
                {
                    if (aiming)
                    {
                        soldier.Animator.Play("Locomotion", 0, 0.2f);
                        soldier.Animator.Update(0);
                        soldier.SetAiming(false);
                        soldier.AdvancePose(1);
                        soldier.SetAiming(true);
                        if (state == "Lowering")
                        {
                            soldier.AdvancePose(1);
                            soldier.SetAiming(false);
                        }
                        soldier.AdvancePose(sample / 23f * NraRifleman.AimTransitionDuration);
                    }
                    yield return new WaitForSeconds(0.1f);
                    Assert.That(Vector3.Distance(soldier.RightHand.position, soldier.RightGrip), Is.LessThan(0.035f), motion.ToString());
                    Assert.That(Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip), Is.LessThan(0.035f), motion.ToString());
                    if (RifleCrossesTorso(tunic, collider, posed, torsoTriangles, weapon,
                        out string part, out Vector3 contact))
                    {
                        clearanceFailures.Add($"The rendered rifle crosses the posed tunic in {state}, blend {blend:F1}, sample {sample}; " +
                            $"part {part}, contact {soldier.Rifle.InverseTransformPoint(contact):F4} rifle-local, " +
                            $"{soldier.transform.InverseTransformPoint(contact):F4} body-local.");
                    }
                }
            }
            Assert.That(clearanceFailures.Count, Is.Zero, string.Join("\n", clearanceFailures));
        }
        finally { soldier.Animator.speed = playbackSpeed; Object.Destroy(probe); Object.Destroy(posed); }
    }

    [UnityTest]
    public IEnumerator FingertipsStayAtTheStockWithTheIndexOutsideTheTriggerGuard()
    {
        NraRifleman soldier = study.Soldier;
        SkinnedMeshRenderer hands = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Articulated hands") hands = renderer;
        Assert.That(hands, Is.Not.Null);
        var wood = RifleWoodSurface(soldier.Rifle);
        float Clearance(Vector3 point) => WoodClearance(point, wood);
        var tips = FingertipSkinVertices(hands);
        BoneWeight[] weights = hands.sharedMesh.boneWeights;
        var baked = new Mesh();
        float maximumWrist = 0, maximumElbow = 0, maximumCarryCorrection = 0;
        Vector3 carryPosition = soldier.Rifle.localPosition;
        Quaternion carryRotation = soldier.Rifle.localRotation;
        int sampleCount = 0;
        var fitFailures = new List<string>();
        float playbackSpeed = soldier.Animator.speed;
        try
        {
            soldier.Animator.speed = 0;
            foreach (string state in new[] { "Locomotion", "TurnLeft90", "TurnRight180", "TurnRight90", "TurnLeft180",
                "Shouldering", "Lowering" })
            foreach (float blend in state == "Locomotion" ? new[] { 0f, 0.5f, 1f, 1.5f, 2f } : new[] { 0f })
            {
                bool aiming = state == "Shouldering" || state == "Lowering";
                var motion = (RiflemanMotion)Mathf.CeilToInt(blend);
                soldier.SetMotion(motion);
                soldier.Animator.SetFloat("Speed", blend);
                for (int sample = 0; sample < 12; sample++)
                {
                    sampleCount++;
                    soldier.Animator.Play(aiming ? "Locomotion" : state, 0, aiming ? 0.2f : sample / 12f);
                    soldier.Animator.Update(0);
                    if (aiming)
                    {
                        soldier.SetAiming(false);
                        soldier.AdvancePose(1);
                        soldier.SetAiming(true);
                        if (state == "Lowering")
                        {
                            soldier.AdvancePose(1);
                            soldier.SetAiming(false);
                        }
                        soldier.AdvancePose(sample / 11f * NraRifleman.AimTransitionDuration);
                    }
                    yield return null;
                    if (!aiming)
                        maximumCarryCorrection = Mathf.Max(maximumCarryCorrection,
                            Quaternion.Angle(carryRotation, soldier.Rifle.localRotation));
                    hands.BakeMesh(baked, false);
                    Vector3[] skin = baked.vertices;
                    var measurements = new StringBuilder();
                    bool fitted = true;
                    foreach (var tip in tips)
                    {
                        Vector3 point = Vector3.zero;
                        foreach (int index in tip.indices) point += skin[index];
                        point = soldier.Rifle.InverseTransformPoint(hands.transform.TransformPoint(point / tip.indices.Count));
                        float signed = Clearance(point);
                        measurements.AppendLine($"{tip.name}: skin tip {point:F4}, stock clearance {signed:F4}m");
                        if (signed < -0.003f || signed > (tip.name.EndsWith("0") ? 0.018f : 0.014f)) fitted = false;
                        if (tip.name == "R1" && point.x < 0.022f) fitted = false;
                    }
                    float deepest = 0;
                    Vector3 worst = Vector3.zero;
                    int worstIndex = 0;
                    for (int vertex = 0; vertex < skin.Length; vertex++)
                    {
                        Vector3 point = soldier.Rifle.InverseTransformPoint(hands.transform.TransformPoint(skin[vertex]));
                        float signed = Clearance(point);
                        if (signed >= deepest) continue;
                        deepest = signed; worst = point; worstIndex = vertex;
                    }
                    measurements.AppendLine($"Deepest hand skin penetration {deepest:F4}m at {worst:F4}, bone {hands.bones[weights[worstIndex].boneIndex0].name}");
                    if (aiming)
                        measurements.AppendLine($"Shouldering grip errors R/L " +
                            $"{Vector3.Distance(soldier.RightHand.position, soldier.RightGrip):F4}/" +
                            $"{Vector3.Distance(soldier.LeftHand.position, soldier.LeftGrip):F4}m; thumb MCP " +
                            $"{soldier.Rifle.InverseTransformPoint(soldier.Animator.GetBoneTransform(HumanBodyBones.RightThumbProximal).position):F4}");
                    foreach (HumanBodyBones side in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                    {
                        Transform wrist = soldier.Animator.GetBoneTransform(side);
                        Transform middle = null;
                        string suffix = side == HumanBodyBones.LeftHand ? " L Finger2" : " R Finger2";
                        foreach (Transform joint in wrist.GetComponentsInChildren<Transform>())
                            if (joint.name.EndsWith(suffix)) middle = joint;
                        Assert.That(middle, Is.Not.Null, suffix);
                        float bend = Vector3.Angle(wrist.position - wrist.parent.position, middle.position - wrist.position);
                        maximumWrist = Mathf.Max(maximumWrist, bend);
                        measurements.AppendLine($"{side} wrist bend {bend:F2} degrees");
                        if (bend > 55) fitted = false;
                        if (side == HumanBodyBones.RightHand)
                        {
                            Transform upper = soldier.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                            Transform elbow = soldier.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                            float elevation = Vector3.Angle(-soldier.transform.up, elbow.position - upper.position);
                            if (!aiming) maximumElbow = Mathf.Max(maximumElbow, elevation);
                            measurements.AppendLine($"{(aiming ? "Shouldering" : "Carry")} elbow elevation {elevation:F2} degrees");
                            measurements.AppendLine($"Carry arm: shoulder {soldier.transform.InverseTransformPoint(upper.position):F5}, " +
                                $"elbow {soldier.transform.InverseTransformPoint(elbow.position):F5}, wrist {soldier.transform.InverseTransformPoint(wrist.position):F5}, " +
                                $"palm direction {soldier.transform.InverseTransformDirection((middle.position - wrist.position).normalized):F5}");
                            if (elevation > (aiming ? 100.2f : 65)) fitted = false;
                        }
                    }
                    if (deepest < -0.003f) fitted = false;
                    if (!fitted)
                        fitFailures.Add($"{state}, blend {blend:F1}, sample {sample}: hand skin/contact, wrist bend or carry elbow exceeds the fit tolerance.\n" +
                            $"Maximum wrist {maximumWrist:F2}, elbow {maximumElbow:F2} degrees.\n" + measurements);
                }
            }
            Assert.That(fitFailures.Count, Is.Zero, string.Join("\n", fitFailures));
            soldier.SetMotion(RiflemanMotion.Idle);
            soldier.Animator.Play("Locomotion", 0, 0);
            soldier.Animator.Update(0);
            yield return null;
            Assert.That(Vector3.Distance(carryPosition, soldier.Rifle.localPosition), Is.LessThan(0.00001f),
                "The mirrored-turn carry correction must not leave the accepted idle grip displaced.");
            Assert.That(Quaternion.Angle(carryRotation, soldier.Rifle.localRotation), Is.LessThan(0.01f),
                "Carry corrections must reset with the pose instead of accumulating.");
            Debug.Log($"RIFLEMAN FIT: maximum wrist bend {maximumWrist:F2}, carry elbow elevation {maximumElbow:F2}, " +
                $"carry correction {maximumCarryCorrection:F2} degrees across {sampleCount} normalized motion/blend/turn samples.");
        }
        finally { soldier.Animator.speed = playbackSpeed; Object.Destroy(baked); }
    }

    private static List<(string name, List<int> indices)> FingertipSkinVertices(SkinnedMeshRenderer hands)
    {
        var tips = new List<(string name, List<int> indices)>();
        Vector3[] restVertices = hands.sharedMesh.vertices;
        BoneWeight[] weights = hands.sharedMesh.boneWeights;
        foreach (string side in new[] { "L", "R" })
            for (int digit = 0; digit < 5; digit++)
            {
                string suffix = " " + side + " Finger" + digit + "2";
                int bone = System.Array.FindIndex(hands.bones, b => b.name.EndsWith(suffix));
                Assert.That(bone, Is.GreaterThanOrEqualTo(0), suffix);
                var candidates = new List<(int index, float x)>();
                float end = float.MaxValue;
                for (int i = 0; i < restVertices.Length; i++)
                {
                    BoneWeight w = weights[i];
                    float amount = (w.boneIndex0 == bone ? w.weight0 : 0) + (w.boneIndex1 == bone ? w.weight1 : 0) +
                        (w.boneIndex2 == bone ? w.weight2 : 0) + (w.boneIndex3 == bone ? w.weight3 : 0);
                    if (amount < 0.6f) continue;
                    float x = hands.sharedMesh.bindposes[bone].MultiplyPoint3x4(restVertices[i]).x;
                    candidates.Add((i, x));
                    end = Mathf.Min(end, x);
                }
                var indices = new List<int>();
                foreach (var vertex in candidates)
                    if (vertex.x < end + 0.003f) indices.Add(vertex.index);
                Assert.That(indices.Count, Is.GreaterThan(0), suffix + " needs real fingertip skin.");
                tips.Add((side + digit, indices));
            }
        return tips;
    }

    internal static List<(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Bounds bounds)> RifleWoodSurface(Transform rifle)
    {
        var wood = new List<(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Bounds bounds)>();
        foreach (MeshFilter filter in rifle.GetComponentsInChildren<MeshFilter>())
        {
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (!renderer.enabled || renderer.sharedMaterial.name != "Scanned worn rifle stock") continue;
            Vector3[] vertices = filter.sharedMesh.vertices;
            Matrix4x4 conversion = rifle.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = conversion.MultiplyPoint3x4(vertices[i]);
            int[] triangles = filter.sharedMesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (normal.sqrMagnitude < 0.5f) continue;
                var bounds = new Bounds(a, Vector3.zero);
                bounds.Encapsulate(b); bounds.Encapsulate(c);
                wood.Add((a, b, c, normal, bounds));
            }
        }
        Assert.That(wood.Count, Is.GreaterThan(0));
        return wood;
    }

    internal static float WoodClearance(Vector3 point,
        List<(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Bounds bounds)> wood) =>
        WoodContact(point, wood).clearance;

    internal static (float clearance, Vector3 point, Vector3 normal) WoodContact(Vector3 point,
        List<(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Bounds bounds)> wood)
    {
        float squared = float.MaxValue, signed = 0;
        Vector3 contact = Vector3.zero, normal = Vector3.zero;
        foreach (var face in wood)
        {
            if (face.bounds.SqrDistance(point) >= squared) continue;
            Vector3 closest = ClosestTrianglePoint(point, face.a, face.b, face.c);
            float d = (point - closest).sqrMagnitude;
            if (d >= squared) continue;
            squared = d;
            signed = Mathf.Sqrt(d) * Mathf.Sign(Vector3.Dot(point - closest, face.normal));
            contact = closest;
            normal = face.normal;
        }
        return (signed, contact, normal);
    }

    internal static Vector3 ClosestTrianglePoint(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;
        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
        float denominator = 1 / (va + vb + vc);
        return a + ab * (vb * denominator) + ac * (vc * denominator);
    }

    [UnityTest]
    public IEnumerator CollarTabsRemainSewnToTheAnimatedCollar()
    {
        SkinnedMeshRenderer collar = null, tabs = null;
        foreach (SkinnedMeshRenderer renderer in study.Soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (renderer.name == "Standing tunic collar") collar = renderer;
            if (renderer.name == "Sewn infantry collar tabs") tabs = renderer;
        }
        Assert.That(collar, Is.Not.Null);
        Assert.That(tabs, Is.Not.Null, "Collar patches must deform with the collar, not remain rigid blocks.");
        var probe = new GameObject("Animated collar fit probe");
        var collider = probe.AddComponent<MeshCollider>();
        var collarMesh = new Mesh();
        var tabMesh = new Mesh();
        Transform neck = study.Soldier.Animator.GetBoneTransform(HumanBodyBones.Neck);
        try
        {
            foreach (RiflemanMotion motion in new[] { RiflemanMotion.Idle, RiflemanMotion.Walk, RiflemanMotion.Jog })
            {
                study.Soldier.SetMotion(motion);
                yield return new WaitForSeconds(0.2f);
                Quaternion rest = neck.localRotation;
                foreach (float angle in new[] { -20f, 0, 20f })
                {
                    neck.localRotation = rest * Quaternion.Euler(0, angle, angle * 0.25f);
                    collider.sharedMesh = null;
                    collar.BakeMesh(collarMesh, false);
                    Vector3[] surface = collarMesh.vertices;
                    for (int i = 0; i < surface.Length; i++) surface[i] = collar.transform.TransformPoint(surface[i]);
                    collarMesh.vertices = surface;
                    collider.sharedMesh = collarMesh;
                    tabs.BakeMesh(tabMesh, false);
                    Vector3[] points = tabMesh.vertices, normals = tabMesh.normals;
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector3 point = tabs.transform.TransformPoint(points[i]);
                        Vector3 normal = tabs.transform.TransformDirection(normals[i]).normalized;
                        bool hits = collider.Raycast(new Ray(point + normal * 0.006f, -normal), out RaycastHit hit, 0.012f);
                        Assert.That(hits, Is.True, $"{motion}: collar patch vertex {i} must lie over actual collar cloth.");
                        Assert.That(hit.distance - 0.006f, Is.InRange(0.0003f, 0.0018f),
                            $"{motion}: collar patch vertex {i} must remain flush without penetrating or floating.");
                    }
                }
                neck.localRotation = rest;
            }
        }
        finally { Object.Destroy(probe); Object.Destroy(collarMesh); Object.Destroy(tabMesh); }
    }

    [UnityTest]
    public IEnumerator PatrolSpeedMatchesThePlantedStride()
    {
        NraRifleman soldier = study.Soldier;
        float speed = soldier.Animator.speed;
        try
        {
            soldier.Animator.speed = 0;
            float largestMismatch = 0;
            foreach (RiflemanMotion motion in new[] { RiflemanMotion.Walk, RiflemanMotion.Jog })
            {
                soldier.SetMotion(motion);
                var plantedSpeeds = new List<float>();
                foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                {
                    var positions = new Vector3[49];
                    float lowest = float.MaxValue;
                    float duration = 0;
                    for (int sample = 0; sample < positions.Length; sample++)
                    {
                        soldier.Animator.Play("Locomotion", 0, sample / 48f);
                        soldier.Animator.Update(0);
                        yield return null;
                        positions[sample] = soldier.transform.InverseTransformPoint(soldier.Animator.GetBoneTransform(bone).position);
                        lowest = Mathf.Min(lowest, positions[sample].y);
                        foreach (AnimatorClipInfo clip in soldier.Animator.GetCurrentAnimatorClipInfo(0))
                            if (clip.weight > 0.99f) duration = clip.clip.length;
                    }
                    Assert.That(duration, Is.GreaterThan(0), $"The pure {motion} clip must supply its real duration.");
                    for (int sample = 1; sample < positions.Length; sample++)
                        if (Mathf.Max(positions[sample - 1].y, positions[sample].y) < lowest + 0.02f)
                        {
                            float backward = -(positions[sample].z - positions[sample - 1].z) * 48 / duration;
                            if (backward > 0) plantedSpeeds.Add(backward);
                        }
                }
                Assert.That(plantedSpeeds.Count, Is.GreaterThanOrEqualTo(6), $"{motion}: {plantedSpeeds.Count} samples");
                plantedSpeeds.Sort();
                float measured = plantedSpeeds[plantedSpeeds.Count / 2];
                Debug.Log($"STRIDE SPEED {motion}: planted median {measured:F4} m/s; patrol {soldier.TravelSpeed:F4} m/s.");
                largestMismatch = Mathf.Max(largestMismatch, Mathf.Abs(measured - soldier.TravelSpeed));
            }
            Assert.That(largestMismatch, Is.LessThan(0.35f),
                "Patrol translation should follow the retargeted planted-foot stride instead of sliding across it.");
        }
        finally { soldier.Animator.speed = speed; }
    }

    [UnityTest, Timeout(360000)]
    public IEnumerator ShoeSolesRemainNearTheStreetThroughLocomotion()
    {
        NraRifleman soldier = study.Soldier;
        SkinnedMeshRenderer soles = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Layered shoe soles") soles = renderer;
        Assert.That(soles, Is.Not.Null);
        var baked = new Mesh();
        float speed = soldier.Animator.speed;
        Vector3 origin = soldier.transform.position;
        Quaternion heading = soldier.transform.rotation;
        try
        {
            soldier.Animator.speed = 0;
            foreach (float blend in new[] { 0f, 0.5f, 1f, 1.5f, 2f })
            {
                var motion = (RiflemanMotion)Mathf.CeilToInt(blend);
                float lowest = float.MaxValue, highest = float.MinValue;
                foreach (float offset in new[] { -1.8f, 0, 1.8f })
                    foreach (float yaw in new[] { -90f, 90f, 180f })
                    for (int sample = 0; sample < 24; sample++)
                    {
                        Vector3 position = origin + Vector3.right * offset;
                        position.y = PrototypeArt.StreetHeight(position.x, position.z) + 0.005f;
                        soldier.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
                        soldier.SetMotion(motion);
                        soldier.Animator.SetFloat("Speed", blend);
                        soldier.Animator.Play("Locomotion", 0, sample / 24f);
                        soldier.Animator.Update(0);
                        yield return null;
                        soles.BakeMesh(baked, false);
                        float clearance = float.MaxValue;
                        foreach (Vector3 vertex in baked.vertices)
                        {
                            Vector3 point = soles.transform.TransformPoint(vertex);
                            clearance = Mathf.Min(clearance, point.y - PrototypeArt.StreetHeight(point.x, point.z));
                        }
                        lowest = Mathf.Min(lowest, clearance);
                        highest = Mathf.Max(highest, clearance);
                    }
                Debug.Log($"SHOE GROUND blend {blend:F1}: lower-sole clearance {lowest:F4}..{highest:F4} m.");
                Assert.That(lowest, Is.GreaterThanOrEqualTo(-0.02f), $"Blend {blend:F1}: cloth shoes must not sink into the street.");
                Assert.That(highest, Is.LessThanOrEqualTo(motion == RiflemanMotion.Jog ? 0.2f : 0.05f),
                    $"Blend {blend:F1}: standing/walking needs a grounded foot; jogging may have a flight phase.");
            }
        }
        finally
        {
            soldier.Animator.speed = speed;
            soldier.transform.SetPositionAndRotation(origin, heading);
            Object.Destroy(baked);
        }
    }

    [UnityTest]
    public IEnumerator WalkingActuallyAnimatesTheSkeletonAndBoundTrousers()
    {
        NraRifleman soldier = study.Soldier;
        soldier.SetMotion(RiflemanMotion.Walk);
        yield return new WaitForSeconds(0.1f);
        Transform foot = soldier.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Vector3 before = soldier.transform.InverseTransformPoint(foot.position);
        SkinnedMeshRenderer trousers = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (renderer.name == "Period trousers") trousers = renderer;
        Assert.That(trousers, Is.Not.Null);
        var baked = new Mesh();
        trousers.BakeMesh(baked, false);
        Vector3[] oldVertices = baked.vertices;
        yield return new WaitForSeconds(0.28f);
        Assert.That(Vector3.Distance(before, soldier.transform.InverseTransformPoint(foot.position)), Is.GreaterThan(0.04f));
        trousers.BakeMesh(baked, false);
        Vector3[] newVertices = baked.vertices;
        float displacement = 0;
        for (int i = 0; i < oldVertices.Length; i++) displacement += Vector3.Distance(oldVertices[i], newVertices[i]);
        Object.Destroy(baked);
        Assert.That(displacement / oldVertices.Length, Is.GreaterThan(0.015f), "The trousers must deform with the animated legs.");
        Assert.That(street.FatalError, Is.Null);
    }

    [UnityTest]
    public IEnumerator RearNeckMeetsTheCollarWithoutAVisibleGap([Values(false, true)] bool opposing)
    {
        NraRifleman soldier = study.Soldier;
        GameObject alternate = null;
        if (opposing)
        {
            alternate = Object.Instantiate(Resources.Load<GameObject>("Characters/OpposingRifleman"),
                soldier.transform.position, soldier.transform.rotation);
            soldier.gameObject.SetActive(false);
            soldier = alternate.GetComponent<NraRifleman>();
            soldier.Initialize(study.GetComponent<PrototypeArt>());
        }
        var probes = new List<GameObject>();
        var meshes = new List<Mesh>();
        try
        {
            foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (renderer.name != "Licensed human skin" && renderer.name != "Standing tunic collar" &&
                    renderer.name != "Neck skin under collar") continue;
                var probe = new GameObject("Rear neck coverage " + renderer.name);
                var collider = probe.AddComponent<MeshCollider>();
                var mesh = new Mesh();
                renderer.BakeMesh(mesh, false);
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = renderer.transform.TransformPoint(vertices[i]);
                mesh.vertices = vertices;
                collider.sharedMesh = mesh;
                probes.Add(probe);
                meshes.Add(mesh);
            }
            Assert.That(probes.Count, Is.EqualTo(3));
            var gaps = new List<string>();
            for (float height = 1.52f; height <= 1.61f; height += 0.01f)
            {
                Ray ray = new Ray(soldier.transform.TransformPoint(new Vector3(0, height, -0.4f)),
                    soldier.transform.forward);
                bool covered = false;
                foreach (GameObject probe in probes)
                    covered |= probe.GetComponent<MeshCollider>().Raycast(ray, out _, 0.8f);
                if (!covered) gaps.Add(height.ToString("F2"));
            }
            Assert.That(gaps, Is.Empty, "Uncovered heights behind the neck: " + string.Join(", ", gaps));
        }
        finally
        {
            foreach (GameObject probe in probes) Object.Destroy(probe);
            foreach (Mesh mesh in meshes) Object.Destroy(mesh);
            if (alternate != null)
            {
                Object.Destroy(alternate);
                study.Soldier.gameObject.SetActive(true);
            }
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator ShoulderStrapStaysOnTheTunicAndClearsTheRifleInCombat()
    {
        NraRifleman soldier = study.Soldier;
        SkinnedMeshRenderer strap = null, tunic = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (renderer.name == "Leather shoulder strap") strap = renderer;
            if (renderer.name == "Tunic and long sleeves") tunic = renderer;
        }
        Assert.That(strap, Is.Not.Null);
        Assert.That(tunic, Is.Not.Null);
        var intent = new GameObject("Shoulder strap combat aim");
        intent.transform.rotation = soldier.transform.rotation;
        var strapProbe = new GameObject("Shoulder strap rifle clearance");
        var tunicProbe = new GameObject("Shoulder strap tunic clearance");
        var strapCollider = strapProbe.AddComponent<MeshCollider>();
        var tunicCollider = tunicProbe.AddComponent<MeshCollider>();
        var posedStrap = new Mesh();
        var posedTunic = new Mesh();
        var weapon = VisibleRifleGeometry(soldier.Rifle);
        try
        {
            foreach (var phase in new[] {
                (speed: 0f, aiming: false, stance: Stance.Standing),
                (speed: 1.5f, aiming: false, stance: Stance.Standing),
                (speed: 3.15f, aiming: false, stance: Stance.Standing),
                (speed: 0.8f, aiming: false, stance: Stance.Crouching),
                (speed: 0f, aiming: true, stance: Stance.Standing)
            })
                for (int frame = 0; frame < 32; frame++)
                {
                    soldier.DriveCombat(1f / 30, phase.speed, phase.aiming, intent.transform, phase.stance);
                    yield return null;
                    if (frame < 16 || frame % 8 != 0) continue;
                    Assert.That(RifleCrossesTorso(strap, strapCollider, posedStrap, strap.sharedMesh.triangles,
                        weapon, out string part, out Vector3 crossing), Is.False,
                        $"{phase}: {part} crosses the strap at {soldier.transform.InverseTransformPoint(crossing):F3}");
                    tunicCollider.sharedMesh = null;
                    tunic.BakeMesh(posedTunic, false);
                    Vector3[] cloth = posedTunic.vertices;
                    for (int i = 0; i < cloth.Length; i++) cloth[i] = tunic.transform.TransformPoint(cloth[i]);
                    posedTunic.vertices = cloth;
                    tunicCollider.sharedMesh = posedTunic;
                    strapCollider.sharedMesh = null;
                    strap.BakeMesh(posedStrap, false);
                    Vector3[] surface = posedStrap.vertices;
                    Vector3[] rest = strap.sharedMesh.vertices;
                    BoneWeight[] bindings = strap.sharedMesh.boneWeights;
                    foreach (int row in new[] { 4, 10, 16, 22, 28, 68, 74, 80, 86, 92 })
                    {
                        int index = row * 9 + 4;
                        Vector3 point = strap.transform.TransformPoint(surface[index]);
                        BoneWeight binding = bindings[index];
                        Vector3 center = Vector3.zero;
                        foreach ((int bone, float weight) in new[] { (binding.boneIndex0, binding.weight0),
                            (binding.boneIndex1, binding.weight1), (binding.boneIndex2, binding.weight2),
                            (binding.boneIndex3, binding.weight3) })
                            if (weight > 0) center += strap.bones[bone].TransformPoint(
                                strap.sharedMesh.bindposes[bone].MultiplyPoint3x4(new Vector3(0, rest[index].y, -0.012f))) * weight;
                        Vector3 outward = (point - center).normalized;
                        Assert.That(tunicCollider.Raycast(new Ray(point + outward * 0.03f, -outward),
                            out RaycastHit hit, 0.12f), Is.True, $"{phase}: strap row {row} has no tunic underneath");
                        Assert.That(hit.distance - 0.03f, Is.InRange(-0.003f, 0.025f),
                            $"{phase}: strap row {row} must not cut into or float away from the tunic");
                    }
                    foreach (int row in new[] { 38, 44, 48, 52, 58 })
                    {
                        Vector3 point = strap.transform.TransformPoint(surface[row * 9 + 4]);
                        Vector3 up = soldier.transform.up;
                        Assert.That(tunicCollider.Raycast(new Ray(point + up * 0.03f, -up),
                            out RaycastHit hit, 0.12f), Is.True, $"{phase}: strap shoulder row {row} has no tunic underneath");
                        Assert.That(hit.distance - 0.03f, Is.InRange(-0.003f, 0.015f),
                            $"{phase}: strap shoulder row {row} must remain close to the tunic");
                    }
                }
        }
        finally
        {
            Object.Destroy(intent);
            Object.Destroy(strapProbe); Object.Destroy(tunicProbe);
            Object.Destroy(posedStrap); Object.Destroy(posedTunic);
        }
    }

    [UnityTest]
    public IEnumerator CartridgePouchesRemainOutsideTheAnimatedTunic([Values(false, true)] bool opposing)
    {
        NraRifleman soldier = study.Soldier;
        GameObject alternate = null;
        if (opposing)
        {
            alternate = Object.Instantiate(Resources.Load<GameObject>("Characters/OpposingRifleman"),
                soldier.transform.position, soldier.transform.rotation);
            soldier.gameObject.SetActive(false);
            soldier = alternate.GetComponent<NraRifleman>();
            soldier.Initialize(study.GetComponent<PrototypeArt>());
        }
        SkinnedMeshRenderer tunic = null, pouches = null;
        foreach (SkinnedMeshRenderer renderer in soldier.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (renderer.name == "Tunic and long sleeves") tunic = renderer;
            if (renderer.name == "Leather cartridge pouches") pouches = renderer;
        }
        Assert.That(tunic, Is.Not.Null);
        Assert.That(pouches, Is.Not.Null);
        var probe = new GameObject("Cartridge pouch cloth clearance probe");
        var collider = probe.AddComponent<MeshCollider>();
        var body = new Mesh();
        var leather = new Mesh();
        float speed = soldier.Animator.speed;
        try
        {
            soldier.Animator.speed = 0;
            foreach (string state in new[] { "Locomotion", "TurnLeft90", "TurnRight180", "TurnRight90", "TurnLeft180" })
            foreach (float blend in state == "Locomotion" ? new[] { 0f, 0.5f, 1f, 1.5f, 2f } : new[] { 0f })
                for (int sample = 0; sample < 8; sample++)
                {
                    var motion = (RiflemanMotion)Mathf.CeilToInt(blend);
                    soldier.SetMotion(motion);
                    soldier.Animator.SetFloat("Speed", blend);
                    soldier.Animator.Play(state, 0, sample / 8f);
                    soldier.Animator.Update(0);
                    yield return null;
                    collider.sharedMesh = null;
                    tunic.BakeMesh(body, false);
                    Vector3[] cloth = body.vertices;
                    for (int i = 0; i < cloth.Length; i++) cloth[i] = tunic.transform.TransformPoint(cloth[i]);
                    body.vertices = cloth;
                    collider.sharedMesh = body;
                    pouches.BakeMesh(leather, false);
                    Vector3[] skin = leather.vertices;
                    BoneWeight binding = pouches.sharedMesh.boneWeights[0];
                    Vector3 PoseWaist(Vector3 rest)
                    {
                        Vector3 result = Vector3.zero;
                        foreach ((int bone, float weight) in new[] { (binding.boneIndex0, binding.weight0),
                            (binding.boneIndex1, binding.weight1), (binding.boneIndex2, binding.weight2), (binding.boneIndex3, binding.weight3) })
                            if (weight > 0) result += pouches.bones[bone].TransformPoint(
                                pouches.sharedMesh.bindposes[bone].MultiplyPoint3x4(rest)) * weight;
                        return result;
                    }
                    Vector3 waistCenter = PoseWaist(new Vector3(0, 1.055f, -0.012f));
                    Vector3 waistUp = (PoseWaist(new Vector3(0, 1.155f, -0.012f)) - waistCenter).normalized;
                    for (int i = 0; i < skin.Length; i += 5)
                    {
                        Vector3 point = pouches.transform.TransformPoint(skin[i]);
                        Vector3 local = soldier.transform.InverseTransformPoint(point);
                        Vector3 outward = Vector3.ProjectOnPlane(point - waistCenter, waistUp).normalized;
                        bool hits = collider.Raycast(new Ray(point + outward * 0.02f, -outward), out RaycastHit hit, 0.13f);
                        Assert.That(hits, Is.True, $"{motion}, pose {sample}: pouch vertex {i} is not backed by torso cloth.");
                        Assert.That(hit.distance - 0.02f, Is.InRange(-0.002f, 0.09f),
                            $"{motion}, pose {sample}: pouch vertex {i} at {local:F4} cuts into or floats away from " +
                            $"the actual tunic at {soldier.transform.InverseTransformPoint(hit.point):F4}.");
                    }
                }
        }
        finally
        {
            soldier.Animator.speed = speed;
            Object.Destroy(probe); Object.Destroy(body); Object.Destroy(leather);
            if (alternate != null)
            {
                Object.Destroy(alternate);
                study.Soldier.gameObject.SetActive(true);
            }
        }
    }

    [UnityTest]
    public IEnumerator ReviewViewsDoNotLoseOpaqueSurfacesToBlueDepthCorruption()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("The opaque-depth regression requires a real graphics device.");
        Camera camera = Camera.main;
        var target = new RenderTexture(1440, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { antiAliasing = 4 };
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        float aspect = camera.aspect, speed = study.Soldier.Animator.speed;
        bool background = Application.runInBackground, streetEnabled = street.enabled;
        string output = System.Environment.GetEnvironmentVariable("SHANHE_GPU_REVIEW_PATH");
        try
        {
            if (!string.IsNullOrEmpty(output)) System.IO.Directory.CreateDirectory(output);
            Assert.That(target.Create(), Is.True);
            Application.runInBackground = true;
            street.enabled = false;
            study.Soldier.Animator.speed = 0;
            camera.aspect = target.width / (float)target.height;
            foreach (RiflemanMotion motion in new[] { RiflemanMotion.Idle, RiflemanMotion.Walk, RiflemanMotion.Jog })
                for (int view = 0; view < NraSoldierStudy.ReviewViewCount; view++)
                {
                    study.SetMotion(motion);
                    study.Soldier.Animator.Play("Locomotion", 0, 0.25f);
                    study.Soldier.Animator.Update(0);
                    study.ShowViewpoint(view);
                    for (int frame = 0; frame < 3; frame++) yield return null;
                    RenderPipeline.SubmitRenderRequest(camera,
                        new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    Color32[] pixels = image.GetPixels32();
                    int blue = 0;
                    foreach (Color32 pixel in pixels)
                        if (pixel.r == 49 && pixel.g == 77 && pixel.b == 121) blue++;
                    if (!string.IsNullOrEmpty(output))
                        ReviewImage.Save(System.IO.Path.Combine(output, $"{motion}-{view}.ppm"), pixels, target.width, target.height);
                    Assert.That(blue, Is.LessThan(1000),
                        $"{motion}, view {view}: {blue} pixels show the reproduced blue clear instead of opaque scene surfaces.");
                }
            Assert.That(street.FatalError, Is.Null);
        }
        finally
        {
            camera.aspect = aspect;
            study.Soldier.Animator.speed = speed;
            street.enabled = streetEnabled;
            Application.runInBackground = background;
            RenderTexture.active = previous;
            target.Release();
            Object.Destroy(target);
            Object.Destroy(image);
        }
    }

}
