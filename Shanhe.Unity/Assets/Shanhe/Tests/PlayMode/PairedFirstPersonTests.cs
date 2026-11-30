using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using Shanhe.Core;
using Shanhe.Prototype;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class PairedFirstPersonTests
{
    [UnityTest]
    public IEnumerator OriginalPairedRigPlaysItsAuthoredReloadInTheStreetCamera()
    {
        return RunPairedMotion("PairedFirstPersonCandidate", PairedFirstPersonAction.ReloadEmpty,
            "Hand_L_016", "BoneTwist_02.L_06", 4096);
    }

    [UnityTest]
    public IEnumerator PairedBoltRigDrivesItsOperatingHandAndRealBoltInTheStreetCamera()
    {
        return RunPairedMotion("PairedBoltFirstPersonCandidate", PairedFirstPersonAction.Shot,
            "Hand_R_037", "BoneTwist_02.R_012", 1024);
    }

    [UnityTest]
    public IEnumerator HistoricalRifleRegistrationProducesAVisibleMetricScaleIdle()
    {
        return RunPairedMotion("PairedBoltFirstPersonCandidate", PairedFirstPersonAction.Idle,
            "Hand_R_037", "BoneTwist_02.R_012", 1024, true);
    }

    private IEnumerator RunPairedMotion(string resource, PairedFirstPersonAction action,
        string handName, string twistName, int sourceMapSize, bool historical = false)
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.MenuScene);
        yield return null;
        ReviewLauncher launcher = ReviewLauncher.Instance;
        GameObject candidate = null;
        float previousCaptureDelta = Time.captureDeltaTime;
        float previousTimeScale = Time.timeScale;
        bool liveStreet = Environment.GetEnvironmentVariable("SHANHE_PAIRED_LIVE_STREET") == "1";
        try
        {
            Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
            float deadline = Time.realtimeSinceStartup + 30;
            while (launcher.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(launcher.IsLoading, Is.False);
            PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            Assert.That(world.IsReady, Is.True, world.FatalError);
            world.enabled = false;
            world.SetPause(!liveStreet);
            if (liveStreet) Time.captureFramerate = 30;
            SoldierActor player = world.Controlled;
            Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(6, 0.12f, 4)), Is.True);
            player.transform.rotation = Quaternion.identity;
            player.Pitch = 0;
            world.AimRifle(false);
            Camera camera = Camera.main;
            NraRifleman oldArms = camera.GetComponentInChildren<NraRifleman>();
            oldArms.Rifle.gameObject.SetActive(false);
            GameObject prefab = Resources.Load<GameObject>("Characters/" + resource);
            Assert.That(prefab, Is.Not.Null);
            candidate = UnityEngine.Object.Instantiate(prefab, camera.transform);
            PairedFirstPersonMotion motion = candidate.GetComponent<PairedFirstPersonMotion>();
            Assert.That(motion, Is.Not.Null);
            Assert.That(candidate.GetComponentInChildren<NraRifleman>(), Is.Null,
                "Authored animation must not be overwritten by the rejected grip solver.");
            foreach (Transform node in candidate.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 9;
            motion.Sample(PairedFirstPersonAction.Idle, 0);
            candidate.transform.rotation = camera.transform.rotation *
                Quaternion.Inverse(motion.CameraAnchor.rotation) * candidate.transform.rotation;
            candidate.transform.position += camera.transform.position - motion.CameraAnchor.position;
            float foreground = StudySetting("SHANHE_STUDY_FOREGROUND_METRES", 0.31f, 0, 0.5f);
            float fieldOfView = StudySetting("SHANHE_STUDY_VIEW_FOV", 70, 50, 120);
            Transform registered = historical ? motion.RegisterHistoricalRifle(world.GetComponent<PrototypeArt>(), foreground) : null;
            if (registered != null)
            {
                Assert.That(Vector3.Distance(motion.CameraAnchor.position, camera.transform.position), Is.LessThan(0.0001f),
                    "Foreground framing must preserve the actual view origin.");
                SkinnedMeshRenderer arms = candidate.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .Single(renderer => renderer.sharedMesh.name == "arms_arms_0");
                Assert.That(arms.enabled, Is.True, "The imported arms mesh is on Object_9, not a same-named scene node.");
                Assert.That(Vector3.Distance(registered.TransformPoint(Vector3.zero),
                    registered.TransformPoint(Vector3.forward)), Is.EqualTo(1).Within(0.001f),
                    "Registration must preserve metres rather than stretch the historical weapon.");
                registered.GetComponent<ServiceRifleAction>().Refresh(player.State.Weapon);
            }
            camera.transform.Find("First person viewmodel camera").GetComponent<Camera>().fieldOfView = fieldOfView;
            if (historical) Debug.Log($"HISTORICAL STUDY CAMERA: {fieldOfView:F1}deg vertical, foreground {foreground:F3}m; test only.");
            foreach (SkinnedMeshRenderer skin in candidate.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (Material material in skin.sharedMaterials)
                {
                    Assert.That(material.shader.isSupported, Is.True, material.shader.name);
                    int sourceMaps = material.GetTexturePropertyNames().Select(material.GetTexture)
                        .Count(texture => texture != null && texture.width == sourceMapSize);
                    Assert.That(sourceMaps, Is.GreaterThanOrEqualTo(3),
                        "The source albedo, normal and metallic/roughness maps must actually be bound.");
                }
            yield return null;
            if (action == PairedFirstPersonAction.Shot || historical)
            {
                Renderer weapon = historical ? registered.GetComponentsInChildren<Renderer>()
                    .OrderByDescending(renderer => renderer.bounds.size.sqrMagnitude).First() :
                    candidate.GetComponentsInChildren<Renderer>().Single(renderer => renderer.name == "base_sniper_0");
                Assert.That(weapon.enabled, Is.True);
                Camera view = camera.transform.Find("First person viewmodel camera").GetComponent<Camera>();
                Assert.That(Vector3.Dot(view.transform.forward, weapon.bounds.center - view.transform.position),
                    Is.GreaterThan(0.05f), "The real weapon must be in front of the viewmodel camera.");
                Assert.That(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(view), weapon.bounds),
                    Is.True, "Moving bones outside the rendered view do not establish a usable first-person rig.");
            }
            PrototypeSmokeTests.SaveRifleView(historical ? "paired-historical-idle" : "paired-authored-idle");

            Vector3 followerStart = world.Actors[1].transform.position;
            float followerTravel = 0;
            if (liveStreet)
                Assert.That(world.TryOrderHold(new Vector3(6, 0.12f, 12)), Is.True);
            Transform[] nodes = candidate.GetComponentsInChildren<Transform>(true);
            Transform hand = nodes.Single(node => node.name == handName);
            if (historical)
            {
                Transform support = nodes.Single(node => node.name.StartsWith("Hand_L_", StringComparison.Ordinal));
                Debug.Log($"HISTORICAL REGISTRATION: right wrist {registered.InverseTransformPoint(hand.position):F4}; " +
                    $"left wrist {registered.InverseTransformPoint(support.position):F4}; " +
                    $"carrier scale {nodes.Single(node => node.name == "Body_057").lossyScale:F4}. " +
                    "Wrist coordinates are diagnostics, not evidence of palm or finger contact.");
                Transform muzzle = nodes.Single(node => node.name == "muzzle");
                Debug.Log($"SOURCE MUZZLE: forward {muzzle.forward:F4}; up {muzzle.up:F4}; " +
                    $"view difference {Vector3.Angle(muzzle.forward, motion.CameraAnchor.forward):F2}deg.");
                yield return CheckRigidCarrierTracking(motion, registered, nodes.Single(node => node.name == "Body_057"),
                    camera.transform.Find("First person viewmodel camera").GetComponent<Camera>());
                CheckHistoricalPalms(candidate, registered, true);
                Assert.Throws<InvalidOperationException>(() => motion.Sample(PairedFirstPersonAction.Reload, 0.5f),
                    "A modern magazine reload must not silently animate the historical registration.");
            }
            Transform twist = nodes.Single(node => node.name == twistName);
            Transform bolt = action == PairedFirstPersonAction.Shot ?
                nodes.Single(node => node.name == "Bolt_059") : null;
            Vector3 startHand = hand.position;
            Quaternion startTwist = twist.localRotation;
            Vector3 startBolt = bolt != null ? bolt.localPosition : Vector3.zero;
            Quaternion startBoltRotation = bolt != null ? bolt.localRotation : Quaternion.identity;
            float greatestHandTravel = 0, greatestTwist = 0;
            float boltTravel = 0, boltRotation = 0;
            bool fullCapture = Environment.GetEnvironmentVariable("SHANHE_CAPTURE_PAIRED_MOTION") == "1";
            int frames = Mathf.CeilToInt(motion.Duration(action) * 30);
            for (int frame = 0; frame <= frames; frame++)
            {
                if (liveStreet)
                {
                    Assert.That(world.Simulation.Paused, Is.False, "The live background must not silently freeze.");
                    world.StepSimulation(Time.captureDeltaTime);
                }
                motion.Sample(action, frame / (float)frames);
                if (registered != null)
                {
                    Assert.That(Vector3.Distance(registered.position, registered.TransformPoint(Vector3.forward)),
                        Is.EqualTo(1).Within(0.001f), "The animated carrier must not resize the rifle.");
                    if (frame % 30 == 0) CheckHistoricalPalms(candidate, registered);
                }
                greatestHandTravel = Mathf.Max(greatestHandTravel, Vector3.Distance(hand.position, startHand));
                greatestTwist = Mathf.Max(greatestTwist, Quaternion.Angle(twist.localRotation, startTwist));
                if (bolt != null)
                {
                    boltTravel = Mathf.Max(boltTravel, Vector3.Distance(bolt.localPosition, startBolt));
                    boltRotation = Mathf.Max(boltRotation, Quaternion.Angle(bolt.localRotation, startBoltRotation));
                }
                yield return null;
                followerTravel = Mathf.Max(followerTravel,
                    Vector3.Distance(followerStart, world.Actors[1].transform.position));
                if (fullCapture) PrototypeSmokeTests.SaveRifleView(
                    (historical ? "paired-historical-idle-" : bolt != null ? "paired-full-bolt-" : "paired-full-reload-") +
                    frame.ToString("D4"));
                else if (frame % 15 == 0) PrototypeSmokeTests.SaveRifleView("paired-reload-" + frame.ToString("D4"));
            }
            if (action != PairedFirstPersonAction.Idle)
            {
                Assert.That(greatestHandTravel, Is.GreaterThan(0.1f), "The imported clips must drive the real hand bones.");
                Assert.That(greatestTwist, Is.GreaterThan(5), "The source twist bones must animate, not remain unused names.");
            }
            if (bolt != null)
            {
                Assert.That(boltTravel, Is.GreaterThan(0.01f), "The authored bolt must actually retract.");
                Assert.That(boltRotation, Is.GreaterThan(10), "The authored bolt must actually unlock.");
                Debug.Log($"PAIRED BOLT: travel {boltTravel:F4}m; rotation {boltRotation:F2}deg.");
            }
            if (liveStreet)
            {
                Assert.That(followerTravel, Is.GreaterThan(0.1f), "The live street must show actual NPC navigation.");
                Debug.Log($"PAIRED LIVE STREET: follower travel {followerTravel:F3}m; simulation was not paused.");
            }
            if (!historical)
            {
                motion.Sample(PairedFirstPersonAction.Shot, 0.4f);
                yield return null;
                PrototypeSmokeTests.SaveRifleView("paired-authored-shot");
            }
            Debug.Log($"PAIRED AUTHORED MOTION: {resource}; {action}; {frames + 1} frames; {motion.Duration(action):F4}s; " +
                $"hand travel {greatestHandTravel:F4}m; twist {greatestTwist:F2}deg. " +
                (historical ? "Historical idle registration only; bolt/clip contact and gameplay not adapted." :
                    "Modern evaluation asset, not historical gameplay."));
        }
        finally
        {
            if (candidate != null) UnityEngine.Object.Destroy(candidate);
            if (launcher != null) UnityEngine.Object.Destroy(launcher.gameObject);
            Time.timeScale = previousTimeScale;
            Time.captureDeltaTime = previousCaptureDelta;
            Cursor.lockState = CursorLockMode.None;
        }
    }

    private static float StudySetting(string variable, float fallback, float minimum, float maximum)
    {
        string value = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(value)) return fallback;
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ||
            float.IsNaN(parsed) || float.IsInfinity(parsed) || parsed < minimum || parsed > maximum)
            throw new InvalidOperationException($"{variable} must be a finite value between {minimum} and {maximum}.");
        return parsed;
    }

    private static IEnumerator CheckRigidCarrierTracking(PairedFirstPersonMotion motion, Transform rifle, Transform carrier, Camera view)
    {
        Animator rig = motion.GetComponentInChildren<Animator>();
        RuntimeAnimatorController original = rig.runtimeAnimatorController;
        Vector3 offset = Quaternion.Inverse(carrier.rotation) * (rifle.position - carrier.position);
        Quaternion rotation = Quaternion.Inverse(carrier.rotation) * rifle.rotation;
        Vector3 initialPosition = carrier.position;
        Quaternion initialRotation = carrier.rotation;
        var overrides = new AnimatorOverrideController(original);
        float travel = 0, turn = 0;
        SkinnedMeshRenderer arms = motion.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Single(renderer => renderer.sharedMesh.name == "arms_arms_0");
        Transform hand = arms.bones.Single(node => node.name == "Hand_R_037");
        BoneWeight[] weights = arms.sharedMesh.boneWeights;
        bool[] handBones = arms.bones.Select(node => node.IsChildOf(hand)).ToArray();
        bool[] handVertices = weights.Select(w =>
            (handBones[w.boneIndex0] ? w.weight0 : 0) + (handBones[w.boneIndex1] ? w.weight1 : 0) +
            (handBones[w.boneIndex2] ? w.weight2 : 0) + (handBones[w.boneIndex3] ? w.weight3 : 0) >= 0.6f).ToArray();
        int[] triangles = arms.sharedMesh.triangles;
        var baked = new Mesh();
        var state = new WeaponState();
        Assert.That(state.Fire(), Is.EqualTo(WeaponResult.Accepted));
        ServiceRifleAction action = rifle.GetComponent<ServiceRifleAction>();
        Transform sourceBolt = motion.GetComponentsInChildren<Transform>().Single(node => node.name == "Bolt_059");
        Vector3 closedSourceBolt = sourceBolt.localPosition;
        Quaternion closedSourceRotation = sourceBolt.localRotation;
        float greatestGap = 0, gapPhase = 0;
        float sourceTravel = 0, sourceTurn = 0, matchedGap = 0, matchedPenetration = 0;
        float correctedGap = 0, correctedPenetration = 0, maximumCorrection = 0, maximumShoulderTurn = 0;
        float requiredFraming = float.NegativeInfinity;
        float nearestHandDepth = float.PositiveInfinity, foremostArmRootDepth = float.NegativeInfinity;
        Transform[] armRoots = arms.bones.Where(node => node.name.StartsWith("UpArm_", StringComparison.Ordinal)).ToArray();
        int contactSamples = 0;
        try
        {
            // Test real source recoil through the idle slot without enabling historical firing.
            overrides["Idle"] = original.animationClips.Single(clip => clip.name == "Shot");
            rig.runtimeAnimatorController = overrides;
            motion.Sample(PairedFirstPersonAction.Idle, 0);
            Assert.That(Vector3.Distance(sourceBolt.localPosition, closedSourceBolt), Is.LessThan(0.0001f),
                "The authored firing clip must start at the idle bolt's closed position.");
            Assert.That(Quaternion.Angle(sourceBolt.localRotation, closedSourceRotation), Is.LessThan(0.1f));
            closedSourceBolt = sourceBolt.localPosition;
            closedSourceRotation = sourceBolt.localRotation;
            for (int sample = 0; sample <= 50; sample++)
            {
                motion.Sample(PairedFirstPersonAction.Idle, sample / 50f);
                sourceTravel = Mathf.Max(sourceTravel, Vector3.Distance(sourceBolt.localPosition, closedSourceBolt));
                sourceTurn = Mathf.Max(sourceTurn, Quaternion.Angle(sourceBolt.localRotation, closedSourceRotation));
            }
            Assert.That(sourceTravel, Is.GreaterThan(0.01f));
            Assert.That(sourceTurn, Is.GreaterThan(10));
            for (int sample = 0; sample <= 50; sample++)
            {
                motion.Sample(PairedFirstPersonAction.Idle, sample / 50f);
                travel = Mathf.Max(travel, Vector3.Distance(carrier.position, initialPosition));
                turn = Mathf.Max(turn, Quaternion.Angle(carrier.rotation, initialRotation));
                Assert.That(Vector3.Distance(rifle.position, carrier.position + carrier.rotation * offset),
                    Is.LessThan(0.0001f), "The registered rifle must follow each evaluated carrier pose, not just initialization.");
                Assert.That(Quaternion.Angle(rifle.rotation, carrier.rotation * rotation), Is.LessThan(0.1f));
                Assert.That(Vector3.Distance(rifle.position, rifle.TransformPoint(Vector3.forward)),
                    Is.EqualTo(1).Within(0.001f));
                if (sample > 0) state.Tick(WeaponState.CycleDuration / 50);
                action.Refresh(state);
                arms.BakeMesh(baked, false);
                Vector3[] vertices = baked.vertices;
                if (action.HandWeight >= 0.95f)
                {
                    float gap = SkinToKnobGap(arms.transform, vertices, triangles, handVertices, action.OperatingPalm);
                    if (gap > greatestGap) { greatestGap = gap; gapPhase = sample / 50f; }
                    if (sample % 5 == 0)
                        Debug.Log($"HISTORICAL BOLT STUDY: phase {sample / 50f:F2}; skin-to-knob gap {gap:F4}m; " +
                            $"source travel {Vector3.Distance(sourceBolt.localPosition, closedSourceBolt):F4}m; " +
                            $"source turn {Quaternion.Angle(sourceBolt.localRotation, closedSourceRotation):F2}deg; " +
                            $"service travel {action.BoltRetraction:F4}m.");
                }
                float lift = Quaternion.Angle(sourceBolt.localRotation, closedSourceRotation) / sourceTurn;
                float pull = Vector3.Distance(sourceBolt.localPosition, closedSourceBolt) / sourceTravel;
                action.RefreshAuthoredCycle(state, lift, pull);
                Assert.That(action.BoltRetraction, Is.EqualTo(pull * 0.1f).Within(0.0001f),
                    "Every captured phase, including approach and recovery, must follow the source bolt rather than the old clock.");
                if (lift > 0.01f || pull > 0.01f)
                {
                    float matched = SkinToKnobGap(arms.transform, vertices, triangles, handVertices, action.OperatingPalm);
                    matchedGap = Mathf.Max(matchedGap, matched);
                    matchedPenetration = Mathf.Min(matchedPenetration, matched);
                    if (sample % 5 == 0)
                        Debug.Log($"HISTORICAL SOURCE-PHASE BOLT: phase {sample / 50f:F2}; gap {matched:F4}m; " +
                            $"unlock {lift:F3}; pull {pull:F3}; service travel {action.BoltRetraction:F4}m.");
                    Transform upper = arms.bones.Single(node => node.name == "UpArm_R_09");
                    Transform lower = arms.bones.Single(node => node.name == "Forearm_R_010");
                    Transform shoulder = upper.parent;
                    Vector3 originalHand = hand.position, originalShoulder = shoulder.position;
                    Quaternion originalShoulderRotation = shoulder.rotation;
                    Vector3 originalHandLocal = hand.localPosition;
                    Quaternion originalHandRotation = hand.rotation;
                    float clavicleLength = Vector3.Distance(shoulder.position, upper.position);
                    float upperLength = Vector3.Distance(upper.position, lower.position);
                    float lowerLength = Vector3.Distance(lower.position, hand.position);
                    for (int iteration = 0; iteration < 3; iteration++)
                    {
                        var contact = SkinKnobContact(arms.transform, vertices, triangles, handVertices, action.OperatingPalm);
                        if (contact.gap >= 0.0005f && contact.gap <= 0.0025f) break;
                        Vector3 radial = contact.point - action.OperatingPalm;
                        Assert.That(radial.magnitude, Is.GreaterThan(0.0001f), "The closest surface must provide a stable contact direction.");
                        Assert.DoesNotThrow(() => motion.CorrectOperatingContact(contact.point,
                            action.OperatingPalm + radial.normalized * 0.0095f),
                            $"Operating contact phase {sample / 50f:F2}, iteration {iteration}.");
                        arms.BakeMesh(baked, false);
                        vertices = baked.vertices;
                    }
                    float corrected = SkinToKnobGap(arms.transform, vertices, triangles, handVertices, action.OperatingPalm);
                    correctedGap = Mathf.Max(correctedGap, corrected);
                    correctedPenetration = Mathf.Min(correctedPenetration, corrected);
                    maximumCorrection = Mathf.Max(maximumCorrection, Vector3.Distance(hand.position, originalHand));
                    maximumShoulderTurn = Mathf.Max(maximumShoulderTurn, Quaternion.Angle(shoulder.rotation, originalShoulderRotation));
                    contactSamples++;
                    Assert.That(Vector3.Distance(shoulder.position, originalShoulder), Is.LessThan(0.0001f));
                    Assert.That(Vector3.Distance(shoulder.position, upper.position), Is.EqualTo(clavicleLength).Within(0.0001f));
                    Assert.That(Quaternion.Angle(shoulder.rotation, originalShoulderRotation), Is.LessThanOrEqualTo(8.01f));
                    Assert.That(Vector3.Distance(hand.localPosition, originalHandLocal), Is.LessThan(0.0001f));
                    Assert.That(Vector3.Distance(upper.position, lower.position), Is.EqualTo(upperLength).Within(0.0001f));
                    Assert.That(Vector3.Distance(lower.position, hand.position), Is.EqualTo(lowerLength).Within(0.0001f));
                    Assert.That(Quaternion.Angle(hand.rotation, originalHandRotation), Is.LessThan(0.1f));
                    Assert.That(Vector3.Distance(hand.position, originalHand), Is.LessThanOrEqualTo(0.0301f));
                    Assert.That(corrected, Is.InRange(-0.003f, 0.003f),
                        $"Phase {sample / 50f:F2}: limited authored contact must not hide a remaining gap/intersection.");
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        if (!handVertices[vertex]) continue;
                        Vector3 point = view.transform.InverseTransformPoint(arms.transform.TransformPoint(vertices[vertex]));
                        nearestHandDepth = Mathf.Min(nearestHandDepth, point.z);
                        float tangent = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f);
                        requiredFraming = Mathf.Max(requiredFraming, Mathf.Abs(point.x) / (tangent * view.aspect) - point.z,
                            Mathf.Abs(point.y) / tangent - point.z, view.nearClipPlane - point.z);
                    }
                    foreach (Transform armRoot in armRoots)
                        foremostArmRootDepth = Mathf.Max(foremostArmRootDepth,
                            view.transform.InverseTransformPoint(armRoot.position).z);
                    yield return CaptureHistoricalPose(rig, hand, sample);
                    Vector3 correctedHand = hand.position;
                    Quaternion correctedShoulder = shoulder.rotation;
                    Assert.Throws<ArgumentOutOfRangeException>(() =>
                        motion.CorrectOperatingContact(Vector3.zero, Vector3.right * 0.1f));
                    Assert.Throws<ArgumentOutOfRangeException>(() =>
                        motion.CorrectOperatingContact(Vector3.zero, new Vector3(float.NaN, 0, 0)));
                    Assert.That(Vector3.Distance(hand.position, correctedHand), Is.LessThan(0.0001f),
                        "Rejected corrections must not alter the pose.");
                    Assert.That(Quaternion.Angle(shoulder.rotation, correctedShoulder), Is.LessThan(0.01f));
                    motion.Sample(PairedFirstPersonAction.Idle, sample / 50f);
                    Assert.That(Vector3.Distance(hand.position, originalHand), Is.LessThan(0.0001f),
                        "Resampling the authored frame must remove contact correction, not accumulate it.");
                    Assert.That(Quaternion.Angle(shoulder.rotation, originalShoulderRotation), Is.LessThan(0.01f));
                }
                else yield return CaptureHistoricalPose(rig, hand, sample);
            }
            Assert.That(travel > 0.001f || turn > 0.2f, Is.True, "This regression requires actual carrier motion.");
            Debug.Log($"HISTORICAL RIGID CARRIER: source recoil travel {travel:F4}m; turn {turn:F2}deg; 51 tracked poses. " +
                "Pose-follow regression only, not an adapted historical firing action.");
            Debug.Log($"HISTORICAL DIRECT RETIMING STUDY: largest operating skin-to-knob gap {greatestGap:F4}m " +
                $"at phase {gapPhase:F2}; original clip {motion.Duration(PairedFirstPersonAction.Shot):F4}s versus " +
                $"WeaponState {WeaponState.CycleDuration:F4}s. Measurement only; historical firing remains disabled.");
            Debug.Log($"HISTORICAL SOURCE-PHASE STUDY: moving-bolt skin gap {matchedGap:F4}m; " +
                $"sphere penetration {matchedPenetration:F4}m. Source phases drive 75deg/100mm mechanics; " +
                "spatial contacts and playback speed still require acceptance.");
            Debug.Log($"HISTORICAL LIMITED CONTACT: largest gap {correctedGap:F4}m; penetration {correctedPenetration:F4}m; " +
                $"wrist correction {maximumCorrection:F4}m; clavicle turn {maximumShoulderTurn:F2}deg across {contactSamples} source-active samples; " +
                "chest anchor, bone lengths and authored hand rotation preserved; invalid targets rejected and authored resampling resets corrections.");
            Debug.Log($"HISTORICAL FRAME FIT: additional forward distance needed {requiredFraming:F6}m across every operating-hand vertex.");
            Debug.Log($"HISTORICAL DEPTH DIAGNOSTIC: nearest operating-hand skin {nearestHandDepth:F6}m; " +
                $"foremost upper-arm joint {foremostArmRootDepth:F6}m. Joint depth is not the sleeve boundary surface.");
            Assert.That(requiredFraming, Is.LessThanOrEqualTo(0),
                "Every qualifying operating-hand vertex must stay inside the perspective frustum and ahead of the near plane.");
            CheckAuthoredCycleCancellation(action, rifle.Find("Moving service rifle bolt"));
        }
        finally
        {
            rig.runtimeAnimatorController = original;
            motion.Sample(PairedFirstPersonAction.Idle, 0);
            action.Refresh(new WeaponState());
            UnityEngine.Object.Destroy(overrides);
            UnityEngine.Object.Destroy(baked);
        }
    }

    private static IEnumerator CaptureHistoricalPose(Animator rig, Transform hand, int sample)
    {
        if (Environment.GetEnvironmentVariable("SHANHE_CAPTURE_CORRECTED_BOLT") != "1") yield break;
        Vector3 capturedHand = hand.position;
        bool enabled = rig.enabled;
        rig.enabled = false;
        try
        {
            yield return null;
            Assert.That(Vector3.Distance(hand.position, capturedHand), Is.LessThan(0.0001f),
                "The posed rig must remain frozen while the GPU updates its skinning buffers.");
            PrototypeSmokeTests.SaveRifleView("paired-historical-ik-study-" + sample.ToString("D4"));
        }
        finally { rig.enabled = enabled; }
    }

    private static float SkinToKnobGap(Transform skin, Vector3[] vertices, int[] triangles, bool[] handVertices,
        Vector3 knob) => SkinKnobContact(skin, vertices, triangles, handVertices, knob).gap;

    private static (float gap, Vector3 point) SkinKnobContact(Transform skin, Vector3[] vertices, int[] triangles,
        bool[] handVertices, Vector3 knob)
    {
        float squared = float.MaxValue;
        Vector3 closest = Vector3.zero;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            if (!handVertices[a] || !handVertices[b] || !handVertices[c]) continue;
            Vector3 point = NraSoldierTests.ClosestTrianglePoint(knob, skin.TransformPoint(vertices[a]),
                skin.TransformPoint(vertices[b]), skin.TransformPoint(vertices[c]));
            float distance = (point - knob).sqrMagnitude;
            if (distance < squared) { squared = distance; closest = point; }
        }
        Assert.That(squared, Is.LessThan(float.MaxValue), "The operating hand needs actual surface triangles.");
        return (Mathf.Sqrt(squared) - 0.008f, closest);
    }

    private static void CheckAuthoredCycleCancellation(ServiceRifleAction action, Transform bolt)
    {
        var state = new WeaponState();
        action.Refresh(state);
        Vector3 closed = bolt.localPosition;
        Assert.That(state.Fire(), Is.EqualTo(WeaponResult.Accepted));
        float remaining = state.CycleRemaining;
        int rounds = state.Rounds;
        action.RefreshAuthoredCycle(state, 1, 1);
        Assert.That(Vector3.Distance(closed, bolt.localPosition), Is.EqualTo(0.1f).Within(0.0001f));
        Assert.That(Quaternion.Angle(Quaternion.identity, bolt.localRotation), Is.EqualTo(75).Within(0.01f));
        Assert.That(state.CycleRemaining, Is.EqualTo(remaining), "Sampling must not advance the weapon clock.");
        Assert.That(state.Rounds, Is.EqualTo(rounds), "Sampling must not consume ammunition.");
        state.CancelActions();
        Assert.Throws<InvalidOperationException>(() => action.RefreshAuthoredCycle(state, 1, 1));
        action.RefreshAuthoredCycle(state, 0, 0);
        Assert.That(Vector3.Distance(closed, bolt.localPosition), Is.LessThan(0.0001f));
        Assert.That(Quaternion.Angle(Quaternion.identity, bolt.localRotation), Is.LessThan(0.01f));
        Assert.That(state.RequestReload(), Is.EqualTo(WeaponResult.Accepted));
        Assert.Throws<InvalidOperationException>(() => action.RefreshAuthoredCycle(state, 0, 0),
            "An authored bolt cycle must not silently stand in for a bridge-clip reload.");
    }

    private static void CheckHistoricalPalms(GameObject candidate, Transform rifle, bool report = false)
    {
        SkinnedMeshRenderer arms = candidate.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Single(renderer => renderer.sharedMesh.name == "arms_arms_0");
        var wood = NraSoldierTests.RifleWoodSurface(rifle);
        BoneWeight[] weights = arms.sharedMesh.boneWeights;
        var baked = new Mesh();
        try
        {
            arms.BakeMesh(baked, false);
            Vector3[] vertices = baked.vertices;
            string failures = "";
            foreach (string name in new[] { "Hand_L_015", "Hand_R_037" })
            {
                int bone = Array.FindIndex(arms.bones, node => node.name == name);
                Assert.That(bone, Is.GreaterThanOrEqualTo(0));
                Transform wrist = arms.bones[bone];
                bool[] palmBones = arms.bones.Select(node => node == wrist || node.parent == wrist).ToArray();
                float nearest = float.MaxValue, deepest = 0;
                Vector3 closestPalm = Vector3.zero, closestWood = Vector3.zero;
                Vector3 deepestPalm = Vector3.zero, deepestNormal = Vector3.zero;
                int count = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight w = weights[i];
                    // This rig skins its palm to separate metacarpals as well as the wrist joint.
                    float amount = (palmBones[w.boneIndex0] ? w.weight0 : 0) + (palmBones[w.boneIndex1] ? w.weight1 : 0) +
                        (palmBones[w.boneIndex2] ? w.weight2 : 0) + (palmBones[w.boneIndex3] ? w.weight3 : 0);
                    if (amount < 0.6f) continue;
                    count++;
                    Vector3 point = rifle.InverseTransformPoint(arms.transform.TransformPoint(vertices[i]));
                    var contact = NraSoldierTests.WoodContact(point, wood);
                    float clearance = contact.clearance;
                    if (Mathf.Abs(clearance) < nearest) { closestPalm = point; closestWood = contact.point; }
                    if (clearance < deepest) { deepestPalm = point; deepestNormal = contact.normal; }
                    nearest = Mathf.Min(nearest, Mathf.Abs(clearance));
                    deepest = Mathf.Min(deepest, clearance);
                }
                Assert.That(count, Is.GreaterThan(0), name + " needs actual palm-weighted skin.");
                if (report)
                {
                    Debug.Log($"HISTORICAL PALM: {name}; {count} posed vertices; nearest stock {nearest:F4}m; deepest {deepest:F4}m.");
                    Debug.Log($"PALM CONTACT: nearest skin {closestPalm:F4}, wood {closestWood:F4}; " +
                        $"deepest skin {deepestPalm:F4}, surface normal {deepestNormal:F4}.");
                }
                if (nearest > 0.018f || deepest < -0.003f)
                    failures += $"{name}: nearest {nearest:F4}m, deepest {deepest:F4}m.\n";
            }
            Assert.That(failures, Is.Empty, "Real palm contact must be checked, not inferred from a wrist or visible rifle.\n" + failures);
        }
        finally { UnityEngine.Object.Destroy(baked); }
    }
}
