using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Shanhe.Core;
using Shanhe.Prototype;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class ReviewLauncherTests
{
    private ReviewLauncher launcher;

#if UNITY_EDITOR
    private bool hadTrialPreference, trialPreference;

    [UnityTest]
    public IEnumerator SkirmishCanUseTheHuman1TrialAppearance()
    {
        RequireLocalHuman1Asset();
        const string preference = Human1SkirmishAppearance.EditorPreferenceKey;
        bool hadPreference = UnityEditor.EditorPrefs.HasKey(preference);
        bool previous = UnityEditor.EditorPrefs.GetBool(preference);
        float previousCaptureDelta = Time.captureDeltaTime;
        try
        {
            UnityEditor.EditorPrefs.SetBool(preference, true);
            Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
            yield return WaitForLoad();
            var world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            Assert.That(world.IsReady, Is.True, world.FatalError);
            Assert.That(world.Actors.Count, Is.EqualTo(6));

            var clothColors = new Dictionary<SoldierActor, Color>();
            foreach (SoldierActor actor in world.Actors)
            {
                var visual = actor.GetComponentInChildren<KevinSkirmishStudy>(true);
                Assert.That(visual, Is.Not.Null, actor.name);
                var transfer = visual.GetComponent<AoaiRigTransfer>();
                Assert.That(transfer.IsReady, Is.True, actor.name);
                if (!actor.Friendly)
                {
                    Assert.That(transfer.sourcePrefab.name, Is.EqualTo("OpposingRifleman"), actor.name);
                    continue;
                }
                Assert.That(transfer.sourcePrefab.name, Is.EqualTo("Human1Uniform"), actor.name);
                var skin = Array.Find(visual.Renderers, part => part.name == "Human1") as SkinnedMeshRenderer;
                Assert.That(skin, Is.Not.Null, actor.name);
                Assert.That(skin.HasPropertyBlock(), Is.False, "Uniform colors must not tint exposed skin.");
                Assert.That(skin.rootBone.IsChildOf(visual.Animator.transform), Is.True);
                Assert.That(Array.IndexOf(skin.bones, visual.Animator.GetBoneTransform(HumanBodyBones.Hips)),
                    Is.GreaterThanOrEqualTo(0));
                var originalSkin = Array.Find(transfer.sourcePrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    part => part.name == "Human1");
                Assert.That(skin.sharedMesh, Is.SameAs(originalSkin.sharedMesh),
                    "The imported skin must retain its own bind poses, not be rebound onto the pilot skeleton.");
                clothColors.Add(actor, Human1ClothColor(visual));
                foreach (Renderer renderer in visual.Renderers)
                    if (renderer is SkinnedMeshRenderer)
                        Assert.That(Vector3.Distance(renderer.bounds.center, actor.transform.position), Is.LessThan(2.5f),
                            $"{renderer.name} at {renderer.bounds}; actor at {actor.transform.position}");
            }

            Assert.That(new HashSet<Color>(clothColors.Values).Count, Is.EqualTo(3),
                "Each of the three roster slots needs distinct cloth.");
            SoldierActor first = world.Controlled;
            Assert.That(world.TryCycleControl(), Is.True);
            foreach (var entry in clothColors)
                Assert.That(Human1ClothColor(entry.Key.GetComponentInChildren<KevinSkirmishStudy>(true)),
                    Is.EqualTo(entry.Value), entry.Key.name);
            Assert.That(world.TryCycleControl(), Is.True);
            Assert.That(world.TryCycleControl(), Is.True);
            Assert.That(world.Controlled, Is.SameAs(first));

            Camera camera = Camera.main;
            camera.transform.Find("First person viewmodel camera").gameObject.SetActive(false);
            world.enabled = false;
            world.SetPause(false);
            Time.captureDeltaTime = 1f / 30;
            for (int frame = 0; frame < 30; frame++)
            {
                foreach (SoldierActor actor in world.Actors)
                    if (actor.Friendly) actor.StepVisuals(1f / 30);
                yield return null;
            }
            SoldierActor teammate = world.Actors[1];
            var sample = teammate.GetComponentInChildren<KevinSkirmishStudy>(true);
            var intent = (Transform)typeof(SoldierActor).GetField("rifle", BindingFlags.NonPublic |
                BindingFlags.Instance).GetValue(teammate);
            intent.rotation = teammate.transform.rotation;
            Vector3 position = teammate.transform.TransformPoint(new Vector3(1f, 1.35f, 2.5f));
            camera.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(teammate.transform.position + Vector3.up * 0.95f - position));
            camera.fieldOfView = 48;
            PrototypeSmokeTests.SaveRifleView("human1-3v3-carry");
            CaptureHuman1Motion(teammate, sample, "carry");
            Vector3 pausedRifle = sample.Rifle.position;
            Time.timeScale = 0;
            for (int frame = 0; frame < 15; frame++) yield return null;
            Assert.That(Vector3.Distance(pausedRifle, sample.Rifle.position), Is.LessThan(0.0035f),
                "The native rig must not drift while paused.");
            Time.timeScale = 1;

            var firstVisual = first.GetComponentInChildren<KevinSkirmishStudy>(true);
            firstVisual.SetVisible(true);
            Vector3 midpoint = (first.transform.position + world.Actors[2].transform.position) * 0.5f;
            Vector3 squadView = midpoint + teammate.transform.forward * 3.65f + Vector3.up * 1.45f;
            camera.transform.SetPositionAndRotation(squadView,
                Quaternion.LookRotation(midpoint + Vector3.up - squadView));
            camera.fieldOfView = 55;
            PrototypeSmokeTests.SaveRifleView("human1-3v3-uniforms");
            firstVisual.SetVisible(false);

            camera.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(teammate.transform.position + Vector3.up * 0.95f - position));
            camera.fieldOfView = 48;
            foreach (var pose in new[]
            {
                (stance: Stance.Standing, aim: true, image: "aim"),
                (stance: Stance.Crouching, aim: true, image: "crouch"),
                (stance: Stance.Prone, aim: true, image: "prone"),
                (stance: Stance.Standing, aim: false, image: "lowered")
            })
            {
                for (int frame = 0; frame < 45; frame++)
                {
                    teammate.RefinedVisual.DriveCombat(1f / 30, Vector3.zero, pose.aim, intent,
                        pose.stance, teammate.State.Weapon);
                    sample.Step(Vector3.zero, pose.stance, teammate.State.Weapon);
                    yield return null;
                }
                PrototypeSmokeTests.SaveRifleView("human1-3v3-" + pose.image);
                CaptureHuman1Motion(teammate, sample, pose.image);
                Assert.That(sample.WeaponAligned, Is.EqualTo(pose.aim), pose.image +
                    $" left wrist error={Vector3.Distance(sample.Animator.GetBoneTransform(HumanBodyBones.LeftHand).position, sample.CarryLeftTarget):F3}");
                if (pose.aim) AssertHuman1SightLine(sample);
            }
            Transform leftFoot = sample.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = sample.Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            float minimumStride = float.PositiveInfinity, maximumStride = float.NegativeInfinity;
            float maximumFootStep = 0;
            Vector3 previousLeft = leftFoot.position, previousRight = rightFoot.position;
            for (int frame = 0; frame < 120; frame++)
            {
                Vector3 velocity = teammate.transform.forward * 1.5f;
                teammate.RefinedVisual.DriveCombat(1f / 30, velocity, false, intent, Stance.Standing,
                    teammate.State.Weapon);
                sample.Step(velocity, Stance.Standing, teammate.State.Weapon);
                yield return null;
                float stride = Vector3.Dot(leftFoot.position - rightFoot.position, teammate.transform.forward);
                minimumStride = Mathf.Min(minimumStride, stride);
                maximumStride = Mathf.Max(maximumStride, stride);
                maximumFootStep = Mathf.Max(maximumFootStep, Vector3.Distance(leftFoot.position, previousLeft),
                    Vector3.Distance(rightFoot.position, previousRight));
                previousLeft = leftFoot.position;
                previousRight = rightFoot.position;
                if (frame % 3 == 0) CaptureHuman1Motion(teammate, sample, "walk-" + frame);
            }
            Assert.That(minimumStride, Is.LessThan(-0.2f));
            Assert.That(maximumStride, Is.GreaterThan(0.2f), "Both feet must take alternating forward strides.");
            Assert.That(maximumFootStep, Is.LessThan(0.2f), "The feet must not teleport between animation frames.");
            TestContext.WriteLine($"Human1 walking: stride range {minimumStride:F3}..{maximumStride:F3}m, " +
                $"maximum foot movement {maximumFootStep:F3}m per 1/30s.");
            Assert.That(teammate.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
            teammate.State.Weapon.Tick(0.32f);
            for (int frame = 0; frame < 15; frame++)
            {
                teammate.RefinedVisual.DriveCombat(1f / 30, Vector3.zero, true, intent,
                    Stance.Standing, teammate.State.Weapon);
                sample.Step(Vector3.zero, Stance.Standing, teammate.State.Weapon);
                yield return null;
            }
            var action = sample.Rifle.GetComponent<ServiceRifleAction>();
            Assert.That(action.BoltRetraction, Is.GreaterThan(0.02f));
            Assert.That(Vector3.Distance(sample.Animator.GetBoneTransform(HumanBodyBones.LeftHand).position,
                sample.CarryLeftTarget), Is.LessThan(0.035f));
            CaptureHuman1Motion(teammate, sample, "bolt");
            teammate.State.Weapon.Tick(0.5f);
            Assert.That(teammate.State.Weapon.RequestReload(), Is.EqualTo(WeaponResult.Accepted));
            teammate.State.Weapon.Tick(1.4f);
            for (int frame = 0; frame < 15; frame++)
            {
                teammate.RefinedVisual.DriveCombat(1f / 30, Vector3.zero, false, intent,
                    Stance.Standing, teammate.State.Weapon);
                sample.Step(Vector3.zero, Stance.Standing, teammate.State.Weapon);
                yield return null;
            }
            Assert.That(action.LoadingClipVisible, Is.True);
            CaptureHuman1Motion(teammate, sample, "reload");
        }
        finally
        {
            Time.captureDeltaTime = previousCaptureDelta;
            if (hadPreference) UnityEditor.EditorPrefs.SetBool(preference, previous);
            else UnityEditor.EditorPrefs.DeleteKey(preference);
        }
    }

    private static Color Human1ClothColor(KevinSkirmishStudy visual)
    {
        var tunic = Array.Find(visual.Renderers, part => part.name == "Tunic and long sleeves");
        Assert.That(tunic, Is.Not.Null);
        var properties = new MaterialPropertyBlock();
        int baseColor = Shader.PropertyToID("_BaseColor");
        tunic.GetPropertyBlock(properties, 0);
        return properties.HasColor(baseColor) ? properties.GetColor(baseColor) : tunic.sharedMaterial.GetColor(baseColor);
    }

    [UnityTest]
    public IEnumerator Human1AiUsesItsVisibleRifleAfterNativeRetargeting()
    {
        RequireLocalHuman1Asset();
        UnityEditor.EditorPrefs.SetBool(Human1SkirmishAppearance.EditorPreferenceKey, true);
        try { yield return KevinSkirmishAiUsesTheVisibleMuzzleAndRespectsTeammates(); }
        finally { UnityEditor.EditorPrefs.SetBool(Human1SkirmishAppearance.EditorPreferenceKey, false); }
    }

    private static void RequireLocalHuman1Asset()
    {
        if (Resources.Load<GameObject>("Characters/Human1Trial/Human1Uniform") == null)
            Assert.Ignore("Requires the local Human1 trial asset; see Assets/Art/Characters/Human1Trial/README.txt.");
    }

    [UnityTest]
    public IEnumerator PlayerShotShowsACompleteVisibleCycle()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        world.enabled = false;
        world.SetPause(false);
        float captureDelta = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60;
        try
        {
            SoldierActor player = world.Controlled;
            foreach (SoldierActor actor in world.Actors)
                if (actor != player) actor.gameObject.SetActive(false);
            Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(6, 0.12f, 4)), Is.True);
            player.transform.rotation = Quaternion.identity;
            player.Pitch = 0;
            Physics.SyncTransforms();
            world.StepSimulation(1);
            world.AimRifle(false);
            NraRifleman arms = Camera.main.GetComponentInChildren<NraRifleman>();
            Camera viewmodelCamera = Camera.main.transform.Find("First person viewmodel camera").GetComponent<Camera>();
            const string stock = "Batched Scanned worn rifle stock";
            Transform opposingRifle = world.Actors[3].GetComponentInChildren<KevinSkirmishStudy>(true).Rifle;
            Transform friendlyRifle = world.Actors[1].GetComponentInChildren<KevinSkirmishStudy>(true).Rifle;
            Bounds worldStock = opposingRifle.Find(stock).GetComponent<MeshFilter>().sharedMesh.bounds;
            Bounds friendlyStock = friendlyRifle.Find(stock).GetComponent<MeshFilter>().sharedMesh.bounds;
            Bounds viewStock = arms.Rifle.Find(stock).GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(opposingRifle.localScale, Is.EqualTo(Vector3.one * PrototypeArt.WorldServiceRifleScale));
            Assert.That(friendlyRifle.localScale, Is.EqualTo(opposingRifle.localScale));
            Assert.That(arms.Rifle.localScale, Is.EqualTo(Vector3.one),
                "The first-person rifle stays on its own viewmodel camera, not on the world-rifle scale.");
            Assert.That(worldStock.size.x, Is.GreaterThan(0.05f),
                "The world rifle stock should have a fuller silhouette for both teams.");
            Assert.That(friendlyStock.size, Is.EqualTo(worldStock.size),
                "Both teams should share the same world-rifle proportions.");
            Assert.That(viewStock.size.x, Is.GreaterThan(worldStock.size.x * 1.12f),
                "The first-person fore-end should remain fuller than the world model.");
            Assert.That(viewStock.size.z, Is.EqualTo(worldStock.size.z).Within(0.001f));
            Assert.That(viewmodelCamera.fieldOfView, Is.EqualTo(62),
                "Only the street-combat viewmodel camera should enlarge the rifle in frame.");
            const string cuffs = "Tunic placket and cuffs";
            GameObject originalArms = Resources.Load<GameObject>("Characters/NraFirstPersonArms");
            Mesh Cuffs(GameObject model) => Array.Find(model.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                skin => skin.enabled && skin.name == cuffs).sharedMesh;
            Assert.That(Cuffs(arms.gameObject).bounds.size.z,
                Is.GreaterThan(Cuffs(originalArms).bounds.size.z * 1.08f),
                "The first-person cuffs should gain volume without resizing the hand rig.");

            Vector3 readyPosition = arms.Rifle.localPosition;
            PrototypeSmokeTests.SaveRifleView("player-viewmodel-ready");
            world.AimRifle(true);
            Assert.That(world.IsAiming, Is.True);
            Assert.That(viewmodelCamera.WorldToViewportPoint(world.PlayerFrontSight).x, Is.EqualTo(0.5f).Within(0.002f));
            Assert.That(viewmodelCamera.WorldToViewportPoint(world.PlayerFrontSight).y, Is.EqualTo(0.5f).Within(0.002f));
            Vector3 stockHeel = arms.Rifle.TransformPoint(new Vector3(0, -0.055f, -0.423f));
            Assert.That(viewmodelCamera.WorldToViewportPoint(stockHeel).z, Is.LessThan(viewmodelCamera.nearClipPlane),
                "The near end of the wooden stock should be out of the aimed composition.");
            Assert.That(Camera.main.WorldToViewportPoint(stockHeel).z, Is.GreaterThan(0),
                "The viewmodel push-in must not move the actual aiming camera.");
            const string knobPath = "Moving service rifle bolt/Batched Service rifle bolt knob";
            Transform boltKnob = arms.Rifle.Find(knobPath);
            Assert.That(boltKnob, Is.Not.Null);
            Bounds knobBounds = boltKnob.GetComponent<MeshFilter>().sharedMesh.bounds;
            Bounds worldKnobBounds = friendlyRifle.Find(knobPath).GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(knobBounds.size, Is.EqualTo(worldKnobBounds.size));
            Assert.That(knobBounds.center.x - worldKnobBounds.center.x, Is.InRange(0.024f, 0.03f),
                "Only the first-person stem should carry its same-sized knob farther off the receiver.");
            Transform boltSteel = boltKnob.parent.Find("Batched Service rifle bolt steel");
            Mesh boltMesh = boltSteel.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(boltMesh.bounds.max.x, Is.GreaterThan(knobBounds.min.x + 0.01f),
                "The modeled stem must reach inside the knob rather than leave it floating.");
            Vector3[] boltVertices = boltMesh.vertices;
            float StemThickness(float x)
            {
                float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
                foreach (Vector3 vertex in boltVertices)
                {
                    if (Mathf.Abs(vertex.x - x) > 0.002f) continue;
                    bottom = Mathf.Min(bottom, vertex.y);
                    top = Mathf.Max(top, vertex.y);
                }
                return (top - bottom) / knobBounds.size.y;
            }
            Assert.That(StemThickness(0.021f), Is.InRange(0.58f, 0.68f),
                "The stem should widen visibly at its junction with the receiver.");
            Assert.That(StemThickness(0.052f), Is.InRange(0.38f, 0.46f),
                "The stem should taper toward the ball without looking like a thin, uniform rod.");
            Vector3 knobScreen = viewmodelCamera.WorldToViewportPoint(boltKnob.TransformPoint(knobBounds.center));
            Assert.That(knobScreen.x, Is.InRange(0.5f, 0.9f));
            Assert.That(knobScreen.y, Is.InRange(0.1f, 0.9f));
            Assert.That(knobScreen.z, Is.GreaterThan(viewmodelCamera.nearClipPlane));
            PrototypeSmokeTests.SaveRifleView("player-viewmodel-aimed");
            world.AimRifle(false);
            float readyMuzzleHeight = viewmodelCamera.WorldToViewportPoint(world.PlayerMuzzle).y;
            PrototypeFeedback feedback = world.GetComponent<PrototypeFeedback>();
            feedback.Observe(player, 0);
            Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted),
                $"paused={world.Simulation.Paused}, locked={world.Simulation.InputLocked}, blocked={world.MuzzleBlocked}, restriction={world.ShotRestriction}");
            ServiceRifleAction action = arms.Rifle.GetComponent<ServiceRifleAction>();
            Assert.That(knobBounds.size.x, Is.EqualTo(0.04f).Within(0.001f));
            float peak = 0, hand = 0, sideways = 0, lift = 0, muzzleRise = 0;
            bool sawEjectedCase = false;
            bool sawSmokeAfterFlash = false;
            Vector3 casingStart = default;
            float casingTravel = 0, ejectionTime = 0;
            ParticleSystem smoke = arms.Rifle.GetComponentInChildren<ParticleSystem>();
            Assert.That(smoke, Is.Not.Null);
            Assert.That(opposingRifle.GetComponentInChildren<ParticleSystem>(), Is.Null,
                "The muzzle haze should only be rendered on the first-person overlay.");
            Assert.That(action.MuzzleFlashActive, Is.True, "A shot should show a brief flash at the visible muzzle.");
            for (int frame = 0; frame < 60; frame++)
            {
                world.StepSimulation(1f / 60);
                feedback.Observe(player, 1f / 60);
                world.AimRifle(false);
                yield return null;
                sawSmokeAfterFlash |= !action.MuzzleFlashActive && smoke.particleCount > 0;
                peak = Mathf.Max(peak, action.BoltRetraction);
                hand = Mathf.Max(hand, action.HandWeight);
                if (action.LatestEjectedCase != null)
                {
                    if (!sawEjectedCase)
                    {
                        casingStart = action.LatestEjectedCase.position;
                        sawEjectedCase = true;
                        ejectionTime = (frame + 1) / 60f;
                    }
                    casingTravel = Mathf.Max(casingTravel,
                        Vector3.Distance(casingStart, action.LatestEjectedCase.position));
                }
                sideways = Mathf.Max(sideways, readyPosition.x - arms.Rifle.localPosition.x);
                lift = Mathf.Max(lift, arms.Rifle.localPosition.y - readyPosition.y);
                if (action.HandWeight > 0.9f && feedback.Recoil == 0)
                    muzzleRise = Mathf.Max(muzzleRise,
                        viewmodelCamera.WorldToViewportPoint(world.PlayerMuzzle).y - readyMuzzleHeight);
                if (action.HandWeight > 0.9f)
                {
                    Vector3 grip = viewmodelCamera.WorldToViewportPoint(action.OperatingPalm);
                    Assert.That(grip.x, Is.InRange(0.03f, 0.97f));
                    Assert.That(grip.y, Is.InRange(0.05f, 0.95f),
                        $"The bolt hand should stay in view during operation (frame {frame + 1}).");
                    Assert.That(grip.z, Is.GreaterThan(0));
                }
                if (frame % 3 == 0) PrototypeSmokeTests.SaveRifleView("player-cycle-" + frame);
            }
            Assert.That(peak, Is.GreaterThan(0.09f));
            Assert.That(hand, Is.GreaterThan(0.95f));
            Assert.That(sideways, Is.GreaterThan(0.05f), "The rifle should shift inward so the bolt stays visible.");
            Assert.That(lift, Is.LessThan(0.07f), "Cycling should not lift the entire rifle into the center of the view.");
            Assert.That(muzzleRise, Is.LessThan(0.04f), "Once recoil settles, cycling should keep the muzzle near its ready screen height.");
            Assert.That(sawEjectedCase, Is.True, "The bolt should eject a spent casing during its rearward travel.");
            Assert.That(ejectionTime, Is.InRange(0.40f, 0.48f), "The recoil and operating hand should read before ejection.");
            Assert.That(casingTravel, Is.GreaterThan(0.03f), "The casing should visibly travel away from the receiver.");
            Assert.That(sawSmokeAfterFlash, Is.True, "A small puff should linger after the bright flash.");
            Assert.That(smoke.particleCount, Is.Zero, "A single shot should not leave a persistent cloud.");
            Assert.That(player.State.Weapon.IsCycling, Is.False);
            Assert.That(action.BoltRetraction, Is.LessThan(0.001f));

            world.AimRifle(true);
            Transform middleRoot = arms.Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Vector3 settledPalm = arms.Rifle.InverseTransformPoint(middleRoot.position);
            var cues = new List<(float time, AudioClip clip, float gain)>();
            float cueTime = 0;
            void RecordCue(AudioClip clip, float gain) => cues.Add((cueTime, clip, gain));
            feedback.FirstPersonRifleCue += RecordCue;
            Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
            Camera worldCamera = Camera.main;
            float previousFov = worldCamera.fieldOfView;
            Transform middleJoint = arms.Animator.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate);
            Transform middleTip = arms.Animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
            Vector3 previousPalm = settledPalm;
            float approachBend = 0, closedBend = 0, releaseBend = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                cueTime = (frame + 1) / 60f;
                world.StepSimulation(1f / 60);
                feedback.Observe(player, 1f / 60);
                world.AimRifle(true);
                yield return null;
                float currentFov = worldCamera.fieldOfView;
                Assert.That(Mathf.Abs(currentFov - previousFov), Is.LessThan(1.5f),
                    $"The held-aim view should not snap at frame {frame + 1}.");
                Assert.That(currentFov, Is.InRange(47.99f, 52.01f), "The background must stay near aimed zoom.");
                previousFov = currentFov;
                Vector3 muzzle = viewmodelCamera.WorldToViewportPoint(world.PlayerMuzzle);
                Assert.That(muzzle.x, Is.InRange(0.44f, 0.56f));
                Assert.That(muzzle.y, Is.InRange(0.40f, 0.60f),
                    $"The rifle must stay near the sight line instead of dropping into its hip pose (frame {frame + 1}).");
                if (frame == 9 || frame == 20 || frame == 35)
                {
                    float bend = Vector3.Angle(middleJoint.position - middleRoot.position,
                        middleTip.position - middleJoint.position);
                    Vector3 palm = viewmodelCamera.WorldToViewportPoint(middleRoot.position);
                    Assert.That(palm.x, Is.InRange(0.50f, 0.97f));
                    Assert.That(palm.y, Is.InRange(0.15f, 0.90f));
                    if (frame == 9)
                    {
                        approachBend = bend;
                        Transform index = arms.Animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                        Transform little = arms.Animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
                        Vector3 wrist = arms.RightHand.position;
                        Vector3 palmNormal = Vector3.Cross(index.position - wrist, little.position - wrist).normalized;
                        Vector3 towardsCamera = (viewmodelCamera.transform.position - wrist).normalized;
                        Assert.That(Mathf.Abs(Vector3.Dot(palmNormal, towardsCamera)), Is.LessThan(0.9f),
                            "The approaching hand should turn into the bolt rather than present its full palm to the camera.");
                        Vector3 localKnuckle = boltKnob.InverseTransformPoint(middleRoot.position);
                        Assert.That(localKnuckle.x - knobBounds.center.x, Is.InRange(-0.035f, 0.015f),
                            "The approaching palm must already be close to the knob, rather than flare off to the right.");
                    }
                    if (frame == 20) closedBend = bend;
                    if (frame == 35) releaseBend = bend;
                }
                if (frame == 20)
                {
                    Assert.That(world.IsAiming, Is.False);
                    Vector3 grip = viewmodelCamera.WorldToViewportPoint(action.OperatingPalm);
                    Assert.That(grip.x, Is.InRange(0.54f, 0.94f));
                    Assert.That(grip.y, Is.GreaterThan(0.16f), "The operating hand should read above the bottom edge.");
                }
                if (frame == 32)
                {
                    Vector3 grip = boltKnob.InverseTransformPoint(middleRoot.position);
                    Assert.That(Mathf.Abs(grip.x - knobBounds.center.x), Is.LessThan(0.014f),
                        "The actual hand must follow the extended knob, not reach for its old position.");
                    Assert.That(Vector3.Distance(grip, knobBounds.center), Is.InRange(0.017f, 0.038f));
                }
                if (frame == 40)
                {
                    Assert.That(player.State.Weapon.IsCycling, Is.False, "Optical settle must not extend the firing lock.");
                    Assert.That(world.IsAiming, Is.True, "The weapon should already be aligned when its cycle closes.");
                    Assert.That(currentFov, Is.EqualTo(48).Within(0.05f));
                    Assert.That(Vector2.Distance(viewmodelCamera.WorldToViewportPoint(world.PlayerFrontSight),
                        new Vector2(0.5f, 0.5f)), Is.LessThan(0.002f));
                    Assert.That(Vector3.Distance(arms.Rifle.InverseTransformPoint(middleRoot.position), settledPalm),
                        Is.InRange(0.022f, 0.05f), "The sight should settle before the final visible hand follow-through.");
                }
                Vector3 currentPalm = arms.Rifle.InverseTransformPoint(middleRoot.position);
                if (frame >= 37 && frame <= 50)
                {
                    Assert.That(Vector3.Distance(currentPalm, previousPalm), Is.LessThan(0.045f),
                        $"Settling the hand must not snap across the cycle boundary (frame {frame + 1}).");
                    Assert.That(currentPalm.z, Is.LessThanOrEqualTo(previousPalm.z + 0.002f),
                        $"The hand must not reach forward again on its way back to the grip (frame {frame + 1}).");
                }
                previousPalm = currentPalm;
                if (frame % 2 == 0) PrototypeSmokeTests.SaveRifleView("player-aimed-cycle-" + frame.ToString("D2"));
            }
            Assert.That(worldCamera.fieldOfView, Is.EqualTo(48).Within(0.05f));
            Assert.That(closedBend - approachBend, Is.GreaterThan(25),
                "The moving skinned fingers should visibly close around the bolt after the open approach.");
            Assert.That(releaseBend - approachBend, Is.GreaterThan(20),
                "The releasing fingers should stay more relaxed than the fully open hand on approach.");
            Assert.That(Vector3.Distance(arms.Rifle.InverseTransformPoint(middleRoot.position), settledPalm), Is.LessThan(0.003f));
            Vector3 restoredSight = viewmodelCamera.WorldToViewportPoint(world.PlayerFrontSight);
            Assert.That(Vector2.Distance(restoredSight, new Vector2(0.5f, 0.5f)), Is.LessThan(0.002f));
            feedback.FirstPersonRifleCue -= RecordCue;
            Assert.That(cues.ConvertAll(cue => cue.clip.name),
                Is.EqualTo(new[] { "Rifle report", "Bolt lift", "Bolt slide", "Bolt back", "Bolt lock" }));
            Assert.That(cues[2].time + cues[2].clip.length, Is.GreaterThan(cues[3].time),
                "The moving bolt's slide should continue into the casing beat.");
            Assert.That(cues[3].time, Is.EqualTo(ejectionTime).Within(1f / 60));
            SaveRifleAudio("player-aimed-cycle.wav", cues, 1);

            Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
            world.StepSimulation(WeaponState.CycleDuration);
            world.AimRifle(true);
            Assert.That(action.HandWeight, Is.GreaterThan(0.1f), "The hand should still be settling at the firing boundary.");
            Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted),
                "The visual hand return must not delay the next shot.");
            world.AimRifle(true);
            Assert.That(action.HandWeight, Is.Zero, "A new shot should clear the previous cycle's cosmetic settle.");
        }
        finally
        {
            Time.captureDeltaTime = captureDelta;
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator OpposingSkirmishGaitKeepsItsOwnSkinAndCombatGrip()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        world.enabled = false;
        world.SetPause(false);
        float previousCaptureDelta = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 30;
        var soleMesh = new Mesh();
        try
        {
            SoldierActor enemy = world.Actors[3];
            foreach (SoldierActor actor in world.Actors)
                if (actor != enemy) actor.gameObject.SetActive(false);
            Assert.That(enemy.GetComponent<NavMeshAgent>().Warp(world.Actors[1].transform.position), Is.True);
            enemy.GetComponent<NavMeshAgent>().enabled = false;
            enemy.transform.rotation = Quaternion.identity;
            var visual = enemy.GetComponentInChildren<KevinSkirmishStudy>(true);
            Assert.That(visual, Is.Not.Null, "The opposing skirmish soldier must use the coherent native animation path.");
            GameObject original = Resources.Load<GameObject>("Characters/OpposingRifleman");
            var transfer = visual.GetComponent<AoaiRigTransfer>();
            Assert.That(transfer.sourcePrefab, Is.SameAs(original), "Enemy art must not be replaced with Human1.");
            foreach (Renderer part in visual.Renderers)
            {
                if (!(part is SkinnedMeshRenderer skin)) continue;
                var originalSkin = Array.Find(original.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    item => item.name == skin.name);
                Assert.That(originalSkin, Is.Not.Null, skin.name);
                Assert.That(skin.sharedMesh, Is.SameAs(originalSkin.sharedMesh), skin.name + " bind poses");
                Assert.That(skin.sharedMaterials, Is.EqualTo(originalSkin.sharedMaterials), skin.name + " enemy materials");
            }
            Animator rig = visual.Animator;
            var intent = (Transform)typeof(SoldierActor).GetField("rifle", BindingFlags.NonPublic |
                BindingFlags.Instance).GetValue(enemy);
            intent.rotation = enemy.transform.rotation;
            Camera camera = Camera.main;
            camera.transform.Find("First person viewmodel camera").gameObject.SetActive(false);
            camera.fieldOfView = 42;
            Vector3 focus = enemy.transform.position + Vector3.up;
            camera.transform.SetPositionAndRotation(focus + enemy.transform.right * 3.1f,
                Quaternion.LookRotation(-enemy.transform.right));
            Transform leftFoot = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = rig.GetBoneTransform(HumanBodyBones.RightFoot);
            var soles = Array.Find(visual.Renderers, part => part.name == "Layered shoe soles") as SkinnedMeshRenderer;
            Assert.That(Physics.Raycast(enemy.transform.position + Vector3.up * 0.3f, Vector3.down,
                out RaycastHit ground, 1, 1, QueryTriggerInteraction.Ignore), Is.True);
            foreach (var movement in new[]
            {
                (name: "walk", velocity: Vector3.forward * 1.5f),
                (name: "jog", velocity: Vector3.forward * 3.15f),
                (name: "backward", velocity: Vector3.back * 1.5f),
                (name: "strafe", velocity: Vector3.right * 1.5f)
            })
            {
                float minimumStride = float.PositiveInfinity, maximumStride = float.NegativeInfinity;
                Vector3 previousLeft = leftFoot.position, previousRight = rightFoot.position;
                for (int frame = 0; frame < 90; frame++)
                {
                    enemy.RefinedVisual.DriveCombat(1f / 30, movement.velocity, false, intent,
                        Stance.Standing, enemy.State.Weapon);
                    visual.Step(movement.velocity, Stance.Standing, enemy.State.Weapon);
                    yield return null;
                    float stride = Vector3.Dot(leftFoot.position - rightFoot.position, movement.velocity.normalized);
                    minimumStride = Mathf.Min(minimumStride, stride);
                    maximumStride = Mathf.Max(maximumStride, stride);
                    soles.BakeMesh(soleMesh);
                    float bottom = float.PositiveInfinity;
                    foreach (Vector3 vertex in soleMesh.vertices)
                        bottom = Mathf.Min(bottom, soles.transform.TransformPoint(vertex).y);
                    Assert.That(bottom - ground.point.y, Is.InRange(-0.003f, 0.009f),
                        movement.name + " must keep the actual supporting shoe sole at ground level.");
                    float maximumFootStep = movement.name == "jog" ? 0.3f : 0.2f;
                    Assert.That(Vector3.Distance(leftFoot.position, previousLeft), Is.LessThan(maximumFootStep), movement.name);
                    Assert.That(Vector3.Distance(rightFoot.position, previousRight), Is.LessThan(maximumFootStep), movement.name);
                    previousLeft = leftFoot.position;
                    previousRight = rightFoot.position;
                    if (frame % 3 == 0) PrototypeSmokeTests.SaveRifleView("opposing-" + movement.name + "-" + frame);
                }
                Assert.That(maximumStride - minimumStride, Is.GreaterThan(0.3f), movement.name);
            }
            foreach (Stance stance in new[] { Stance.Standing, Stance.Crouching, Stance.Prone })
            {
                for (int frame = 0; frame < 45; frame++)
                {
                    enemy.RefinedVisual.DriveCombat(1f / 30, Vector3.zero, true, intent,
                        stance, enemy.State.Weapon);
                    visual.Step(Vector3.zero, stance, enemy.State.Weapon);
                    yield return null;
                }
                PrototypeSmokeTests.SaveRifleView("opposing-" + stance + "-aim-side");
                Assert.That(visual.WeaponAligned, Is.True,
                    "The opposing soldier must still grip and aim its visible rifle: " + stance);
            }
        }
        finally
        {
            UnityEngine.Object.Destroy(soleMesh);
            Time.captureDeltaTime = previousCaptureDelta;
            world.SetPause(true);
        }
    }

    private static void CaptureHuman1Motion(SoldierActor actor, KevinSkirmishStudy visual, string pose)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"))) return;
        Camera camera = Camera.main;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        Vector3 focus = actor.transform.position + Vector3.up;
        Vector3 side = focus + actor.transform.right * 3f;
        camera.transform.SetPositionAndRotation(side, Quaternion.LookRotation(focus - side));
        PrototypeSmokeTests.SaveRifleView("human1-motion-" + pose + "-side");
        camera.transform.SetPositionAndRotation(position, rotation);
    }

    private static void AssertHuman1SightLine(KevinSkirmishStudy visual)
    {
        var eyes = Array.Find(visual.Renderers, part => part.name == "Human1 Eyes") as SkinnedMeshRenderer;
        var mesh = new Mesh();
        try
        {
            eyes.BakeMesh(mesh);
            Vector3 eye = eyes.transform.TransformPoint(mesh.bounds.center) + visual.transform.right * 0.032f;
            Vector3 local = visual.Rifle.InverseTransformPoint(eye);
            Assert.That(Mathf.Abs(local.x), Is.LessThan(0.025f), "The visible eye must align across the rifle sights.");
            Assert.That(local.y, Is.InRange(0.02f, 0.065f), "The rifle must be below the visible eye, not over the helmet.");
            Assert.That(local.z, Is.InRange(-0.45f, -0.22f), "The eye must stay behind the receiver.");
        }
        finally { UnityEngine.Object.Destroy(mesh); }
    }
#endif

    [UnitySetUp]
    public IEnumerator LoadMenu()
    {
#if UNITY_EDITOR
        hadTrialPreference = UnityEditor.EditorPrefs.HasKey(Human1SkirmishAppearance.EditorPreferenceKey);
        trialPreference = UnityEditor.EditorPrefs.GetBool(Human1SkirmishAppearance.EditorPreferenceKey);
        UnityEditor.EditorPrefs.SetBool(Human1SkirmishAppearance.EditorPreferenceKey, false);
#endif
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.MenuScene);
        yield return null;
        launcher = ReviewLauncher.Instance;
        Assert.That(launcher, Is.Not.Null);
        Assert.That(launcher.InMenu, Is.True);
    }

    [UnityTearDown]
    public IEnumerator UnloadReview()
    {
        if (launcher != null) UnityEngine.Object.Destroy(launcher.gameObject);
        Time.timeScale = 1;
        Cursor.lockState = CursorLockMode.None;
        Scene current = SceneManager.GetActiveScene();
        Scene empty = SceneManager.CreateScene("Offline review test cleanup");
        SceneManager.SetActiveScene(empty);
        yield return SceneManager.UnloadSceneAsync(current);
#if UNITY_EDITOR
        if (hadTrialPreference) UnityEditor.EditorPrefs.SetBool(Human1SkirmishAppearance.EditorPreferenceKey, trialPreference);
        else UnityEditor.EditorPrefs.DeleteKey(Human1SkirmishAppearance.EditorPreferenceKey);
#endif
    }

    [UnityTest]
    public IEnumerator AllSixEntriesReturnToOneMenuWithoutExtraCamerasOrListeners()
    {
        ReviewLauncher original = launcher;
        ControlSettingsStore controls = launcher.Controls;
        foreach (ReviewMode mode in new[] { ReviewMode.Sandbox, ReviewMode.Defense, ReviewMode.Rifleman, ReviewMode.Street,
            ReviewMode.StreetCombat, ReviewMode.Skirmish })
        {
            Assert.That(launcher.Open(mode), Is.True);
            Assert.That(launcher.ReturnToMenu(), Is.False, "A pending load must not accept another navigation.");
            yield return WaitForLoad();
            Assert.That(launcher.InMenu, Is.False);
            AssertOneCameraAndListener(mode == ReviewMode.Rifleman || mode == ReviewMode.Street ? 1 : 2);
            if (mode == ReviewMode.Sandbox || mode == ReviewMode.Defense || mode == ReviewMode.StreetCombat ||
                mode == ReviewMode.Skirmish)
            {
                PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
                Assert.That(world, Is.Not.Null);
                Assert.That(world.IsReady, Is.True, world.FatalError);
                Assert.That(world.Controls, Is.SameAs(controls));
                Assert.That(world.DetailedCharacters, Is.True);
                foreach (SoldierActor actor in world.Actors)
                    Assert.That(actor.RefinedVisual, Is.Not.Null, $"{mode}: {actor.name}");
                Assert.That(world.Controlled.State.Health, Is.EqualTo(100));
                Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(5));
                if (mode == ReviewMode.Skirmish)
                {
                    Assert.That(world.Mission, Is.Null);
                    Assert.That(world.Skirmish, Is.Not.Null);
                    Assert.That(world.Skirmish.Result, Is.EqualTo(SkirmishResult.InProgress));
                    Assert.That(world.LivingFriends, Is.EqualTo(3));
                    Assert.That(world.LivingEnemies, Is.EqualTo(3));
                    Assert.That(world.CombatEnabled, Is.True);
                }
                else if (mode != ReviewMode.Sandbox)
                {
                    Assert.That(world.Mission, Is.Not.Null);
                    Assert.That(world.Mission.Phase, Is.EqualTo(DefensePhase.Preparing));
                    Assert.That(world.CombatEnabled, Is.True);
                }
                else
                {
                    Assert.That(world.Mission, Is.Null);
                    world.Controlled.State.TakeDamage(40);
                    world.Controlled.State.Weapon.Fire();
                }
            }
            else
            {
                WarehouseStreetStudy street = UnityEngine.Object.FindFirstObjectByType<WarehouseStreetStudy>();
                Assert.That(street, Is.Not.Null);
                Assert.That(street.IsReady, Is.True, street.FatalError);
                if (mode == ReviewMode.Rifleman)
                    Assert.That(UnityEngine.Object.FindFirstObjectByType<NraSoldierStudy>().IsReady, Is.True);
                else Assert.That(UnityEngine.Object.FindFirstObjectByType<NraSoldierStudy>(), Is.Null);
            }
            Assert.That(launcher.ReturnToMenu(), Is.True);
            yield return WaitForLoad();
            Assert.That(ReviewLauncher.Instance, Is.SameAs(original));
            Assert.That(launcher.Controls, Is.SameAs(controls));
            Assert.That(UnityEngine.Object.FindObjectsByType<ReviewLauncher>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(launcher.InMenu, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
            Assert.That(UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>(), Is.Null);
            Assert.That(UnityEngine.Object.FindFirstObjectByType<WarehouseStreetStudy>(), Is.Null);
            AssertOneCameraAndListener();
        }
    }

    [UnityTest]
    public IEnumerator WarehouseDefenseUsesSkinnedSoldiersAndServiceRifle()
    {
        Assert.That(launcher.Open(ReviewMode.Defense), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        Assert.That(world.StreetCombat, Is.False);
        Assert.That(world.DetailedCharacters, Is.True);
        Assert.That(world.Mission.Phase, Is.EqualTo(DefensePhase.Preparing));
        Assert.That(world.Actors.Count, Is.EqualTo(3));
        SoldierActor teammate = world.Actors[1];
        Assert.That(teammate.RefinedVisual, Is.Not.Null);
        Assert.That(teammate.RefinedVisual.Animator.isHuman, Is.True);
        Assert.That(Array.Exists(teammate.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(),
            renderer => renderer.enabled), Is.True);
        Assert.That(teammate.transform.Find("Head").GetComponent<Renderer>().enabled, Is.False);
        Assert.That(Camera.main.transform.Find("First person viewmodel camera"), Is.Not.Null);

        world.enabled = false;
        world.Simulation.SetPaused(false);
        Time.timeScale = 1;
        world.Simulation.Tick(0.36f);
        world.AimRifle(true);
        Assert.That(world.MuzzleBlocked, Is.False);
        Assert.That(world.IsAiming, Is.True);
        world.AimRifle(false);
        Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(4));
        world.StepSimulation(12);
        Assert.That(world.LivingEnemies, Is.EqualTo(3));
        foreach (SoldierActor actor in world.Actors)
            Assert.That(actor.RefinedVisual, Is.Not.Null, actor.name);

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")))
        {
            Camera camera = Camera.main;
            camera.transform.Find("First person viewmodel camera").gameObject.SetActive(false);
            Vector3 target = teammate.transform.position + Vector3.up;
            camera.transform.SetPositionAndRotation(teammate.transform.position + new Vector3(1.7f, 1.4f, 3.2f),
                Quaternion.LookRotation(target - (teammate.transform.position + new Vector3(1.7f, 1.4f, 3.2f))));
            foreach (Renderer renderer in teammate.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = !renderer.transform.IsChildOf(teammate.RefinedVisual.transform);
            PrototypeSmokeTests.SaveRifleView("warehouse-character-before");
            teammate.RefreshVisuals(false);
            PrototypeSmokeTests.SaveRifleView("warehouse-character-after");
        }
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator StreetSkirmishRendersItsActualSkinnedSoldiers()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        Assert.That(world.Actors.Count, Is.EqualTo(6));
        foreach (SoldierActor actor in world.Actors)
        {
            Assert.That(actor.RefinedVisual, Is.Not.Null, actor.name);
            KevinSkirmishStudy replacement = actor.GetComponentInChildren<KevinSkirmishStudy>(true);
            Assert.That(replacement, Is.Not.Null, actor.name);
            SkinnedMeshRenderer[] pieces = replacement.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer tunic = Array.Find(pieces, renderer => renderer.name == "Tunic and long sleeves");
            Assert.That(tunic, Is.Not.Null, actor.name);
            if (replacement != null)
            {
                Transform hips = replacement.Animator.GetBoneTransform(HumanBodyBones.Hips);
                if (actor.Friendly)
                    Assert.That(hips.name, Is.EqualTo("B-hips"), "The default friendly retains the approved Kevin skeleton.");
                else
                    Assert.That(hips.name, Does.EndWith(" Pelvis"), "The opponent must retain its own original skeleton.");
                Assert.That(Array.Exists(tunic.bones, bone => bone == hips), Is.True);
                foreach (Renderer source in actor.RefinedVisual.GetComponentsInChildren<Renderer>(true))
                    Assert.That(source.forceRenderingOff, Is.True, "The original driver must remain invisible.");
            }
            Assert.That(tunic.sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null, actor.name);
            Assert.That(tunic.sharedMaterial.GetTexture("_BaseMap").name,
                Is.EqualTo(actor.Friendly ? "AOAI projected uniform" : "AOAI cotton twill albedo"), actor.name);
            Assert.That(tunic.sharedMaterial.GetTexture("_BumpMap"), Is.Not.Null, actor.name);
            Assert.That(tunic.sharedMaterial.GetTexture("_BumpMap").name, Is.EqualTo("AOAI cotton twill normal"), actor.name);
            if (actor.Friendly)
            {
                SkinnedMeshRenderer shoes = Array.Find(pieces, renderer => renderer.name == "Cloth shoes");
                Assert.That(shoes.sharedMaterial.name, Is.EqualTo("AOAI projected footwear"), actor.name);
                SkinnedMeshRenderer pouches = Array.Find(pieces, renderer => renderer.name == "Leather cartridge pouches");
                Assert.That(pouches, Is.Not.Null, actor.name);
                Assert.That(pouches.sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("AOAI worn leather albedo"), actor.name);
                Assert.That(pouches.sharedMaterial.GetTexture("_BumpMap").name, Is.EqualTo("AOAI worn leather normal"), actor.name);
            }
            SkinnedMeshRenderer neck = Array.Find(pieces, renderer => renderer.name == "Neck skin under collar");
            Assert.That(neck, Is.Not.Null, actor.name);
            Assert.That(neck.enabled && !neck.forceRenderingOff, Is.EqualTo(actor != world.Controlled), actor.name);
            SkinnedMeshRenderer strap = Array.Find(pieces,
                renderer => renderer.name == "Leather shoulder strap");
            if (actor.Friendly)
            {
                Assert.That(strap, Is.Not.Null, actor.name);
                Assert.That(strap.enabled && !strap.forceRenderingOff, Is.EqualTo(actor != world.Controlled), actor.name);
                Assert.That(strap.sharedMesh.vertexCount, Is.GreaterThan(0), actor.name);
            }
            else Assert.That(strap, Is.Null, "The opposing prototype must not inherit the NRA equipment.");
        }
        GameObject arms = Resources.Load<GameObject>("Characters/NraFirstPersonArms");
        Assert.That(arms, Is.Not.Null);
        Assert.That(Array.Exists(arms.GetComponentsInChildren<SkinnedMeshRenderer>(true),
            renderer => renderer.name == "Leather shoulder strap" || renderer.name == "Neck skin under collar"), Is.False);
        SoldierActor teammate = world.Actors[1];
        world.enabled = false;
        world.SetPause(true);
        foreach (SoldierActor actor in world.Actors)
            if (actor != teammate) actor.gameObject.SetActive(false);
        Camera camera = Camera.main;
        camera.transform.Find("First person viewmodel camera").gameObject.SetActive(false);
        Vector3 offset = teammate.transform.TransformDirection(new Vector3(1.15f, 1.38f, 2.45f));
        camera.transform.SetPositionAndRotation(teammate.transform.position + offset,
            Quaternion.LookRotation(teammate.transform.position + Vector3.up - (teammate.transform.position + offset)));
        camera.fieldOfView = 50;
        yield return null;
        PrototypeSmokeTests.SaveRifleView("skirmish-character-detail");
        offset = teammate.transform.TransformDirection(new Vector3(-1.15f, 1.38f, -2.45f));
        Vector3 rearPosition = teammate.transform.position + offset;
        camera.transform.SetPositionAndRotation(rearPosition,
            Quaternion.LookRotation(teammate.transform.position + Vector3.up - rearPosition));
        yield return null;
        PrototypeSmokeTests.SaveRifleView("skirmish-character-detail-back");
    }

    [UnityTest]
    public IEnumerator SkirmishAppearanceSurvivesControlAndRestartWithoutLeakingIntoDefense()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        world.enabled = false;
        SoldierActor oldControlled = world.Controlled;
        KevinSkirmishStudy oldVisual = oldControlled.GetComponentInChildren<KevinSkirmishStudy>(true);
        Assert.That(oldVisual.Renderers[0].forceRenderingOff, Is.True);
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(oldVisual.Renderers[0].forceRenderingOff, Is.False);
        SoldierActor casualty = world.Controlled;
        KevinSkirmishStudy casualtyVisual = casualty.GetComponentInChildren<KevinSkirmishStudy>(true);
        Assert.That(casualtyVisual.Renderers[0].forceRenderingOff, Is.True);
        SkinnedMeshRenderer actualTunic = Array.Find(casualtyVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true),
            part => part.name == "Tunic and long sleeves");
        Mesh transferredMesh = actualTunic.sharedMesh;
        casualty.State.TakeDamage(100);
        world.StepSimulation(2.3f);
        Assert.That(world.Controlled, Is.Not.SameAs(casualty));
        SkinnedMeshRenderer tunic = Array.Find(world.Controlled.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true),
            part => part.name == "Tunic and long sleeves");
        Assert.That(tunic.sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("AOAI projected uniform"));
        Assert.That(casualty.HasFallenVisual, Is.True);
        Assert.That(casualty.transform.Find("Fallen soldier").GetComponentInChildren<KevinSkirmishStudy>(true),
            Is.SameAs(casualtyVisual), "The corpse must retain the visible skeleton.");
        Assert.That(actualTunic.forceRenderingOff, Is.False);
        Assert.That(casualty.transform.Find("Dropped rifle"), Is.SameAs(casualtyVisual.Rifle));

        SoldierActor enemyCasualty = world.Actors[3];
        KevinSkirmishStudy enemyVisual = enemyCasualty.GetComponentInChildren<KevinSkirmishStudy>(true);
        var enemySkin = Array.Find(enemyVisual.Renderers, part => part.name == "Tunic and long sleeves")
            as SkinnedMeshRenderer;
        Mesh enemyOriginalMesh = enemySkin.sharedMesh;
        enemyCasualty.State.TakeDamage(100);
        world.StepSimulation(2.3f);
        Assert.That(enemyCasualty.HasFallenVisual, Is.True);
        Assert.That(enemyCasualty.transform.Find("Fallen soldier").GetComponentInChildren<KevinSkirmishStudy>(true),
            Is.SameAs(enemyVisual));
        Assert.That(enemySkin.forceRenderingOff, Is.False);
        Assert.That(enemyCasualty.transform.Find("Dropped rifle"), Is.SameAs(enemyVisual.Rifle));
        Assert.That(enemyVisual.Animator.enabled, Is.False);

        world.StartSkirmish();
        yield return null;
        yield return null;
        Assert.That(transferredMesh == null, Is.True, "Restart must release the generated skin mesh.");
        Assert.That(enemyVisual == null, Is.True, "Restart must release the opposing visible rig and corpse.");
        Assert.That(enemyOriginalMesh != null, Is.True, "Restart must not destroy the opponent's original asset mesh.");
        Assert.That(world.LivingFriends, Is.EqualTo(3));
        foreach (SoldierActor actor in world.Actors)
        {
            tunic = Array.Find(actor.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                part => part.name == "Tunic and long sleeves");
            Assert.That(tunic.sharedMaterial.GetTexture("_BaseMap").name,
                Is.EqualTo(actor.Friendly ? "AOAI projected uniform" : "AOAI cotton twill albedo"));
        }

        world.StartDefense();
        foreach (SoldierActor actor in world.Actors)
        {
            tunic = Array.Find(actor.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                part => part.name == "Tunic and long sleeves");
            Assert.That(tunic.sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("AOAI cotton twill albedo"));
        }
    }

    [UnityTest]
    public IEnumerator KevinSkirmishAiUsesTheVisibleMuzzleAndRespectsTeammates()
    {
        yield return SkirmishAiUsesTheVisibleMuzzleAndRespectsTeammates(false);
    }

    [UnityTest]
    public IEnumerator OpposingSkirmishAiUsesTheVisibleMuzzleAndRespectsTeammates()
    {
        yield return SkirmishAiUsesTheVisibleMuzzleAndRespectsTeammates(true);
    }

    private IEnumerator SkirmishAiUsesTheVisibleMuzzleAndRespectsTeammates(bool opposing)
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        world.enabled = false;
        world.SetPause(false);
        float previousCaptureDelta = Time.captureDeltaTime;
        UnityEngine.Random.State previousRandom = UnityEngine.Random.state;
        Time.captureDeltaTime = 1f / 60;
        UnityEngine.Random.InitState(1937);
        try
        {
            SoldierActor shooter = world.Actors[opposing ? 3 : 1], blocker = world.Actors[opposing ? 4 : 2],
                target = world.Actors[opposing ? 1 : 3];
            KevinSkirmishStudy visual = shooter.GetComponentInChildren<KevinSkirmishStudy>(true);
            foreach (SoldierActor actor in world.Actors)
                if (actor != shooter && actor != blocker && actor != target) actor.gameObject.SetActive(false);
            Vector3 start = world.Actors[1].transform.position;
            if (opposing) Assert.That(shooter.GetComponent<NavMeshAgent>().Warp(start), Is.True);
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(start + Vector3.forward * 8), Is.True);
            Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(start + Vector3.left * 3), Is.True);
            shooter.transform.rotation = Quaternion.identity;
            Transform intent = (Transform)typeof(SoldierActor).GetField("rifle", BindingFlags.NonPublic |
                BindingFlags.Instance).GetValue(shooter);
            intent.rotation = Quaternion.LookRotation(target.Eye - shooter.Eye);
            var order = new SquadMoveOrder(start, Vector3.forward, false, false);
            FieldInfo shotCooldown = typeof(SoldierActor).GetField("nextShot", BindingFlags.NonPublic |
                BindingFlags.Instance);
            shotCooldown.SetValue(shooter, float.PositiveInfinity);
            for (int i = 0; i < 75; i++)
            {
                world.Simulation.Tick(1f / 60);
                shooter.RefinedVisual.DriveCombat(1f / 60, Vector3.zero, true, intent,
                    Stance.Standing, shooter.State.Weapon);
                visual.Step(Vector3.zero, Stance.Standing, shooter.State.Weapon);
                shooter.StepAi(world, order, 1f / 60);
                yield return null;
            }
            Vector3 lane = Vector3.Lerp(shooter.Muzzle, target.Eye, 0.3f);
            Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(
                new Vector3(lane.x + (opposing ? 0 : 0.27f), start.y, lane.z)), Is.True);
            Physics.SyncTransforms();
            if (opposing)
            {
                Vector3 blockedAim = target.Eye - shooter.Muzzle;
                Assert.That(Physics.Raycast(shooter.Muzzle, blockedAim.normalized, out RaycastHit blockedHit,
                    blockedAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(blockedHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(blocker));
            }
            shotCooldown.SetValue(shooter, (float)world.Simulation.Elapsed);
            for (int i = 0; i < 180; i++)
            {
                world.Simulation.Tick(1f / 60);
                shooter.StepVisuals(1f / 60);
                shooter.StepAi(world, order, 1f / 60);
                shooter.RefreshVisuals(false);
                yield return null;
                Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5),
                    $"Blocked frame {i}; muzzle={shooter.Muzzle:F4}; blocker={blocker.transform.position:F4}; " +
                    $"shooter={shooter.transform.position:F4}; target={target.transform.position:F4}");
            }
            if (!opposing)
            {
                Vector3 eyeAim = target.Eye - shooter.Eye;
                Assert.That(Physics.Raycast(shooter.Eye, eyeAim.normalized, out RaycastHit eyeHit,
                    eyeAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(eyeHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
                Vector3 muzzleAim = target.Eye - shooter.Muzzle;
                Assert.That(Physics.Raycast(shooter.Muzzle, muzzleAim.normalized, out RaycastHit muzzleHit,
                    muzzleAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(muzzleHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(blocker));
            }
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5),
                "The AI must not shoot through a teammate.");
            Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(start + Vector3.left * 3), Is.True);
            Physics.SyncTransforms();
            bool fired = false;
            for (int i = 0; i < 300 && !fired; i++)
            {
                world.Simulation.Tick(1f / 60);
                shooter.StepVisuals(1f / 60);
                shooter.StepAi(world, order, 1f / 60);
                shooter.RefreshVisuals(false);
                if (shooter.State.Weapon.Rounds < WeaponState.Capacity)
                {
                    fired = true;
                    Assert.That(visual.WeaponAligned, Is.True);
                    Assert.That(Vector3.Distance(shooter.Muzzle,
                        visual.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle)), Is.LessThan(0.001f));
                    LineRenderer trace = Array.Find(world.GetComponentsInChildren<LineRenderer>(), line => line.name == "Shot");
                    Assert.That(trace, Is.Not.Null);
                    Assert.That(Vector3.Distance(trace.GetPosition(0), shooter.Muzzle), Is.LessThan(0.001f),
                        "The physical trace must originate at the visible rifle.");
                }
                yield return null;
            }
            Assert.That(fired, Is.True, "The AI must recover and shoot after its teammate clears the lane.");
        }
        finally
        {
            UnityEngine.Random.state = previousRandom;
            Time.captureDeltaTime = previousCaptureDelta;
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator KevinProneCrawlTransitionIsContinuous()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        world.enabled = false;
        world.SetPause(false);
        float previousCaptureDelta = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60;
        var baked = new Mesh();
        GameObject reviewGround = null;
        try
        {
            SoldierActor actor = world.Actors[1];
            KevinSkirmishStudy visual = actor.GetComponentInChildren<KevinSkirmishStudy>(true);
            Transform intent = (Transform)typeof(SoldierActor).GetField("rifle", BindingFlags.NonPublic |
                BindingFlags.Instance).GetValue(actor);
            Transform[] joints = {
                visual.Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                visual.Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                visual.Animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                visual.Animator.GetBoneTransform(HumanBodyBones.RightFoot)
            };
            Vector3[] previous = new Vector3[joints.Length];
            float maximumStep = 0, minimumSurface = float.PositiveInfinity;
            float minimumTorsoSurface = float.PositiveInfinity;
            SkinnedMeshRenderer trousers = Array.Find(visual.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                skin => skin.name == "Period trousers");
            SkinnedMeshRenderer tunic = Array.Find(visual.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                skin => skin.name == "Tunic and long sleeves");
            Assert.That(Physics.Raycast(actor.transform.position + Vector3.up * 0.3f, Vector3.down,
                out RaycastHit ground, 1, 1, QueryTriggerInteraction.Ignore), Is.True);
            for (int frame = 0; frame < 300; frame++)
            {
                Stance stance = frame >= 45 && frame < 255 ? Stance.Prone : Stance.Standing;
                Vector3 velocity = frame >= 100 && frame < 220 ? actor.transform.forward * 0.8f : Vector3.zero;
                actor.RefinedVisual.DriveCombat(1f / 60, velocity, false, intent, stance, actor.State.Weapon);
                visual.Step(velocity, stance, actor.State.Weapon);
                yield return null;
                if (frame >= 90 && frame < 220 && frame % 5 == 0)
                {
                    trousers.BakeMesh(baked);
                    foreach (Vector3 vertex in baked.vertices)
                        minimumSurface = Mathf.Min(minimumSurface, trousers.transform.TransformPoint(vertex).y - ground.point.y);
                    tunic.BakeMesh(baked);
                    foreach (Vector3 vertex in baked.vertices)
                        minimumTorsoSurface = Mathf.Min(minimumTorsoSurface,
                            tunic.transform.TransformPoint(vertex).y - ground.point.y);
                }
                if (frame == 90)
                {
                    reviewGround = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    reviewGround.name = "Prone review ground";
                    reviewGround.transform.position = ground.point;
                    reviewGround.layer = 8;
                    reviewGround.GetComponent<Collider>().enabled = false;
                    foreach (SoldierActor other in world.Actors)
                    {
                        if (other == actor) continue;
                        foreach (Renderer renderer in other.GetComponentsInChildren<Renderer>(true))
                            renderer.forceRenderingOff = true;
                    }
                    Camera camera = Camera.main;
                    camera.transform.Find("First person viewmodel camera").gameObject.SetActive(false);
                    Vector3 target = actor.transform.position + Vector3.up * 0.35f +
                        actor.transform.forward * 0.2f;
                    Vector3 position = target + actor.transform.right * 3 +
                        actor.transform.forward * 0.3f + Vector3.up * 0.45f;
                    camera.cullingMask = 1 << 8;
                    camera.fieldOfView = 40;
                    camera.transform.SetPositionAndRotation(position,
                        Quaternion.LookRotation(target - position, actor.transform.up));
                    PrototypeSmokeTests.SaveRifleView("kevin-3v3-prone-side");
                }
                for (int j = 0; j < joints.Length; j++)
                {
                    if (frame > 0) maximumStep = Mathf.Max(maximumStep, Vector3.Distance(previous[j], joints[j].position));
                    previous[j] = joints[j].position;
                }
            }
            Assert.That(maximumStep, Is.LessThan(0.18f),
                "The visible leg joints must not jump at the correction threshold or posture transition.");
            Assert.That(minimumSurface, Is.GreaterThan(-0.05f), "The visible crawling trousers must stay near the ground.");
            Assert.That(minimumTorsoSurface, Is.GreaterThan(-0.05f),
                "The visible prone tunic and sleeves must not sink below the ground.");
            Debug.Log($"KEVIN_PRONE_SURFACE trousers={minimumSurface:F3}m tunic={minimumTorsoSurface:F3}m joints={maximumStep:F3}m");
        }
        finally
        {
            UnityEngine.Object.Destroy(baked);
            if (reviewGround != null) UnityEngine.Object.Destroy(reviewGround);
            Time.captureDeltaTime = previousCaptureDelta;
            world.SetPause(true);
        }
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator KevinCarryAndCombatKeepTheirGripsAndWeaponAction()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        world.enabled = false;
        world.SetPause(false);
        float previousCaptureDelta = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 30;
        try
        {
            SoldierActor teammate = world.Actors[1];
            KevinSkirmishStudy visual = teammate.GetComponentInChildren<KevinSkirmishStudy>(true);
            Transform right = visual.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform left = visual.Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform intent = (Transform)typeof(SoldierActor).GetField("rifle", BindingFlags.NonPublic |
                BindingFlags.Instance).GetValue(teammate);
            Camera camera = Camera.main;
            camera.transform.Find("First person viewmodel camera").gameObject.SetActive(false);
            Vector3 offset = teammate.transform.TransformDirection(new Vector3(1.15f, 1.38f, 2.45f));
            camera.transform.SetPositionAndRotation(teammate.transform.position + offset,
                Quaternion.LookRotation(teammate.transform.position + Vector3.up - (teammate.transform.position + offset)));
            camera.fieldOfView = 50;
            for (int i = 0; i < 75; i++)
            {
                teammate.StepVisuals(1f / 30);
                yield return null;
            }
            Assert.That(visual.UnadjustedRightHand.y - right.position.y, Is.GreaterThan(0.12f),
                "The non-aiming firing hand must visibly lower.");
            Assert.That(Vector3.Distance(left.position, visual.CarryLeftTarget), Is.LessThan(0.08f));
            PrototypeSmokeTests.SaveRifleView("kevin-3v3-carry");
            var carryCaptureRenderers = new List<(Renderer renderer, bool forceRenderingOff)>();
            foreach (SoldierActor other in world.Actors)
            {
                if (other == teammate) continue;
                foreach (Renderer renderer in other.GetComponentsInChildren<Renderer>(true))
                {
                    carryCaptureRenderers.Add((renderer, renderer.forceRenderingOff));
                    renderer.forceRenderingOff = true;
                }
            }
            Vector3 sideTarget = teammate.transform.position + Vector3.up;
            camera.cullingMask = 1 << 8;
            Vector3 sidePosition = sideTarget + teammate.transform.right * 2.5f +
                teammate.transform.forward * 0.12f;
            camera.transform.SetPositionAndRotation(sidePosition,
                Quaternion.LookRotation(sideTarget - sidePosition, teammate.transform.up));
            camera.fieldOfView = 35;
            PrototypeSmokeTests.SaveRifleView("kevin-3v3-carry-side");
            camera.orthographic = true;
            camera.orthographicSize = 1.15f;
            Vector3 topPosition = sideTarget + Vector3.up * 2.2f +
                teammate.transform.forward * 0.2f;
            camera.transform.SetPositionAndRotation(topPosition,
                Quaternion.LookRotation(sideTarget - topPosition, teammate.transform.forward));
            PrototypeSmokeTests.SaveRifleView("kevin-3v3-carry-top");
            camera.orthographic = false;
            camera.cullingMask = ~0;
            foreach (var item in carryCaptureRenderers)
                if (item.renderer != null) item.renderer.forceRenderingOff = item.forceRenderingOff;
            Vector3 pausedRight = right.position;
            Time.timeScale = 0;
            for (int i = 0; i < 120; i++) yield return null;
            Assert.That(Vector3.Distance(pausedRight, right.position), Is.LessThan(0.0035f));
            Time.timeScale = 1;
            camera.transform.SetPositionAndRotation(teammate.transform.position + offset,
                Quaternion.LookRotation(teammate.transform.position + Vector3.up -
                    (teammate.transform.position + offset)));
            camera.fieldOfView = 50;
            intent.rotation = teammate.transform.rotation;
            for (int i = 0; i < 75; i++)
            {
                teammate.RefinedVisual.DriveCombat(1f / 30, Vector3.zero, true, intent,
                    Stance.Standing, teammate.State.Weapon);
                visual.Step(Vector3.zero, Stance.Standing, teammate.State.Weapon);
                yield return null;
            }
            Assert.That(visual.WeaponAligned, Is.True);
            Assert.That(Vector3.Distance(visual.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle),
                teammate.RefinedVisual.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle)), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(right.position, teammate.RefinedVisual.RightHand.position), Is.LessThan(0.12f));
            Assert.That(Vector3.Distance(left.position, visual.CarryLeftTarget), Is.LessThan(0.12f));
            PrototypeSmokeTests.SaveRifleView("kevin-3v3-aim");
            sideTarget = teammate.transform.position + Vector3.up * 1.2f;
            sidePosition = sideTarget + teammate.transform.right * 2.5f +
                teammate.transform.forward * 0.12f;
            var aimCaptureRenderers = new List<(Renderer renderer, bool forceRenderingOff)>();
            foreach (SoldierActor other in world.Actors)
            {
                if (other == teammate) continue;
                foreach (Renderer renderer in other.GetComponentsInChildren<Renderer>(true))
                {
                    aimCaptureRenderers.Add((renderer, renderer.forceRenderingOff));
                    renderer.forceRenderingOff = true;
                }
            }
            camera.cullingMask = 1 << 8;
            camera.transform.SetPositionAndRotation(sidePosition,
                Quaternion.LookRotation(sideTarget - sidePosition, teammate.transform.up));
            camera.fieldOfView = 35;
            PrototypeSmokeTests.SaveRifleView("kevin-3v3-aim-side");
            camera.cullingMask = ~0;
            foreach (var item in aimCaptureRenderers)
                if (item.renderer != null) item.renderer.forceRenderingOff = item.forceRenderingOff;
            Assert.That(teammate.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
            teammate.State.Weapon.Tick(0.32f);
            for (int i = 0; i < 10; i++)
            {
                teammate.RefinedVisual.DriveCombat(1f / 30, Vector3.zero, true, intent,
                    Stance.Standing, teammate.State.Weapon);
                visual.Step(Vector3.zero, Stance.Standing, teammate.State.Weapon);
                yield return null;
            }
            ServiceRifleAction visibleAction = visual.Rifle.GetComponent<ServiceRifleAction>();
            ServiceRifleAction sourceAction = teammate.RefinedVisual.Rifle.GetComponent<ServiceRifleAction>();
            Assert.That(visibleAction.BoltRetraction, Is.EqualTo(sourceAction.BoltRetraction).Within(0.001f));
            Assert.That(visibleAction.BoltRetraction, Is.GreaterThan(0.02f));
            teammate.State.Weapon.Tick(0.5f);
            Assert.That(teammate.State.Weapon.RequestReload(), Is.EqualTo(WeaponResult.Accepted));
            teammate.State.Weapon.Tick(1.4f);
            for (int i = 0; i < 10; i++)
            {
                teammate.RefinedVisual.DriveCombat(1f / 30, Vector3.zero, false, intent,
                    Stance.Standing, teammate.State.Weapon);
                visual.Step(Vector3.zero, Stance.Standing, teammate.State.Weapon);
                yield return null;
            }
            Assert.That(visibleAction.LoadingClipVisible, Is.True);
            Assert.That(visibleAction.LoadingClipVisible, Is.EqualTo(sourceAction.LoadingClipVisible));
            Assert.That(visibleAction.ReloadProgress, Is.EqualTo(sourceAction.ReloadProgress).Within(0.001f));
        }
        finally
        {
            Time.captureDeltaTime = previousCaptureDelta;
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator AoaiProjectionCandidateKeepsTheActualSoldierRigAndPoses()
    {
        GameObject candidate = Resources.Load<GameObject>("Characters/NraRifleman AOAI projection");
        GameObject source = Resources.Load<GameObject>("Characters/NraRifleman");
        Assert.That(candidate, Is.Not.Null, "Prepare the isolated AOAI projection candidate first.");
        Assert.That(source, Is.Not.Null);
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        SoldierActor teammate = world.Actors[1];
        NraRifleman model = teammate.RefinedVisual;
        KevinSkirmishStudy replacement = teammate.GetComponentInChildren<KevinSkirmishStudy>(true);
        Assert.That(replacement, Is.Not.Null);
        Assert.That(candidate.GetComponent<Animator>().avatar, Is.SameAs(model.Animator.avatar));

        string[] names = { "Licensed human skin", "M1935 helmet shell", "Tunic and long sleeves", "Sewn tunic pockets",
            "Tunic placket and cuffs", "Double stitched garment seams", "Sewn tunic fasteners", "Period trousers",
            "Cloth leg wraps", "Cloth shoes", "Layered shoe soles" };
        SkinnedMeshRenderer[] originalParts = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer[] candidateParts = candidate.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer[] actualParts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer[] transferredParts = replacement.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (string name in names)
        {
            SkinnedMeshRenderer original = Array.Find(originalParts, part => part.name == name);
            SkinnedMeshRenderer projected = Array.Find(candidateParts, part => part.name == name);
            Assert.That(original, Is.Not.Null, name);
            Assert.That(projected, Is.Not.Null, name);
            Assert.That(Array.Find(actualParts, part => part.name == name).sharedMesh,
                Is.SameAs(projected.sharedMesh), name + " must remain on the 3v3 pose driver");
            SkinnedMeshRenderer transferred = Array.Find(transferredParts, part => part.name == name);
            Assert.That(transferred, Is.Not.Null, name);
            Assert.That(transferred.sharedMesh.vertexCount, Is.EqualTo(projected.sharedMesh.vertexCount), name);
            Assert.That(transferred.sharedMaterial, Is.SameAs(projected.sharedMaterial), name);
            Assert.That(projected.bones.Length, Is.EqualTo(original.bones.Length), name);
            for (int i = 0; i < original.bones.Length; i++)
                Assert.That(projected.bones[i].name, Is.EqualTo(original.bones[i].name), $"{name}, bone {i}");
            Assert.That(projected.sharedMesh.vertexCount, Is.EqualTo(original.sharedMesh.vertexCount), name);
            CollectionAssert.AreEqual(original.sharedMesh.bindposes, projected.sharedMesh.bindposes, name);
            CollectionAssert.AreEqual(original.sharedMesh.boneWeights, projected.sharedMesh.boneWeights, name);
            if (name != "Licensed human skin" && name != "M1935 helmet shell")
                Assert.That(projected.sharedMesh, Is.Not.SameAs(original.sharedMesh), name);
        }

        world.enabled = false;
        world.SetPause(true);
        foreach (SoldierActor actor in world.Actors)
            if (actor != teammate) actor.gameObject.SetActive(false);
        replacement.SetVisible(false);
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            renderer.forceRenderingOff = false;
            renderer.enabled = true;
        }
        Camera camera = Camera.main;
        camera.transform.Find("First person viewmodel camera").gameObject.SetActive(false);
        yield return null;
        foreach (string name in names)
        {
            SkinnedMeshRenderer actual = Array.Find(actualParts, part => part.name == name);
            SkinnedMeshRenderer original = Array.Find(originalParts, part => part.name == name);
            actual.sharedMesh = original.sharedMesh;
            actual.sharedMaterials = original.sharedMaterials;
        }
        CaptureAoaiProjectionViews(teammate, camera, "before");
        foreach (string name in names)
        {
            SkinnedMeshRenderer original = Array.Find(actualParts, part => part.name == name);
            SkinnedMeshRenderer projected = Array.Find(candidateParts, part => part.name == name);
            Transform[] bones = original.bones;
            original.sharedMesh = projected.sharedMesh;
            original.sharedMaterials = projected.sharedMaterials;
            CollectionAssert.AreEqual(bones, original.bones, name + " must keep the actual actor's bones");
        }
        Assert.That(Array.Find(actualParts, part => part.name == "Tunic and long sleeves")
            .sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("AOAI projected uniform"));
        Assert.That(Array.Find(actualParts, part => part.name == "Licensed human skin")
            .sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("AOAI projected face"));
        Assert.That(Array.Find(actualParts, part => part.name == "M1935 helmet shell")
            .sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("AOAI projected helmet"));
        Assert.That(Array.Find(actualParts, part => part.name == "Cloth leg wraps")
            .sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("AOAI projected leg wraps"));
        Assert.That(Array.Find(actualParts, part => part.name == "Cloth shoes")
            .sharedMaterial.name, Is.EqualTo("AOAI projected footwear"));
        CaptureAoaiProjectionViews(teammate, camera, "after");

        var aim = new GameObject("AOAI projection pose intent").transform;
        aim.SetParent(teammate.transform, false);
        Transform thigh = model.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        for (int i = 0; i < 20; i++) model.DriveCombat(0.02f, 1.5f, false, aim, Stance.Standing);
        Quaternion walkStart = thigh.localRotation;
        for (int i = 0; i < 15; i++) model.DriveCombat(0.02f, 1.5f, false, aim, Stance.Standing);
        Assert.That(Quaternion.Angle(walkStart, thigh.localRotation), Is.GreaterThan(3),
            "The same bones must animate with the candidate meshes attached.");
        yield return null;
        CaptureAoaiProjectionViews(teammate, camera, "walking");
        Assert.That(teammate.TrySetStance(Stance.Crouching), Is.True);
        for (int i = 0; i < 40; i++) model.DriveCombat(0.02f, 0.8f, false, aim, Stance.Crouching);
        float headHeight = model.Animator.GetBoneTransform(HumanBodyBones.Head).position.y - teammate.transform.position.y;
        Assert.That(headHeight, Is.InRange(0.2f, 1.4f), "The candidate must follow the actual crouch animation.");
        var baked = new Mesh();
        try
        {
            SkinnedMeshRenderer tunic = Array.Find(actualParts, part => part.name == "Tunic and long sleeves");
            tunic.BakeMesh(baked);
            Assert.That(baked.vertexCount, Is.EqualTo(tunic.sharedMesh.vertexCount));
            Assert.That(baked.bounds.size.magnitude, Is.InRange(0.2f, 4f));
        }
        finally { UnityEngine.Object.Destroy(baked); }
        yield return null;
        CaptureAoaiProjectionViews(teammate, camera, "crouching");
    }

    private static void CaptureAoaiProjectionViews(SoldierActor actor, Camera camera, string label)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"))) return;
        var views = new[]
        {
            (name: "front", offset: new Vector3(1.15f, 1.38f, 2.45f), height: 1.0f, fov: 50f),
            (name: "back", offset: new Vector3(-1.15f, 1.38f, -2.45f), height: 1.0f, fov: 50f),
            (name: "face", offset: new Vector3(0.32f, 1.68f, 0.78f), height: 1.63f, fov: 38f)
        };
        foreach (var view in views)
        {
            Vector3 position = actor.transform.position + actor.transform.TransformDirection(view.offset);
            camera.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(actor.transform.position + Vector3.up * view.height - position));
            camera.fieldOfView = view.fov;
            PrototypeSmokeTests.SaveRifleView("aoai-projection-" + label + "-" + view.name);
        }
    }
#endif

    [UnityTest]
    public IEnumerator StreetSkirmishAcceptsCrouchSprintFireAndGrenadeInput()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.Simulation.SetPaused(false);
        Time.timeScale = 1;
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        MethodInfo readInput = typeof(PrototypeBootstrap).GetMethod("ReadPlayerInput",
            BindingFlags.Instance | BindingFlags.NonPublic);
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            InputSystem.EnableDevice(mouse);
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl));
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Controlled.State.Stance, Is.EqualTo(Stance.Crouching));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Controlled.State.Stance, Is.EqualTo(Stance.Standing));
            Assert.That(world.Controlled.State.IsSprinting, Is.True);
            world.Simulation.Tick(0.1f);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            world.Controlled.StopMoving();
            world.Simulation.Tick(1);
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 1 });
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(4), world.Notification);

            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(1), world.Notification);
            Assert.That(GameObject.Find("Armed grenade"), Is.Not.Null);
            Assert.That(world.FatalError, Is.Null);
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator StreetSkirmishAiAdvancesAndExchangesFire()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.Simulation.SetPaused(false);
        Time.timeScale = 4;
        UnityEngine.Random.State random = UnityEngine.Random.state;
        UnityEngine.Random.InitState(1937);
        try
        {
            var starts = new Dictionary<SoldierActor, Vector3>();
            foreach (SoldierActor actor in world.Actors)
            {
                Assert.That(actor.NavigationReady, Is.True, actor.name);
                if (!actor.Friendly) starts.Add(actor, actor.transform.position);
            }
            Assert.That(starts.Count, Is.EqualTo(3));
            bool advanced = false, friendlyFired = false, enemyFired = false;
            float realDeadline = Time.realtimeSinceStartup + 30;
            while (world.Simulation.Elapsed < 45 && Time.realtimeSinceStartup < realDeadline &&
                !world.Skirmish.Finished && !(advanced && friendlyFired && enemyFired))
            {
                world.StepSimulation(Time.deltaTime);
                foreach (SoldierActor actor in world.Actors)
                {
                    if (!actor.Friendly && Vector3.Distance(starts[actor], actor.transform.position) > 0.3f)
                        advanced = true;
                    if (actor.State.Weapon.Rounds == WeaponState.Capacity) continue;
                    if (actor.Friendly) friendlyFired = true;
                    else enemyFired = true;
                }
                yield return null;
            }
            foreach (SoldierActor actor in world.Actors)
                TestContext.WriteLine($"{actor.State.Name}: {actor.transform.position}, " +
                    $"health {actor.State.Health}, rounds {actor.State.Weapon.Rounds}, {actor.NavigationStatus}");
            Assert.That(advanced, Is.True, "The opposing team must advance from its street spawn.");
            Assert.That(friendlyFired, Is.True, "A friendly AI must participate in the firefight.");
            Assert.That(enemyFired, Is.True, "An opposing AI must participate in the firefight.");
            Assert.That(world.FatalError, Is.Null);
        }
        finally
        {
            UnityEngine.Random.state = random;
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator RefinedStreetCombatConnectsActualNavigationAnimationPauseHandoffAndRestart()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        Assert.That(world.StreetCombat, Is.True);
        Assert.That(GameObject.Find("Uneven mud and paving"), Is.Not.Null);
        Assert.That(world.MissionPoint, Is.EqualTo(new Vector3(5.25f, 0.12f, 3.8f)));
        foreach (SoldierActor member in world.Actors)
        {
            Assert.That(member.RefinedVisual, Is.Not.Null);
            Assert.That(member.RefinedVisual.Animator.isHuman, Is.True);
            Assert.That(member.RefinedVisual.Animator.applyRootMotion, Is.False);
            Assert.That(member.RefinedVisual.transform.localScale, Is.EqualTo(Vector3.one));
        }
        var path = new NavMeshPath();
        Assert.That(NavMesh.CalculatePath(new Vector3(-4, 0, 24), world.MissionPoint,
            NavMesh.AllAreas, path), Is.True);
        Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete),
            "The actual street, loading entrance and depot must be connected, not just visually substituted.");
        for (int i = 0; i < 50; i++)
        {
            world.StepSimulation(0.02f);
            foreach (SoldierActor member in world.Actors)
                if (member != world.Controlled)
                    Assert.That(world.Navigation.GetOrder(member).Reachable, Is.True,
                        "The initial follow formation must not be stranded behind the street's timber columns.");
            yield return new WaitForFixedUpdate();
        }
        SoldierActor follower = world.Actors[1];
        Vector3 start = follower.transform.position;
        Transform thigh = follower.RefinedVisual.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Quaternion originalLeg = thigh.localRotation;
        bool stepped = false;
        Assert.That(world.TryOrderHold(new Vector3(6, 0.12f, 12)), Is.True);
        for (int i = 0; i < 250; i++)
        {
            world.StepSimulation(0.02f);
            stepped |= Quaternion.Angle(originalLeg, thigh.localRotation) > 10;
            yield return new WaitForFixedUpdate();
        }
        Assert.That(Vector3.Distance(start, follower.transform.position), Is.GreaterThan(3));
        Assert.That(stepped, Is.True, "Actual navigation must animate the licensed skeleton, not slide a static mesh.");
        Assert.That(follower.RefinedVisual.transform.localPosition.sqrMagnitude, Is.LessThan(0.00001f));
        Assert.That(Vector3.Distance(follower.Muzzle,
            follower.RefinedVisual.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle)), Is.LessThan(0.001f));
        world.SetPause(true);
        Quaternion pausedLeg = thigh.localRotation;
        Vector3 pausedRightGrip = follower.RefinedVisual.RightGrip;
        yield return new WaitForSecondsRealtime(0.12f);
        Assert.That(Quaternion.Angle(pausedLeg, thigh.localRotation), Is.LessThan(0.001f));
        Assert.That(Vector3.Distance(follower.RefinedVisual.RightHand.position, pausedRightGrip), Is.LessThan(0.025f));
        Assert.That(Vector3.Distance(follower.RefinedVisual.LeftHand.position,
            follower.RefinedVisual.LeftGrip), Is.LessThan(0.025f));
        Camera camera = Camera.main;
        foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
        camera.transform.position = follower.transform.position + new Vector3(2.4f, 1.6f, -2.2f);
        camera.transform.LookAt(follower.transform.position + Vector3.up);
        PrototypeSmokeTests.SaveRifleView("refined-street-actual-navigation");
        world.SetPause(false);
        SoldierActor casualty = world.Controlled;
        Assert.That(casualty.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
        casualty.State.Weapon.Tick(WeaponState.CycleDuration);
        Assert.That(casualty.State.Weapon.RequestReload(), Is.EqualTo(WeaponResult.Accepted));
        casualty.State.Weapon.Tick(casualty.State.Weapon.ReloadDuration * 0.56f);
        casualty.StepVisuals(0);
        Assert.That(casualty.RefinedVisual.Rifle.GetComponent<ServiceRifleAction>().LoadingClipVisible, Is.True);
        casualty.State.TakeDamage(100);
        world.StepSimulation(2.3f);
        Assert.That(world.Controlled, Is.Not.SameAs(casualty));
        Assert.That(world.Controlled.RefinedVisual, Is.Not.Null);
        Assert.That(casualty.HasFallenVisual, Is.True);
        ServiceRifleAction droppedAction = casualty.transform.Find("Dropped rifle").GetComponent<ServiceRifleAction>();
        Assert.That(droppedAction.LoadingClipVisible, Is.False,
            "A cancelled fatal reload must not leave a floating loading clip over the dropped weapon.");
        Assert.That(droppedAction.BoltRetraction, Is.EqualTo(0).Within(0.001f));
        Assert.That(casualty.transform.Find("Fallen soldier").GetComponentInChildren<SkinnedMeshRenderer>(), Is.Not.Null,
            "A refined casualty must retain its refined body instead of reverting to geometric art.");
        Transform oldBody = casualty.transform.Find("Fallen soldier");
        world.StartDefense();
        yield return null;
        Assert.That(oldBody == null, Is.True);
        Assert.That(world.Actors.Count, Is.EqualTo(3));
        foreach (SoldierActor member in world.Actors)
        {
            Assert.That(member.RefinedVisual, Is.Not.Null);
            Assert.That(member.State.Health, Is.EqualTo(100));
        }
        world.StartShowcase();
        Assert.That(world.ShowcaseView, Is.False, "Graybox camera positions must not leak into the street preview.");
        world.ReturnToSandbox();
        yield return WaitForLoad();
        world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.StreetCombat, Is.False);
        Assert.That(world.Mission, Is.Null);
        Assert.That(world.Actors.Count, Is.EqualTo(6));
        Assert.That(launcher.ReturnToMenu(), Is.True);
        yield return WaitForLoad();
        Assert.That(UnityEngine.Object.FindFirstObjectByType<NraRifleman>(), Is.Null);
    }

    [UnityTest]
    public IEnumerator RefinedStreetReusedCrouchAndCrawlKeepRealSkeletonWeaponAndPause()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        SoldierActor actor = world.Actors[1];
        NraRifleman model = actor.RefinedVisual;
        Vector3 position = actor.transform.position;
        Camera camera = Camera.main;
        foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
        var intent = new GameObject("Stance test aim intent").transform;
        intent.SetParent(actor.transform, false);
        Vector3[] waistband = WaistbandInPelvis(model);
        foreach (Stance stance in new[] { Stance.Crouching, Stance.Prone, Stance.Standing })
        {
            Assert.That(actor.TrySetStance(stance), Is.True);
            for (int i = 0; i < 40; i++)
                model.DriveCombat(0.02f, 0, true, intent, stance);
            float head = model.Animator.GetBoneTransform(HumanBodyBones.Head).position.y - actor.transform.position.y;
            float ceiling = stance == Stance.Prone ? 0.8f : stance == Stance.Crouching ? 1.4f : 1.85f;
            Assert.That(head, Is.LessThan(ceiling), $"The actual retargeted {stance} head must fit its posture.");
            Assert.That(head, Is.GreaterThan(stance == Stance.Standing ? 1.4f : 0.2f));
            Assert.That(Vector3.Distance(model.RightHand.position, model.RightGrip), Is.LessThan(0.035f),
                $"The {stance} firing hand must still reach the actual weapon.");
            Assert.That(Vector3.Distance(model.LeftHand.position, model.LeftGrip), Is.LessThan(0.035f));
            if (stance == Stance.Prone)
            {
                Assert.That(Physics.Raycast(position + Vector3.up * 0.3f, Vector3.down,
                    out RaycastHit ground, 1, 1, QueryTriggerInteraction.Ignore), Is.True);
                float knee = Mathf.Min(model.Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position.y,
                    model.Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg).position.y) - ground.point.y;
                Assert.That(knee, Is.InRange(0.04f, 0.16f), "The retargeted crawl must have actual floor support.");
            }
            Assert.That(Vector3.Distance(actor.Muzzle, model.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle)),
                Is.LessThan(0.001f));
            Assert.That(model.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(Vector3.Distance(actor.transform.position, position), Is.LessThan(0.001f),
                "The clip's root motion must not displace the navigation actor.");
            camera.transform.position = position + new Vector3(-2, 1.45f, -2.6f);
            camera.transform.LookAt(position + Vector3.up * (stance == Stance.Prone ? 0.4f : 0.9f));
            yield return null;
            PrototypeSmokeTests.SaveRifleView("reused-" + stance.ToString().ToLowerInvariant() + "-rifle");
            Vector3[] posedWaistband = WaistbandInPelvis(model);
            float waistSlip = 0;
            for (int vertex = 0; vertex < waistband.Length; vertex++)
                waistSlip = Mathf.Max(waistSlip, Vector3.Distance(waistband[vertex], posedWaistband[vertex]));
            Assert.That(waistSlip, Is.LessThan(0.005f),
                $"The actual {stance} waistband must stay attached to the pelvis instead of opening with the thighs.");
            world.SetPause(true);
            Vector3 grip = model.RightHand.position;
            yield return new WaitForSecondsRealtime(0.08f);
            Assert.That(Vector3.Distance(model.RightHand.position, grip), Is.LessThan(0.001f));
            world.SetPause(false);
            WeaponState weapon = actor.State.Weapon;
            Assert.That(weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
            weapon.Tick(WeaponState.CycleDuration);
            Assert.That(weapon.RequestReload(), Is.EqualTo(WeaponResult.Accepted));
            for (int step = 0; step < 80; step++)
            {
                model.DriveCombat(weapon.ReloadDuration / 80, 0, false, intent, stance, weapon);
                Assert.That(Vector3.Distance(model.RightHand.position, model.RightGrip), Is.LessThan(0.035f),
                    $"The actual {stance} operating hand must reach through reload phase {step / 80f:F2}.");
                Assert.That(Vector3.Distance(model.LeftHand.position, model.LeftGrip), Is.LessThan(0.035f));
                if (step == 51)
                {
                    yield return null;
                    PrototypeSmokeTests.SaveRifleView("reused-" + stance.ToString().ToLowerInvariant() + "-loading");
                    AssertLoadingHandsClearOfHead(model);
                }
                weapon.Tick(weapon.ReloadDuration / 80);
            }
            weapon.Tick(weapon.ReloadRemaining);
            model.DriveCombat(0, 0, true, intent, stance, weapon);
        }
        Assert.That(actor.TrySetStance(Stance.Crouching), Is.True);
        for (int i = 0; i < 20; i++) model.DriveCombat(0.02f, 0.8f, false, intent, Stance.Crouching);
        Transform thigh = model.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Quaternion leg = thigh.localRotation;
        float excursion = 0;
        for (int i = 0; i < 20; i++)
        {
            model.DriveCombat(0.02f, 0.8f, false, intent, Stance.Crouching);
            excursion = Mathf.Max(excursion, Quaternion.Angle(leg, thigh.localRotation));
        }
        Assert.That(excursion, Is.GreaterThan(3),
            "Crouch movement must sample the free reused movement clip, not only a frozen pose.");
        foreach (Stance stance in new[] { Stance.Crouching, Stance.Prone })
        {
            Assert.That(actor.TrySetStance(stance), Is.True);
            Assert.That(world.TryOrderHold(new Vector3(6, 0.12f, stance == Stance.Prone ? 15 : 12)), Is.True);
            Vector3 start = actor.transform.position;
            for (int i = 0; i < 80; i++)
            {
                world.StepSimulation(0.02f);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(Vector3.Distance(start, actor.transform.position), Is.GreaterThan(0.3f),
                $"The actual {stance} navigation actor must move, not just play an isolated clip.");
            Assert.That(model.transform.localPosition.sqrMagnitude, Is.LessThan(0.00001f));
            if (stance == Stance.Crouching)
                Assert.That(model.Animator.GetBoneTransform(HumanBodyBones.Head).position.y - actor.transform.position.y,
                    Is.LessThan(1.4f), "Moving crouch must retain the low stance, not stand up inside a crouched hitbox.");
            Assert.That(Vector3.Distance(model.RightHand.position, model.RightGrip), Is.LessThan(0.035f));
            Assert.That(Vector3.Distance(model.LeftHand.position, model.LeftGrip), Is.LessThan(0.035f));
            camera.transform.position = actor.transform.position + new Vector3(-2, 1.4f, -2.3f);
            camera.transform.LookAt(actor.transform.position + Vector3.up * (stance == Stance.Prone ? 0.35f : 0.8f));
            PrototypeSmokeTests.SaveRifleView("reused-actual-" + stance.ToString().ToLowerInvariant() + "-movement");
        }
    }

    private static void AssertLoadingHandsClearOfHead(NraRifleman model)
    {
        SkinnedMeshRenderer head = null, hands = null;
        foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (skin.name == "Licensed human skin") head = skin;
            if (skin.name == "Articulated hands") hands = skin;
        }
        Assert.That(head, Is.Not.Null);
        Assert.That(hands, Is.Not.Null);
        var posedHead = new Mesh();
        var posedHands = new Mesh();
        try
        {
            head.BakeMesh(posedHead);
            hands.BakeMesh(posedHands);
            posedHead.RecalculateBounds();
            float gap = float.PositiveInfinity;
            foreach (Vector3 vertex in posedHands.vertices)
            {
                Vector3 world = hands.transform.TransformPoint(vertex);
                Vector3 closest = posedHead.bounds.ClosestPoint(head.transform.InverseTransformPoint(world));
                gap = Mathf.Min(gap, Vector3.Distance(world, head.transform.TransformPoint(closest)));
            }
            Assert.That(gap, Is.GreaterThan(0.005f),
                "The actual loading hand skin must clear even the posed head's enclosing bounds.");
        }
        finally
        {
            UnityEngine.Object.Destroy(posedHead);
            UnityEngine.Object.Destroy(posedHands);
        }
    }

    private static Vector3[] WaistbandInPelvis(NraRifleman model)
    {
        SkinnedMeshRenderer trousers = null;
        foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (skin.name == "Period trousers") trousers = skin;
        Assert.That(trousers, Is.Not.Null);
        Transform pelvis = model.Animator.GetBoneTransform(HumanBodyBones.Hips);
        Vector3[] source = trousers.sharedMesh.vertices;
        float top = float.NegativeInfinity;
        foreach (Vector3 vertex in source) top = Mathf.Max(top, vertex.y);
        var posed = new Mesh();
        try
        {
            trousers.BakeMesh(posed);
            Vector3[] vertices = posed.vertices;
            var result = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                if (source[i].y > top - 0.001f)
                    result[i] = pelvis.InverseTransformPoint(trousers.transform.TransformPoint(vertices[i]));
            return result;
        }
        finally { UnityEngine.Object.Destroy(posed); }
    }

    [UnityTest]
    public IEnumerator StreetReloadKeepsReusedSquadLegsMoving()
    {
        float previousCaptureDelta = Time.captureDeltaTime;
        try
        {
            Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
            yield return WaitForLoad();
            PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            Assert.That(world.IsReady, Is.True, world.FatalError);
            world.enabled = false;
            world.SetPause(false);
            Time.captureFramerate = 30;
            SoldierActor player = world.Controlled, follower = world.Actors[1];
            Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(4.7f, 0.12f, 4)), Is.True);
            player.transform.rotation = Quaternion.identity;
            player.Pitch = 0;
            Physics.SyncTransforms();
            world.AimRifle(false);
            bool measureView = Environment.GetEnvironmentVariable("SHANHE_FIRST_PERSON_METRICS") == "1";
            NraRifleman arms = Camera.main.GetComponentInChildren<NraRifleman>();
            Assert.That(arms, Is.Not.Null);
            Transform view = Camera.main.transform;
            Transform leftShoulder = arms.Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightShoulder = arms.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 leftReady = view.InverseTransformPoint(leftShoulder.position);
            Vector3 rightReady = view.InverseTransformPoint(rightShoulder.position);
            Assert.That(leftReady.x, Is.LessThan(0));
            Assert.That(rightReady.x, Is.GreaterThan(0));
            void AssertShouldersStayWithView()
            {
                Assert.That(Vector3.Distance(view.InverseTransformPoint(leftShoulder.position), leftReady),
                    Is.LessThan(0.001f), "The support shoulder must not follow the moving rifle.");
                Assert.That(Vector3.Distance(view.InverseTransformPoint(rightShoulder.position), rightReady),
                    Is.LessThan(0.001f), "The operating shoulder must not follow the moving rifle.");
            }
            CheckSupportFingertips(arms, "ready", measureView);
            world.AimRifle(true);
            AssertShouldersStayWithView();
            CheckSupportFingertips(arms, "aimed", measureView);
            if (measureView)
            {
                LogFirstPersonGeometry(arms, "aimed");
            }
            world.AimRifle(false);
            if (measureView) LogFirstPersonGeometry(arms, "ready");
            Assert.That(player.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
            player.State.Weapon.Tick(WeaponState.CycleDuration);
            Assert.That(world.Simulation.ReloadControlled(), Is.EqualTo(WeaponResult.Accepted));
            Assert.That(world.TryOrderHold(new Vector3(6, 0.12f, 12)), Is.True);
            ServiceRifleAction action = arms.Rifle.GetComponent<ServiceRifleAction>();
            Assert.That(action, Is.Not.Null);
            int legLayer = follower.RefinedVisual.Animator.GetLayerIndex("Free soldier legs");
            Assert.That(legLayer, Is.GreaterThan(0));
            Assert.That(follower.RefinedVisual.Animator.GetLayerWeight(legLayer), Is.EqualTo(1).Within(0.001f));
            Vector3 start = follower.transform.position;
            bool sawClip = false, sawLegs = false;
            float longestBolt = 0, travel = 0;
            int blockedFrames = 0;
            int frames = Mathf.CeilToInt(player.State.Weapon.ReloadDuration * 30) + 2;
            for (int frame = 0; frame < frames; frame++)
            {
                Assert.That(world.Simulation.Paused, Is.False);
                world.StepSimulation(1f / 30);
                world.AimRifle(false);
                yield return null;
                AssertShouldersStayWithView();
                if (frame % 15 == 0)
                {
                    CheckSupportFingertips(arms, "reload " + frame, measureView);
                    if (measureView) LogFirstPersonGeometry(arms, "reload " + frame);
                }
                if (world.MuzzleBlocked) blockedFrames++;
                sawClip |= action.LoadingClipVisible;
                longestBolt = Mathf.Max(longestBolt, action.BoltRetraction);
                travel = Mathf.Max(travel, Vector3.Distance(start, follower.transform.position));
                foreach (AnimatorClipInfo clip in follower.RefinedVisual.Animator.GetCurrentAnimatorClipInfo(legLayer))
                    if (clip.weight > 0.1f && clip.clip.name.StartsWith("HumanM@", StringComparison.Ordinal))
                        sawLegs = true;
                Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f));
                Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
                PrototypeSmokeTests.SaveRifleView("street-live-reload-" + frame.ToString("D4"));
            }
            Assert.That(sawClip, Is.True);
            Assert.That(longestBolt, Is.GreaterThan(0.09f));
            Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
            Assert.That(travel, Is.GreaterThan(1));
            Assert.That(blockedFrames, Is.Zero, "This review must not hide the reload behind the blocked-muzzle pose.");
            Assert.That(sawLegs, Is.True, "The moving street follower must use the reused leg clips.");
            Debug.Log($"LIVE STREET RELOAD: {frames} frames; follower travel {travel:F3}m; bolt {longestBolt:F3}m; " +
                $"muzzle blocked for {blockedFrames} frames. " +
                "A spent round was staged without a projectile; this is scripted, not a keyboard playthrough.");
        }
        finally { Time.captureDeltaTime = previousCaptureDelta; }
    }

    private static void LogFirstPersonGeometry(NraRifleman arms, string phase)
    {
        Camera camera = Camera.main.transform.Find("First person viewmodel camera").GetComponent<Camera>();
        SkinnedMeshRenderer sleeves = Array.Find(arms.GetComponentsInChildren<SkinnedMeshRenderer>(),
            skin => skin.name == "Tunic and long sleeves");
        Assert.That(sleeves, Is.Not.Null);
        var posed = new Mesh();
        try
        {
            sleeves.BakeMesh(posed, false);
            Vector3[] vertices = posed.vertices;
            BoneWeight[] weights = sleeves.sharedMesh.boneWeights;
            string Measure(HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone)
            {
                Transform upper = arms.Animator.GetBoneTransform(upperBone);
                Transform lower = arms.Animator.GetBoneTransform(lowerBone);
                Transform hand = arms.Animator.GetBoneTransform(handBone);
                int upperIndex = Array.IndexOf(sleeves.bones, upper);
                int lowerIndex = Array.IndexOf(sleeves.bones, lower);
                Assert.That(upperIndex, Is.GreaterThanOrEqualTo(0));
                Assert.That(lowerIndex, Is.GreaterThanOrEqualTo(0));
                Vector3 axis = hand.position - lower.position;
                var radius = new List<float>();
                var depth = new List<float>();
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight w = weights[i];
                    float lowerWeight = (w.boneIndex0 == lowerIndex ? w.weight0 : 0) +
                        (w.boneIndex1 == lowerIndex ? w.weight1 : 0) +
                        (w.boneIndex2 == lowerIndex ? w.weight2 : 0) +
                        (w.boneIndex3 == lowerIndex ? w.weight3 : 0);
                    Vector3 point = sleeves.transform.TransformPoint(vertices[i]);
                    Vector3 screen = camera.WorldToViewportPoint(point);
                    if (lowerWeight >= 0.5f && screen.z > 0 && screen.x >= 0 && screen.x <= 1 &&
                        screen.y >= 0 && screen.y <= 1)
                    {
                        depth.Add(screen.z);
                        nearest = Mathf.Min(nearest, screen.z);
                    }
                    float along = Vector3.Dot(point - lower.position, axis) / axis.sqrMagnitude;
                    if (lowerWeight >= 0.5f && along > 0.3f && along < 0.7f)
                        radius.Add(Vector3.Distance(point, lower.position + axis * along));
                }
                Assert.That(radius.Count, Is.GreaterThan(0));
                radius.Sort();
                depth.Sort();
                return $"shoulder {camera.transform.InverseTransformPoint(upper.position):F3}, " +
                    $"elbow {camera.transform.InverseTransformPoint(lower.position):F3}, " +
                    $"wrist {camera.transform.InverseTransformPoint(hand.position):F3}; " +
                    $"upper/forearm {Vector3.Distance(upper.position, lower.position):F3}/" +
                    $"{axis.magnitude:F3}m, mid-sleeve median radius {radius[radius.Count / 2]:F3}m, " +
                    (depth.Count > 0 ? $"visible depth {nearest:F3}..{depth[depth.Count / 2]:F3}m" : "no visible forearm");
            }
            float muzzleDepth = camera.WorldToViewportPoint(
                arms.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle)).z;
            float buttDepth = camera.WorldToViewportPoint(arms.Rifle.TransformPoint(new Vector3(0, 0, -0.424f))).z;
            Debug.Log($"FIRST PERSON GEOMETRY {phase}: gun butt/muzzle depth {buttDepth:F3}/{muzzleDepth:F3}m; " +
                $"left {Measure(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand)}; " +
                $"right {Measure(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand)}.");
        }
        finally { UnityEngine.Object.Destroy(posed); }
    }

    private static void CheckSupportFingertips(NraRifleman arms, string phase, bool log)
    {
        SkinnedMeshRenderer hands = Array.Find(arms.GetComponentsInChildren<SkinnedMeshRenderer>(),
            skin => skin.name == "Articulated hands");
        Assert.That(hands, Is.Not.Null);
        var wood = NraSoldierTests.RifleWoodSurface(arms.Rifle);
        Vector3[] rest = hands.sharedMesh.vertices;
        BoneWeight[] weights = hands.sharedMesh.boneWeights;
        var posed = new Mesh();
        try
        {
            hands.BakeMesh(posed, false);
            Vector3[] vertices = posed.vertices;
            var clearances = new List<string>();
            for (int digit = 0; digit < 5; digit++)
            {
                int bone = Array.FindIndex(hands.bones, item => item.name.EndsWith(" L Finger" + digit + "2"));
                Assert.That(bone, Is.GreaterThanOrEqualTo(0));
                var candidates = new List<(int index, float x)>();
                float end = float.PositiveInfinity;
                for (int i = 0; i < rest.Length; i++)
                {
                    BoneWeight w = weights[i];
                    float amount = (w.boneIndex0 == bone ? w.weight0 : 0) +
                        (w.boneIndex1 == bone ? w.weight1 : 0) +
                        (w.boneIndex2 == bone ? w.weight2 : 0) +
                        (w.boneIndex3 == bone ? w.weight3 : 0);
                    if (amount < 0.6f) continue;
                    float x = hands.sharedMesh.bindposes[bone].MultiplyPoint3x4(rest[i]).x;
                    candidates.Add((i, x));
                    end = Mathf.Min(end, x);
                }
                Vector3 tip = Vector3.zero;
                int count = 0;
                foreach (var vertex in candidates)
                    if (vertex.x < end + 0.003f) { tip += vertices[vertex.index]; count++; }
                Assert.That(count, Is.GreaterThan(0));
                Vector3 riflePoint = arms.Rifle.InverseTransformPoint(hands.transform.TransformPoint(tip / count));
                var contact = NraSoldierTests.WoodContact(riflePoint, wood);
                clearances.Add(contact.clearance.ToString("F4"));
                Assert.That(contact.clearance, Is.InRange(-0.003f, 0.018f),
                    $"The support fingertip {digit} must stay at the real stock during {phase}.");
                if (log && digit == 0)
                    Debug.Log($"FIRST PERSON SUPPORT THUMB {phase}: tip {riflePoint:F4}, stock {contact.point:F4}.");
            }
            Transform support = arms.Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            bool[] supportBones = Array.ConvertAll(hands.bones,
                bone => bone != null && (bone == support || bone.IsChildOf(support)));
            float deepest = float.PositiveInfinity;
            int sampled = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight w = weights[i];
                float amount = (supportBones[w.boneIndex0] ? w.weight0 : 0) +
                    (supportBones[w.boneIndex1] ? w.weight1 : 0) +
                    (supportBones[w.boneIndex2] ? w.weight2 : 0) +
                    (supportBones[w.boneIndex3] ? w.weight3 : 0);
                if (amount < 0.6f) continue;
                Vector3 point = arms.Rifle.InverseTransformPoint(hands.transform.TransformPoint(vertices[i]));
                deepest = Mathf.Min(deepest, NraSoldierTests.WoodClearance(point, wood));
                sampled++;
            }
            Assert.That(sampled, Is.GreaterThan(0));
            Assert.That(deepest, Is.GreaterThan(-0.003f),
                $"The support hand must not penetrate the stock during {phase}.");
            if (log)
                Debug.Log($"FIRST PERSON SUPPORT FINGERTIPS {phase}: signed stock distances " +
                    string.Join(", ", clearances) + $"m; deepest support skin {deepest:F4}m.");
        }
        finally { UnityEngine.Object.Destroy(posed); }
    }

    [UnityTest]
    public IEnumerator StreetThirdPersonShotTracksWorldMuzzleAndRecoilWithoutChangingImpact()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        var world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        SoldierActor player = world.Controlled;
        foreach (SoldierActor actor in world.Actors)
            if (actor != player) actor.gameObject.SetActive(false);
        var agent = player.GetComponent<NavMeshAgent>();
        Assert.That(NavMesh.SamplePosition(new Vector3(-3.95f, 0, 8.07f), out NavMeshHit spawn, 0.75f, agent.areaMask),
            Is.True);
        Assert.That(agent.Warp(spawn.position), Is.True);
        player.transform.rotation = Quaternion.identity;
        player.Pitch = 4;
        Physics.SyncTransforms();

        Camera camera = Camera.main;
        var stack = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().cameraStack;
        Camera overlay = stack[0];
        NraRifleman body = player.RefinedVisual;
        Transform shoulder = body.Animator.GetBoneTransform(HumanBodyBones.RightShoulder);
        Renderer flash = body.Rifle.Find("Rifle muzzle flash").GetComponent<Renderer>();
        var firstPerson = camera.GetComponentInChildren<NraRifleman>().Rifle.GetComponent<ServiceRifleAction>();
        const float delta = 1f / 30;
        const int aimFrame = 8, shotFrame = 30, releaseAimFrame = 54, frameCount = 73;
        float captureDelta = Time.captureDeltaTime;
        LineRenderer trace = null;
        Vector3 impact = default, shoulderAtRest = default, barrelAtRest = default;
        float lowMuzzle = 0, lowBarrelY = 0;
        int frame = 0;
        var cues = new List<(float time, AudioClip clip, float gain)>();
        void RecordCue(AudioClip clip, float gain) => cues.Add((frame * delta, clip, gain));
        world.Feedback.FirstPersonRifleCue += RecordCue;
        stack.Remove(overlay);
        try
        {
            Time.captureFramerate = 30;
            yield return null;
            for (; frame < frameCount; frame++)
            {
                world.Feedback.Observe(player, delta);
                world.AimRifle(frame >= aimFrame && frame < releaseAimFrame);
                world.StepSimulation(delta);
                player.RefreshVisuals(false);
                if (frame == aimFrame - 1)
                {
                    Assert.That(body.AimBlend, Is.Zero);
                    lowMuzzle = player.Muzzle.y;
                    lowBarrelY = body.Rifle.forward.y;
                }
                if (frame == aimFrame + 4)
                    Assert.That(body.AimBlend, Is.InRange(0.25f, 0.6f), "Show the raise, not a snap to aim.");
                if ((frame >= aimFrame && frame < shotFrame) || frame >= releaseAimFrame)
                    Assert.That(body.Rifle.forward.y,
                        Is.LessThan(Mathf.Max(lowBarrelY, camera.transform.forward.y) + 0.09f),
                        $"Do not swing the muzzle above both poses during the transition (frame {frame}).");
                if (frame == shotFrame)
                {
                    Assert.That(body.AimBlend, Is.EqualTo(1));
                    Assert.That(player.Muzzle.y - lowMuzzle, Is.GreaterThan(0.15f));
                    Assert.That(Vector3.Angle(body.Rifle.forward, camera.transform.forward), Is.LessThan(0.1f));
                    Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
                    shoulderAtRest = shoulder.position;
                    barrelAtRest = body.Rifle.forward;
                    Assert.That(Physics.Raycast(camera.transform.position, camera.transform.forward,
                        out RaycastHit aim, 180, ~0, QueryTriggerInteraction.Ignore), Is.True);
                    Vector3 origin = world.PlayerMuzzle;
                    Assert.That(Physics.Raycast(origin, (aim.point - origin).normalized,
                        out RaycastHit actualHit, 180, ~0, QueryTriggerInteraction.Ignore), Is.True);
                    impact = actualHit.point;
                    Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted), world.ShotRestriction);
                    trace = world.transform.Find("Shot").GetComponent<LineRenderer>();
                    Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity - 1));
                    Assert.That(firstPerson.MuzzleFlashActive, Is.False);
                }
                yield return null;
                if (frame == shotFrame)
                {
                    Assert.That(flash.enabled && !flash.forceRenderingOff, Is.True,
                        "A world-view shot must flash on the visible gun, not on the hidden overlay.");
                    Assert.That(Vector3.Dot(shoulderAtRest - shoulder.position, player.transform.forward),
                        Is.GreaterThan(0.02f));
                    Assert.That(body.Rifle.forward.y - barrelAtRest.y, Is.GreaterThan(0.04f));
                    Assert.That(Vector3.Distance(body.RightHand.position, body.RightGrip), Is.LessThan(0.05f));
                    Assert.That(Vector3.Distance(body.LeftHand.position, body.LeftGrip), Is.LessThan(0.05f));
                    player.RefreshVisuals(true);
                    Assert.That(flash.forceRenderingOff && !trace.enabled, Is.True);
                    player.RefreshVisuals(false);
                }
                if (frame >= shotFrame && frame <= shotFrame + 1)
                {
                    Assert.That(trace != null && trace.enabled, Is.True);
                    Assert.That(Vector3.Distance(trace.GetPosition(0), player.Muzzle), Is.LessThan(0.002f));
                    Assert.That(Vector3.Distance(trace.GetPosition(1), impact), Is.LessThan(0.002f));
                }
                if (frame == shotFrame + 10)
                {
                    Assert.That(body.AimBlend, Is.EqualTo(1), "Holding aim keeps the rifle shouldered through cycling.");
                    Assert.That(Vector3.Distance(shoulder.position, shoulderAtRest), Is.LessThan(0.008f));
                    Assert.That(flash.enabled, Is.False);
                    Assert.That(trace == null, Is.True, "The world trace must expire during the bolt cycle.");
                }
                float angle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-6, shotFrame, frame));
                Vector3 cameraOffset = Vector3.Lerp(new Vector3(2.55f, 1.25f, 0.98f),
                    new Vector3(2.35f, 1.32f, 1.55f), angle);
                Vector3 position = player.transform.TransformPoint(cameraOffset);
                Vector3 focus = player.transform.TransformPoint(new Vector3(0, 0.91f, 0.27f));
                camera.fieldOfView = 50;
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
                PrototypeSmokeTests.SaveRifleView($"street-world-shot-{frame:D4}");
            }
            Assert.That(body.AimBlend, Is.Zero, "Releasing aim returns to the low ready pose.");
            SaveRifleAudio("street-world-aim-weapon.wav", cues, frameCount * delta);
        }
        finally
        {
            world.Feedback.FirstPersonRifleCue -= RecordCue;
            stack.Add(overlay);
            Time.captureDeltaTime = captureDelta;
            player.RefreshVisuals(true);
            world.AimRifle(false);
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator StreetControlledWalkingKeepsItsFeetAndRifleConnected()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        var world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        SoldierActor player = world.Controlled;
        foreach (SoldierActor actor in world.Actors)
            if (actor != player) actor.gameObject.SetActive(false);
        var agent = player.GetComponent<NavMeshAgent>();
        Assert.That(NavMesh.SamplePosition(new Vector3(-3.95f, 0, -6), out NavMeshHit spawn, 0.75f, agent.areaMask), Is.True);
        Assert.That(agent.Warp(spawn.position), Is.True);
        player.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        NraRifleman body = player.RefinedVisual;
        Transform hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform neck = body.Animator.GetBoneTransform(HumanBodyBones.Neck);
        var soles = Array.Find(body.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name == "Layered shoe soles");
        Assert.That(soles, Is.Not.Null);
        var posedSoles = new Mesh();
        Transform[] soleBones = soles.bones;
        Transform leftFoot = body.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        bool[] leftSole = Array.ConvertAll(soles.sharedMesh.boneWeights, weight => soleBones[weight.boneIndex0] == leftFoot);
        Camera camera = Camera.main;
        var stack = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().cameraStack;
        Camera overlay = stack[0];
        stack.Remove(overlay);
        float captureDelta = Time.captureDeltaTime;
        const float delta = 1f / 30;
        Vector3 start = default;
        float leanSum = 0, maxRightGap = 0, maxLeftGap = 0;
        var soleHeights = new List<float>();
        int samples = 0, supportSamples = 0;
        float supportShift = 0;
        try
        {
            Time.captureFramerate = 30;
            yield return null;
            for (int frame = 0; frame < 135; frame++)
            {
                if (frame == 15) start = player.transform.position;
                player.MovePlayer(frame >= 15 && frame < 120 ? player.transform.forward : Vector3.zero,
                    1.75f, delta, true);
                world.AimRifle(false);
                world.StepSimulation(delta);
                player.RefreshVisuals(false);
                yield return null;
                if (frame >= 30 && frame < 115)
                {
                    Vector3 torso = neck.position - hips.position;
                    leanSum += Mathf.Atan2(Vector3.Dot(torso, player.transform.forward), torso.y) * Mathf.Rad2Deg;
                    samples++;
                    maxRightGap = Mathf.Max(maxRightGap, Vector3.Distance(body.RightHand.position, body.RightGrip));
                    maxLeftGap = Mathf.Max(maxLeftGap, Vector3.Distance(body.LeftHand.position, body.LeftGrip));
                    soles.BakeMesh(posedSoles, false);
                    float lowestLeft = float.PositiveInfinity, lowestRight = float.PositiveInfinity;
                    Vector3[] vertices = posedSoles.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        vertices[i] = soles.transform.TransformPoint(vertices[i]);
                        if (leftSole[i]) lowestLeft = Mathf.Min(lowestLeft, vertices[i].y);
                        else lowestRight = Mathf.Min(lowestRight, vertices[i].y);
                    }
                    float leftHeight = float.PositiveInfinity, rightHeight = float.PositiveInfinity;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 point = vertices[i];
                        if (point.y > (leftSole[i] ? lowestLeft : lowestRight) + 0.035f ||
                            !Physics.Raycast(point + Vector3.up * 0.16f, Vector3.down,
                                out RaycastHit floor, 0.5f, 1, QueryTriggerInteraction.Ignore))
                            continue;
                        float gap = point.y - floor.point.y;
                        if (leftSole[i]) leftHeight = Mathf.Min(leftHeight, gap);
                        else rightHeight = Mathf.Min(rightHeight, gap);
                    }
                    Assert.That(Mathf.Min(leftHeight, rightHeight), Is.LessThan(float.PositiveInfinity));
                    soleHeights.Add(Mathf.Min(leftHeight, rightHeight));
                    if (Mathf.Abs(leftHeight - rightHeight) > 0.045f)
                    {
                        float supportSide = leftHeight < rightHeight ? -1 : 1;
                        supportShift += supportSide * Vector3.Dot(torso, player.transform.right);
                        supportSamples++;
                    }
                }
                if (frame == 120)
                    Assert.That(Vector3.Distance(start, player.transform.position), Is.InRange(5.5f, 6.4f));
                Vector3 focus = player.transform.TransformPoint(new Vector3(0, 0.9f, 0.1f));
                camera.fieldOfView = 50;
                Vector3 position = player.transform.TransformPoint(new Vector3(2.85f, 1.22f, 0.85f));
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
                PrototypeSmokeTests.SaveRifleView($"controlled-walk-side-{frame:D4}");
                position = player.transform.TransformPoint(new Vector3(0.55f, 1.24f, 3.25f));
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
                PrototypeSmokeTests.SaveRifleView($"controlled-walk-front-{frame:D4}");
            }
            Debug.Log($"CONTROLLED WALK: mean torso lean {leanSum / samples:F2} degrees; " +
                $"right/left grip gap {maxRightGap:F3}/{maxLeftGap:F3} m; " +
                $"torso shift toward support {supportShift / supportSamples:F3} m ({supportSamples} samples).");
            soleHeights.Sort();
            Debug.Log($"CONTROLLED WALK SOLES: lowest {soleHeights[0]:F3} m, " +
                $"median {soleHeights[soleHeights.Count / 2]:F3} m, " +
                $"90th {soleHeights[(soleHeights.Count - 1) * 9 / 10]:F3} m, max {soleHeights[soleHeights.Count - 1]:F3} m.");
            Assert.That(leanSum / samples, Is.GreaterThan(9f), "Walking should have a modest forward weight shift.");
            Assert.That(supportSamples, Is.GreaterThan(24), "The walk must have sustained single-foot support.");
            Assert.That(supportShift / supportSamples, Is.GreaterThan(0.035f),
                "The torso should settle toward the supporting side as the other foot swings.");
            Assert.That(soleHeights[(soleHeights.Count - 1) * 9 / 10], Is.LessThan(0.015f),
                "The planted foot should stay close to the physical ground throughout the walk.");
            Assert.That(soleHeights[0], Is.GreaterThan(-0.005f), "The grounded foot must not sink into the street.");
            Assert.That(maxRightGap, Is.LessThan(0.035f));
            Assert.That(maxLeftGap, Is.LessThan(0.035f));
        }
        finally
        {
            UnityEngine.Object.Destroy(posedSoles);
            stack.Add(overlay);
            Time.captureDeltaTime = captureDelta;
            player.RefreshVisuals(true);
            world.AimRifle(false);
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator StreetControlledSprintKeepsSeparateFootLanesAndClosesTheStride() =>
        CheckStreetSprintStride(60, -3.95f, false);

    [UnityTest]
    public IEnumerator StreetControlledSprintKeepsSoleContactAtThirtyHertzAndChangesLane() =>
        CheckStreetSprintStride(30, -4.25f, true);

    private IEnumerator CheckStreetSprintStride(int rate, float startX, bool changeLane)
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        var world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        SoldierActor player = world.Controlled;
        foreach (SoldierActor actor in world.Actors)
            if (actor != player) actor.gameObject.SetActive(false);
        var agent = player.GetComponent<NavMeshAgent>();
        Assert.That(NavMesh.SamplePosition(new Vector3(startX, 0, -6), out NavMeshHit spawn, 0.75f, agent.areaMask), Is.True);
        Assert.That(agent.Warp(spawn.position), Is.True);
        player.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        world.AimRifle(false);

        Animator animator = player.RefinedVisual.Animator;
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        Transform leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Transform rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Transform leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        Transform rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Transform leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
        Transform rightToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
        Transform leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        Transform rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
        var soles = Array.Find(player.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(),
            skin => skin.name == "Layered shoe soles");
        Assert.That(soles, Is.Not.Null);
        var posedSoles = new Mesh();
        Transform[] soleBones = soles.bones;
        bool[] leftSole = Array.ConvertAll(soles.sharedMesh.boneWeights, weight => soleBones[weight.boneIndex0] == leftFoot);
        Camera camera = Camera.main;
        var stack = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().cameraStack;
        Camera overlay = stack[0];
        stack.Remove(overlay);
        float captureDelta = Time.captureDeltaTime;
        bool capture = !changeLane && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"));
        string diagnosticsPath = rate == 60 ? Environment.GetEnvironmentVariable("SHANHE_SPRINT_DIAGNOSTICS_PATH") : null;
        using var trajectory = string.IsNullOrEmpty(diagnosticsPath) ? null : new StreamWriter(diagnosticsPath);
        using var driftCsv = trajectory == null ? null : new StreamWriter(Path.ChangeExtension(diagnosticsPath, ".sole.csv"));
#if UNITY_EDITOR
        using var plantCsv = trajectory == null ? null : new StreamWriter(Path.ChangeExtension(diagnosticsPath, ".plant.csv"));
        plantCsv?.WriteLine("frame,time_s,side,support,previous_support,reach,elapsed,blend,has_anchor,transition," +
            "input_right,input_forward,output_right,output_forward,anchor_right,anchor_forward," +
            "pivot_section,pivot_index,pivot_x,pivot_y,pivot_z,compensation_right,compensation_forward");
        var plantSamples = new NraRifleman.SprintPlantDiagnostic?[2];
        void SamplePlant(NraRifleman.SprintPlantDiagnostic sample) => plantSamples[sample.IsLeft ? 0 : 1] = sample;
#endif
        trajectory?.WriteLine("frame,time_s,side,weight,contact,edge,sole_gap_m,high_swing,ankle_from_thigh_right_m," +
            "thigh_right_m,thigh_forward_m,thigh_up_m,knee_right_m,knee_forward_m,knee_up_m," +
            "ankle_right_m,ankle_forward_m,ankle_up_m,root_world_x_m,root_world_y_m,root_world_z_m," +
            "unplanted_target_right_m,unplanted_target_forward_m,unplanted_target_up_m," +
            "final_target_right_m,final_target_forward_m,final_target_up_m");
        driftCsv?.WriteLine("frame,time_s,side,vertex,right_m_s,forward_m_s,horizontal_m_s");
        var (leftContact, rightContact) = ((bool?)null, (bool?)null);
        float sampledWeight = 0;
        Vector3 leftUnplanted = default, rightUnplanted = default, leftGoal = default, rightGoal = default;
#if UNITY_EDITOR
        void SampleTargets(float weight, Vector3 leftInitial, Vector3 rightInitial, Vector3 leftFinal, Vector3 rightFinal)
        {
            sampledWeight = weight;
            (leftUnplanted, rightUnplanted, leftGoal, rightGoal) = (leftInitial, rightInitial, leftFinal, rightFinal);
        }
#endif
        float delta = 1f / rate;
        int jogStart = 2 * rate / 5, sprintStart = 2 * rate, cruiseEnd = 4 * rate;
        int stop = cruiseEnd + (changeLane ? 2 * rate / 5 : 0), frames = stop + 23 * rate / 30;
        float origin = player.transform.position.z, sprintOrigin = origin;
        float cruiseEndX = 0;
        float minimumStepWidth = float.PositiveInfinity, maximumReach = 0;
        float minShoulderYaw = float.PositiveInfinity, maxShoulderYaw = float.NegativeInfinity;
        float brakingLean = 0, idleLean = 0;
        float minimumHipX = float.PositiveInfinity, maximumHipX = float.NegativeInfinity;
        float minimumNeckX = float.PositiveInfinity, maximumNeckX = float.NegativeInfinity;
        float minimumPelvisYaw = float.PositiveInfinity, maximumPelvisYaw = float.NegativeInfinity;
        float maximumPelvisRoll = 0, maximumTorsoRoll = 0;
        var supportKneeTurn = new List<float>();
        var leftSwingLateral = new List<float>();
        var rightSwingLateral = new List<float>();
        var leftStride = new List<(float gap, float flexion)>();
        var rightStride = new List<(float gap, float flexion)>();
        var leftGroundDrift = new List<float>();
        var rightGroundDrift = new List<float>();
        var previousPlanted = new bool[leftSole.Length];
        var previousSolePosition = new Vector3[leftSole.Length];
        int touchdownVertexSamples = 0;
        float touchdownVertexPeak = 0;
        float maxHipSpeed = 0, previousHipHeight = 0;
        const float contactBand = 0.024f;
        string Coordinates(Vector3 point)
        {
            Vector3 local = player.transform.InverseTransformPoint(point);
            return FormattableString.Invariant($"{local.x:R},{local.z:R},{local.y:R}");
        }
        void WriteTrajectory(int frame, string side, Transform thigh, Transform knee, Transform foot,
            Transform otherFoot, float gap, Vector3 unplanted, Vector3 goal, ref bool? previous)
        {
            bool? contact = float.IsPositiveInfinity(gap) ? null : gap <= contactBand;
            string edge = previous.HasValue && contact.HasValue && previous != contact
                ? contact.Value ? "touchdown" : "liftoff" : "";
            previous = contact;
            Vector3 root = player.transform.position;
            float lateral = Vector3.Dot(foot.position - thigh.position, player.transform.right);
            int swinging = foot.position.y >= otherFoot.position.y + 0.1f ? 1 : 0;
            string targets = sampledWeight > 0 ? Coordinates(unplanted) + "," + Coordinates(goal) : ",,,,,";
            trajectory.WriteLine(FormattableString.Invariant($"{frame},{frame * delta:R},{side},{sampledWeight:R},") +
                (contact.HasValue ? $"{(contact.Value ? 1 : 0)},{edge},{gap.ToString("R", CultureInfo.InvariantCulture)}," : ",,,") +
                FormattableString.Invariant($"{swinging},{lateral:R},{Coordinates(thigh.position)},{Coordinates(knee.position)},") +
                FormattableString.Invariant($"{Coordinates(foot.position)},{root.x:R},{root.y:R},{root.z:R},{targets}"));
        }
        float KneeFlexion(Transform thigh, Transform knee, Transform foot) =>
            Vector3.Angle(knee.position - thigh.position, foot.position - knee.position);
        void MeasureSupportKnee(Transform thigh, Transform knee, Transform foot, Transform toes)
        {
            Vector3 legAxis = (foot.position - thigh.position).normalized;
            Vector3 kneeBend = Vector3.ProjectOnPlane(knee.position - thigh.position, legAxis);
            Vector3 toeHeading = Vector3.ProjectOnPlane(toes.position - foot.position, Vector3.up);
            if (kneeBend.sqrMagnitude > 0.0004f && toeHeading.z > 0.05f)
                supportKneeTurn.Add(Vector3.Angle(kneeBend, Vector3.ProjectOnPlane(toeHeading, legAxis)));
        }
        void CheckBoot(string side, List<(float gap, float flexion)> stride, List<float> drift)
        {
            float deepestGap = float.PositiveInfinity;
            int landings = 0;
            for (int i = 0; i < stride.Count; i++)
            {
                deepestGap = Mathf.Min(deepestGap, stride[i].gap);
                if (i == 0 || stride[i - 1].gap <= contactBand || stride[i].gap > contactBand) continue;
                int release = i + 1;
                while (release < stride.Count && stride[release].gap <= contactBand) release++;
                if (release == stride.Count) continue;
                float duration = (release - i) * delta;
                Assert.That(duration, Is.InRange(0.095f, 0.235f), $"{side} support at frame {i}.");
                float loadingFlexion = 0;
                for (int j = i; j < release && (j - i) * delta <= 0.07f; j++)
                    loadingFlexion = Mathf.Max(loadingFlexion, stride[j].flexion);
                Assert.That(loadingFlexion, Is.GreaterThan(27f), $"{side} knee should not lock when taking weight.");
                landings++;
            }
            Assert.That(deepestGap, Is.GreaterThan(-0.008f), $"{side} sole must not clip through the street.");
            if (rate == 60 && side == "left")
                Assert.That(deepestGap, Is.GreaterThanOrEqualTo(0.001f), "Do not lower the left sole below its previous clearance.");
            Assert.That(landings, Is.GreaterThanOrEqualTo(2), $"Measure repeated landings on the {side} boot.");
            Assert.That(drift.Count, Is.GreaterThan(200), $"Measure consecutive planted sole points on the {side} boot.");
            drift.Sort();
            float median = drift[drift.Count / 2], p90 = drift[(drift.Count - 1) * 9 / 10];
            Debug.Log($"SPRINT {side} SOLE: {rate} Hz, {landings} complete plants, " +
                $"minimum clearance {deepestGap:F3} m, drift median {median:F3} and p90 {p90:F3} m/s.");
            Assert.That(median, Is.LessThan(0.18f), $"{side} supported sole should hold through boot roll.");
            Assert.That(p90, Is.LessThan(0.75f), $"{side} should not slide in or out of contact.");
            if (rate == 60 && side == "left")
                Assert.That(p90, Is.LessThan(0.35f), "The left sole should settle promptly after touchdown.");
        }
        try
        {
#if UNITY_EDITOR
            if (trajectory != null)
            {
                player.RefinedVisual.SprintStanceSampled += SampleTargets;
                player.RefinedVisual.SprintPlantSampled += SamplePlant;
            }
#endif
            Time.captureFramerate = rate;
            yield return null;
            for (int frame = 0; frame < frames; frame++)
            {
                if (frame == sprintStart)
                {
                    sprintOrigin = player.transform.position.z;
                    Assert.That(sprintOrigin - origin, Is.InRange(3.8f, 4.4f));
                }
                if (frame == cruiseEnd)
                {
                    Assert.That(player.transform.position.z - sprintOrigin, Is.InRange(7.7f, 8.3f));
                    cruiseEndX = player.transform.position.x;
                }
                if (changeLane && frame == stop)
                    Assert.That(player.transform.position.x - cruiseEndX, Is.GreaterThan(0.13f), "The alternate lane is reachable.");
                bool sprint = frame >= sprintStart && frame < stop;
                sampledWeight = 0;
#if UNITY_EDITOR
                plantSamples[0] = plantSamples[1] = null;
#endif
                player.State.IsSprinting = sprint;
                Vector3 direction = changeLane && frame >= cruiseEnd
                    ? (player.transform.forward + 0.25f * player.transform.right).normalized : player.transform.forward;
                player.MovePlayer(frame >= jogStart && frame < stop ? direction : Vector3.zero, sprint ? 4.1f : 2.7f, delta);
                world.StepSimulation(delta);
                player.RefreshVisuals(false);
                yield return null;

                int settled = sprintStart + 2 * rate / 5;
                if (frame >= settled && sprint)
                {
                    float hipHeight = hips.position.y - player.transform.position.y;
                    if (frame > settled) maxHipSpeed = Mathf.Max(maxHipSpeed, Mathf.Abs(hipHeight - previousHipHeight) / delta);
                    previousHipHeight = hipHeight;
                }
                if (frame >= settled && frame < cruiseEnd)
                {
                    Vector3 pelvisAxis = player.transform.InverseTransformDirection(rightThigh.position - leftThigh.position);
                    Vector3 bodyAxis = player.transform.InverseTransformDirection(neck.position - hips.position);
                    float hipX = player.transform.InverseTransformPoint(hips.position).x;
                    float neckX = player.transform.InverseTransformPoint(neck.position).x;
                    float pelvisYaw = Mathf.Atan2(pelvisAxis.z, pelvisAxis.x) * Mathf.Rad2Deg;
                    minimumHipX = Mathf.Min(minimumHipX, hipX);
                    maximumHipX = Mathf.Max(maximumHipX, hipX);
                    minimumNeckX = Mathf.Min(minimumNeckX, neckX);
                    maximumNeckX = Mathf.Max(maximumNeckX, neckX);
                    minimumPelvisYaw = Mathf.Min(minimumPelvisYaw, pelvisYaw);
                    maximumPelvisYaw = Mathf.Max(maximumPelvisYaw, pelvisYaw);
                    maximumPelvisRoll = Mathf.Max(maximumPelvisRoll,
                        Mathf.Abs(Mathf.Atan2(pelvisAxis.y, pelvisAxis.x) * Mathf.Rad2Deg));
                    maximumTorsoRoll = Mathf.Max(maximumTorsoRoll,
                        Mathf.Abs(Mathf.Atan2(bodyAxis.x, bodyAxis.y) * Mathf.Rad2Deg));
                    if (leftFoot.position.y > rightFoot.position.y + 0.1f)
                        leftSwingLateral.Add(Mathf.Abs(Vector3.Dot(leftFoot.position - leftThigh.position, player.transform.right)));
                    if (rightFoot.position.y > leftFoot.position.y + 0.1f)
                        rightSwingLateral.Add(Mathf.Abs(Vector3.Dot(rightFoot.position - rightThigh.position, player.transform.right)));
                    minimumStepWidth = Mathf.Min(minimumStepWidth, rightFoot.position.x - leftFoot.position.x);
                    maximumReach = Mathf.Max(maximumReach,
                        Mathf.Max(leftFoot.position.z, rightFoot.position.z) - hips.position.z);
                    Vector3 shoulders = rightShoulder.position - leftShoulder.position;
                    float yaw = Mathf.Atan2(shoulders.z, shoulders.x) * Mathf.Rad2Deg;
                    minShoulderYaw = Mathf.Min(minShoulderYaw, yaw);
                    maxShoulderYaw = Mathf.Max(maxShoulderYaw, yaw);
                    // Measure the low leg, not the folded knee while its foot is swinging.
                    if (leftFoot.position.y + 0.045f < rightFoot.position.y)
                        MeasureSupportKnee(leftThigh, leftKnee, leftFoot, leftToes);
                    if (rightFoot.position.y + 0.045f < leftFoot.position.y)
                        MeasureSupportKnee(rightThigh, rightKnee, rightFoot, rightToes);

                }
                bool summarize = frame >= settled && frame < cruiseEnd;
                bool export = trajectory != null && sprint;
                if (summarize || export)
                {
                    soles.BakeMesh(posedSoles, false);
                    float leftGap = float.PositiveInfinity, rightGap = float.PositiveInfinity;
                    Vector3[] vertices = posedSoles.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 point = soles.transform.TransformPoint(vertices[i]);
                        if (point.y - player.transform.position.y > 0.18f || !Physics.Raycast(point + Vector3.up * 0.14f,
                            Vector3.down, out RaycastHit floor, 0.5f, 1, QueryTriggerInteraction.Ignore))
                        {
                            previousPlanted[i] = false;
                            continue;
                        }
                        float clearance = point.y - floor.point.y;
                        bool planted = clearance >= -0.02f && clearance <= 0.02f;
                        if (planted && previousPlanted[i])
                        {
                            Vector3 velocity = Vector3.ProjectOnPlane(point - previousSolePosition[i], Vector3.up) / delta;
                            if (summarize && frame > settled)
                                (leftSole[i] ? leftGroundDrift : rightGroundDrift).Add(velocity.magnitude);
                            if (rate == 60 && frame == 174 && leftSole[i] && (i == 117 || i == 118))
                            {
                                touchdownVertexSamples++;
                                touchdownVertexPeak = Mathf.Max(touchdownVertexPeak,
                                    Mathf.Abs(Vector3.Dot(velocity, player.transform.forward)));
                            }
                            if (export)
                                driftCsv.WriteLine(FormattableString.Invariant(
                                    $"{frame},{frame * delta:R},{(leftSole[i] ? "left" : "right")},{i},{Vector3.Dot(velocity, player.transform.right):R},{Vector3.Dot(velocity, player.transform.forward):R},{velocity.magnitude:R}"));
                        }
                        previousPlanted[i] = planted;
                        previousSolePosition[i] = point;
                        if (leftSole[i]) leftGap = Mathf.Min(leftGap, clearance);
                        else rightGap = Mathf.Min(rightGap, clearance);
                    }
                    if (summarize)
                    {
                        leftStride.Add((leftGap, KneeFlexion(leftThigh, leftKnee, leftFoot)));
                        rightStride.Add((rightGap, KneeFlexion(rightThigh, rightKnee, rightFoot)));
                    }
                    if (export)
                    {
                        WriteTrajectory(frame, "left", leftThigh, leftKnee, leftFoot, rightFoot, leftGap,
                            leftUnplanted, leftGoal, ref leftContact);
                        WriteTrajectory(frame, "right", rightThigh, rightKnee, rightFoot, leftFoot, rightGap,
                            rightUnplanted, rightGoal, ref rightContact);
#if UNITY_EDITOR
                        for (int footIndex = 0; footIndex < 2; footIndex++)
                        {
                            if (!plantSamples[footIndex].HasValue) continue;
                            var sample = plantSamples[footIndex].Value;
                            Vector3 input = player.transform.InverseTransformPoint(sample.Input);
                            Vector3 output = player.transform.InverseTransformPoint(sample.Output);
                            Vector3 anchor = player.transform.InverseTransformPoint(sample.Anchor);
                            Vector3 compensation = player.transform.InverseTransformDirection(sample.RotationCompensation);
                            string anchorColumns = sample.HasAnchor
                                ? FormattableString.Invariant($"{anchor.x:R},{anchor.z:R}") : ",";
                            plantCsv.WriteLine(FormattableString.Invariant(
                                $"{frame},{frame * delta:R},{(footIndex == 0 ? "left" : "right")},{sample.Support:R},{sample.PreviousSupport:R},{sample.Reach:R},{sample.Elapsed:R},{sample.Blend:R},{(sample.HasAnchor ? 1 : 0)},{sample.Transition},{input.x:R},{input.z:R},{output.x:R},{output.z:R},{anchorColumns},{sample.PivotSection},{sample.PivotIndex},{sample.Pivot.x:R},{sample.Pivot.y:R},{sample.Pivot.z:R},{compensation.x:R},{compensation.z:R}"));
                        }
#endif
                    }
                }
                if (frame == settled + rate / 3)
                {
                    Vector3 hipPosition = hips.position, leftPosition = leftFoot.position, rightPosition = rightFoot.position;
                    Quaternion hipRotation = hips.rotation;
                    player.RefinedVisual.AdvancePose(0);
                    player.RefinedVisual.AdvancePose(0);
                    Assert.That(Vector3.Distance(hips.position, hipPosition), Is.LessThan(0.0001f),
                        "A repeated zero-time pose must not accumulate the pelvis correction.");
                    Assert.That(Quaternion.Angle(hips.rotation, hipRotation), Is.LessThan(0.05f));
                    Assert.That(Vector3.Distance(leftFoot.position, leftPosition), Is.LessThan(0.0001f));
                    Assert.That(Vector3.Distance(rightFoot.position, rightPosition), Is.LessThan(0.0001f));
                }
                int brakeSample = stop + 11 * rate / 60;
                if (frame == brakeSample || frame == frames - 1)
                {
                    Vector3 torso = neck.position - hips.position;
                    float lean = Mathf.Atan2(torso.z, torso.y) * Mathf.Rad2Deg;
                    if (frame == brakeSample) brakingLean = lean;
                    else idleLean = lean;
                }

                if (!capture || frame % 2 != 0) continue;
                camera.fieldOfView = 50;
                Vector3 focus = player.transform.TransformPoint(new Vector3(0, 0.90f, 0.15f));
                Vector3 side = player.transform.TransformPoint(new Vector3(3.08f, 1.26f, 0.15f));
                camera.transform.SetPositionAndRotation(side, Quaternion.LookRotation(focus - side));
                PrototypeSmokeTests.SaveRifleView($"current-run-side-{frame / 2:D4}");
                Vector3 front = player.transform.TransformPoint(new Vector3(0, 1.26f, 3.20f));
                camera.transform.SetPositionAndRotation(front, Quaternion.LookRotation(focus - front));
                PrototypeSmokeTests.SaveRifleView($"current-run-front-{frame / 2:D4}");
                Vector3 rear = player.transform.TransformPoint(new Vector3(0, 1.26f, -3.08f));
                camera.transform.SetPositionAndRotation(rear, Quaternion.LookRotation(focus - rear));
                PrototypeSmokeTests.SaveRifleView($"current-run-rear-{frame / 2:D4}");
            }
            Assert.That(player.State.IsMoving, Is.False);
            CheckBoot("left", leftStride, leftGroundDrift);
            CheckBoot("right", rightStride, rightGroundDrift);
            if (rate == 60)
            {
                Assert.That(touchdownVertexSamples, Is.EqualTo(2), "Measure both left sole vertices after touchdown.");
                Assert.That(touchdownVertexPeak, Is.LessThan(1.9f), "Limit the initial forward touchdown slip.");
            }
            Assert.That(maximumHipX - minimumHipX, Is.LessThan(0.15f), "The hips must not lurch across the foot lanes.");
            Assert.That(maximumNeckX - minimumNeckX, Is.LessThan(0.15f), "The upper body must not follow a sideways hop.");
            Assert.That(maximumPelvisRoll, Is.LessThan(6f), "Keep natural pelvic tilt without dropping to one side.");
            Assert.That(maximumTorsoRoll, Is.LessThan(6.5f), "The carrier should not roll onto alternate legs.");
            Assert.That(maximumPelvisYaw - minimumPelvisYaw, Is.LessThan(35f), "Limit pelvic twist without freezing the stride.");
            foreach (var swing in new[] { leftSwingLateral, rightSwingLateral })
            {
                Assert.That(swing.Count, Is.GreaterThan(rate / 3), "Measure both legs during recovery.");
                swing.Sort();
                Assert.That(swing[(swing.Count - 1) * 9 / 10], Is.LessThan(0.12f),
                    "The recovering boot should pass beneath its hip rather than trailing to one side.");
            }
            Assert.That(leftSwingLateral[(leftSwingLateral.Count - 1) * 9 / 10], Is.LessThan(0.070f),
                "The recovering left boot should not tuck excessively inside its thigh.");
            Debug.Log($"SPRINT LATERAL: {rate} Hz, hip span {maximumHipX - minimumHipX:F3} m, " +
                $"neck span {maximumNeckX - minimumNeckX:F3} m, maximum pelvis/torso roll " +
                $"{maximumPelvisRoll:F2}/{maximumTorsoRoll:F2} degrees, " +
                $"left/right swing lateral p90 {leftSwingLateral[(leftSwingLateral.Count - 1) * 9 / 10]:F3}/" +
                $"{rightSwingLateral[(rightSwingLateral.Count - 1) * 9 / 10]:F3} m.");
            Assert.That(supportKneeTurn.Count, Is.GreaterThan(3 * rate / 4));
            supportKneeTurn.Sort();
            float kneeTurnP90 = supportKneeTurn[(supportKneeTurn.Count - 1) * 9 / 10];
            Debug.Log($"SPRINT LANDING: minimum step width {minimumStepWidth:F3} m, maximum forward reach " +
                $"{maximumReach:F3} m, shoulder yaw range {maxShoulderYaw - minShoulderYaw:F2} degrees, " +
                $"braking-to-idle lean {brakingLean - idleLean:F2} degrees, " +
                $"support knee-to-toe p90 {kneeTurnP90:F2} degrees ({supportKneeTurn.Count} samples), " +
                $"peak vertical hip speed {maxHipSpeed:F3} m/s.");
            Assert.That(maxHipSpeed, Is.LessThan(1.8f), "The hips should release the stance smoothly.");
            Assert.That(kneeTurnP90, Is.LessThan(30f), "The low knee should bend in the same direction as its boot.");
            Assert.That(minimumStepWidth, Is.GreaterThan(0.16f), "The feet should keep separate lanes through the stride.");
            Assert.That(maximumReach, Is.LessThan(0.26f), "The leading foot should not reach as far ahead of the hips.");
            Assert.That(maxShoulderYaw - minShoulderYaw, Is.LessThan(32f), "The shoulders should not swing across the step.");
            Assert.That(brakingLean - idleLean, Is.GreaterThan(12f), "The torso should not straighten before the closing steps.");
        }
        finally
        {
#if UNITY_EDITOR
            if (trajectory != null)
            {
                player.RefinedVisual.SprintStanceSampled -= SampleTargets;
                player.RefinedVisual.SprintPlantSampled -= SamplePlant;
            }
#endif
            UnityEngine.Object.Destroy(posedSoles);
            stack.Add(overlay);
            Time.captureDeltaTime = captureDelta;
            player.RefreshVisuals(true);
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator StreetControlledSprintMatchesTravelAndTucksTheVisibleRifle()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        var world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        SoldierActor player = world.Controlled;
        foreach (SoldierActor actor in world.Actors)
            if (actor != player) actor.gameObject.SetActive(false);
        var agent = player.GetComponent<NavMeshAgent>();
        Assert.That(NavMesh.SamplePosition(new Vector3(-3.95f, 0, -6), out NavMeshHit spawn, 0.75f, agent.areaMask),
            Is.True);
        Assert.That(agent.Warp(spawn.position), Is.True);
        player.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        NraRifleman body = player.RefinedVisual;
        Transform hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform neck = body.Animator.GetBoneTransform(HumanBodyBones.Neck);
        var soles = Array.Find(body.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name == "Layered shoe soles");
        Assert.That(soles, Is.Not.Null);
        var posed = new Mesh();
        Camera camera = Camera.main;
        var stack = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().cameraStack;
        Camera overlay = stack[0];
        stack.Remove(overlay);
        float captureDelta = Time.captureDeltaTime;
        const float delta = 1f / 60;
        const int runStart = 80, runEnd = 238, aimStart = 274, shotFrame = 338, aimEnd = 410, frameCount = 448;
        const int soleSampleInterval = 3;
        Vector3 runOrigin = default;
        Vector3[] previous = null;
        float previousHeight = 0, walkLeanSum = 0, runLeanSum = 0, walkPitchSum = 0, runPitchSum = 0;
        float rightGap = 0, leftGap = 0, muzzleBeforeAim = 0;
        int walkSamples = 0, runSamples = 0;
        var groundDrift = new List<float>();
        int frame = 0;
        var cues = new List<(float time, AudioClip clip, float gain)>();
        void RecordCue(AudioClip clip, float gain) => cues.Add((frame * delta, clip, gain));
        world.Feedback.FirstPersonRifleCue += RecordCue;
        player.Pitch = 4;
        try
        {
            Time.captureFramerate = 60;
            yield return null;
            for (; frame < frameCount; frame++)
            {
                bool walk = frame >= 16 && frame < runStart;
                bool sprint = frame >= runStart && frame < runEnd;
                if (frame == runStart) runOrigin = player.transform.position;
                if (frame == runEnd)
                    Assert.That(Vector3.Distance(runOrigin, player.transform.position), Is.InRange(10.2f, 10.96f));
                player.State.IsSprinting = sprint;
                player.MovePlayer(walk || sprint ? player.transform.forward : Vector3.zero,
                    sprint ? 4.1f : walk ? 1.75f : 2.7f, delta, walk);
                world.Feedback.Observe(player, delta);
                world.AimRifle(frame >= aimStart && frame < aimEnd);
                world.StepSimulation(delta);
                player.RefreshVisuals(false);
                if (frame == aimStart - 1) muzzleBeforeAim = player.Muzzle.y;
                if (frame >= shotFrame - 24 && frame <= shotFrame)
                    Assert.That(body.AimBlend, Is.EqualTo(1), "Settle into aim before the shot.");
                if (frame == shotFrame)
                {
                    Assert.That(player.State.IsMoving, Is.False);
                    Assert.That(player.Muzzle.y - muzzleBeforeAim, Is.GreaterThan(0.15f));
                    Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted), world.ShotRestriction);
                }
                yield return null;

                Vector3 upperBody = neck.position - hips.position;
                float lean = Mathf.Atan2(Vector3.Dot(upperBody, player.transform.forward), upperBody.y) * Mathf.Rad2Deg;
                float pitch = -body.Rifle.forward.y;
                if (frame >= 34 && frame < runStart)
                {
                    walkLeanSum += lean;
                    walkPitchSum += pitch;
                    walkSamples++;
                }
                if (frame >= runStart + 26 && sprint)
                {
                    Assert.That(player.State.IsSprinting, Is.True);
                    runLeanSum += lean;
                    runPitchSum += pitch;
                    runSamples++;
                    rightGap = Mathf.Max(rightGap, Vector3.Distance(body.RightHand.position, body.RightGrip));
                    leftGap = Mathf.Max(leftGap, Vector3.Distance(body.LeftHand.position, body.LeftGrip));
                    // Measure short planted intervals rather than instantaneous heel/toe roll.
                    if (frame % soleSampleInterval == 0)
                    {
                        float height = player.transform.position.y;
                        soles.BakeMesh(posed, false);
                        Vector3[] current = posed.vertices;
                        for (int i = 0; i < current.Length; i++)
                        {
                            current[i] = soles.transform.TransformPoint(current[i]);
                            if (previous != null && Mathf.Max(current[i].y - height, previous[i].y - previousHeight) < 0.02f)
                                groundDrift.Add(Mathf.Abs(Vector3.Dot(current[i] - previous[i], player.transform.forward)) /
                                    (delta * soleSampleInterval));
                        }
                        previous = current;
                        previousHeight = height;
                    }
                }
                float close = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(runEnd, shotFrame, frame));
                Vector3 position = player.transform.TransformPoint(Vector3.Lerp(new Vector3(2.85f, 1.26f, 1.08f),
                    new Vector3(2.62f, 1.33f, 1.6f), close));
                Vector3 focus = player.transform.TransformPoint(new Vector3(0, 0.92f, 0.3f));
                camera.fieldOfView = 50;
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
                if (frame % 2 == 0) PrototypeSmokeTests.SaveRifleView($"street-world-sprint-{frame / 2:D4}");
            }
            SaveRifleAudio("street-world-sprint-weapon.wav", cues, frameCount * delta);
            Assert.That(groundDrift.Count, Is.GreaterThan(300));
            groundDrift.Sort();
            float median = groundDrift[groundDrift.Count / 2];
            float p90 = groundDrift[(groundDrift.Count - 1) * 9 / 10];
            float leanGain = runLeanSum / runSamples - walkLeanSum / walkSamples;
            float pitchGain = runPitchSum / runSamples - walkPitchSum / walkSamples;
            Debug.Log($"WORLD SPRINT: lean gain {leanGain:F2} degrees, muzzle depression gain {pitchGain:F3}, " +
                $"ground slip median {median:F3} and p90 {p90:F3} m/s; right and left gaps {rightGap:F3}, {leftGap:F3} m.");
            Assert.That(leanGain, Is.GreaterThan(5), "The torso should lean more in a sprint than at a walk.");
            Assert.That(pitchGain, Is.GreaterThan(0.12f), "Sprinting should carry the rifle lower.");
            Assert.That(median, Is.LessThan(0.25f), "The planted soles must keep up with the sprint displacement.");
            Assert.That(rightGap, Is.LessThan(0.035f), "The trigger hand should not lose its grip while running.");
            Assert.That(leftGap, Is.LessThan(0.035f), "The support hand should not leave the fore-end while running.");
        }
        finally
        {
            world.Feedback.FirstPersonRifleCue -= RecordCue;
            UnityEngine.Object.Destroy(posed);
            stack.Add(overlay);
            Time.captureDeltaTime = captureDelta;
            player.RefreshVisuals(true);
            world.AimRifle(false);
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator StreetRifleChecksNearbyCoverAndFiresFromItsActualMuzzle()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        SoldierActor player = world.Controlled;
        foreach (SoldierActor actor in world.Actors)
            if (actor != player) actor.gameObject.SetActive(false);
        world.Simulation.Tick(player.State.FireLockRemaining + 0.01f);
        Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(4.7f, 0.12f, 4)), Is.True);
        player.transform.rotation = Quaternion.identity;
        player.Pitch = 0;
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            Physics.SyncTransforms();
            world.AimRifle(false);
            Assert.That(world.MuzzleBlocked, Is.False);
            Vector3 eye = player.Eye;
            Vector3 muzzle = world.PlayerMuzzle;
            target.transform.position = eye + Vector3.forward * 3;
            target.transform.localScale = Vector3.one * 0.25f;
            cover.transform.position = Vector3.Lerp(eye, muzzle, 0.65f);
            cover.transform.localScale = Vector3.one * 0.06f;
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(eye, Vector3.forward, out RaycastHit visible, 4), Is.True);
            Assert.That(visible.collider.gameObject, Is.SameAs(target), "Near cover must leave the camera ray clear.");
            world.AimRifle(false);
            Assert.That(world.MuzzleBlocked, Is.True);
            Assert.That(world.TryFireControlled(), Is.Null);
            Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
            world.SetPause(true);
            Assert.That(world.TryFireControlled(), Is.Null);
            Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));

            cover.SetActive(false);
            Physics.SyncTransforms();
            world.SetPause(false);
            world.AimRifle(true);
            Assert.That(world.MuzzleBlocked, Is.False);
            Assert.That(world.IsAiming, Is.True);
            world.AimRifle(false);
            muzzle = world.PlayerMuzzle;
            cover.transform.position = Vector3.Lerp(muzzle, visible.point, 0.5f);
            cover.SetActive(true);
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(eye, Vector3.forward, out visible, 4), Is.True);
            Assert.That(visible.collider.gameObject, Is.SameAs(target), "Downrange cover must leave the camera ray clear.");
            world.AimRifle(false);
            Assert.That(world.MuzzleBlocked, Is.False, "Downrange cover is beyond the held rifle.");
            Assert.That(world.Simulation.Paused, Is.False);
            Assert.That(world.Simulation.InputLocked, Is.False);
            WeaponResult? shot = world.TryFireControlled();
            Assert.That(shot, Is.EqualTo(WeaponResult.Accepted),
                $"After firing: blocked {world.MuzzleBlocked}, paused {world.Simulation.Paused}, " +
                $"input locked {world.Simulation.InputLocked}.");
            Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity - 1));
            LineRenderer trace = world.transform.Find("Shot").GetComponent<LineRenderer>();
            Assert.That(Vector3.Distance(trace.GetPosition(0), muzzle), Is.LessThan(0.001f));
            Bounds bounds = cover.GetComponent<Collider>().bounds;
            bounds.Expand(0.002f);
            Assert.That(bounds.Contains(trace.GetPosition(1)), Is.True,
                "The muzzle-to-camera shot must strike downrange cover rather than pass through it.");
        }
        finally
        {
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(cover);
            world.SetPause(true);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator RefinedStreetPlayerSightsAndPhysicalShotsWorkAfterAnEnemyActuallyEntersTheDepot()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        world.StepSimulation(12);
        SoldierActor attacker = world.Actors[3];
        Assert.That(attacker.RefinedVisual, Is.Not.Null, "Street attackers must use the distinct licensed humanoid too.");
        Transform attackingThigh = attacker.RefinedVisual.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Quaternion attackingLeg = attackingThigh.localRotation;
        bool attackerStepped = false, distinctHelmet = false, distinctCloth = false;
        foreach (Renderer renderer in attacker.RefinedVisual.GetComponentsInChildren<Renderer>(true))
        {
            Assert.That(renderer.name, Is.Not.EqualTo("Chinese white sun helmet mark"));
            Assert.That(renderer.name, Is.Not.EqualTo("Sewn infantry collar tabs"));
            Assert.That(renderer.name, Is.Not.EqualTo("M1935 helmet shell"));
            distinctHelmet |= renderer.name == "Type 90 inspired helmet";
            distinctCloth |= renderer.name == "Tunic and long sleeves" && renderer.sharedMaterial.name == "Opposing khaki cotton";
        }
        Assert.That(distinctHelmet && distinctCloth, Is.True,
            "The opposing prototype needs independent headgear and cloth, not the friendly national markings.");
        foreach (SoldierActor actor in world.Actors)
            if (actor != attacker) actor.gameObject.SetActive(false);
        var approach = new SquadMoveOrder(world.MissionPoint, Vector3.back, false, false);
        int frames = 0;
        while (Vector3.Distance(attacker.transform.position, world.MissionPoint) > 0.9f && frames < 1800)
        {
            world.Simulation.Tick(0.02f);
            attacker.State.Tick(0.02f);
            attacker.StepAi(world, approach, 0.02f);
            attacker.StepVisuals(0.02f);
            attackerStepped |= Quaternion.Angle(attackingLeg, attackingThigh.localRotation) > 8;
            yield return new WaitForFixedUpdate();
            frames++;
        }
        Assert.That(frames, Is.LessThan(1800),
            "An actual unopposed attacker must navigate the street and entrance, not merely calculate a valid path.");
        Assert.That(attackerStepped, Is.True, "Actual enemy navigation must drive the reused skeleton.");
        Camera encounterCamera = Camera.main;
        Camera overlay = encounterCamera.transform.Find("First person viewmodel camera").GetComponent<Camera>();
        overlay.enabled = false;
        encounterCamera.transform.position = attacker.transform.position + new Vector3(-1.6f, 1.4f, -2.4f);
        encounterCamera.transform.LookAt(attacker.transform.position + Vector3.up * 1.15f);
        yield return null;
        PrototypeSmokeTests.SaveRifleView("refined-opposing-actual-navigation");
        encounterCamera.transform.position = attacker.transform.position + new Vector3(1.6f, 1.4f, 2.4f);
        encounterCamera.transform.LookAt(attacker.transform.position + Vector3.up * 1.15f);
        yield return null;
        PrototypeSmokeTests.SaveRifleView("refined-opposing-front");
        overlay.enabled = true;
        SoldierActor player = world.Controlled;
        player.gameObject.SetActive(true);
        Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(6, 0.12f, 4)), Is.True);
        Assert.That(attacker.GetComponent<NavMeshAgent>().Warp(new Vector3(6, 0.12f, 11)), Is.True);
        player.transform.rotation = Quaternion.identity;
        player.Pitch = 0;
        Physics.SyncTransforms();
        world.AimRifle(false);
        NraRifleman arms = Camera.main.GetComponentInChildren<NraRifleman>();
        Assert.That(arms, Is.Not.Null, "The actual first-person rifle needs the reused skinned hands and sleeves.");
        Assert.That(arms.Animator.applyRootMotion, Is.False);
        float greatestRightWrist = 0, greatestLeftWrist = 0;
        string rightWristContext = "", leftWristContext = "";
        void RecordWrists(string context)
        {
            float right = Vector3.Angle(arms.RightHand.position -
                arms.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position,
                arms.Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position - arms.RightHand.position);
            float left = Vector3.Angle(arms.LeftHand.position -
                arms.Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position,
                arms.Animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal).position - arms.LeftHand.position);
            if (right > greatestRightWrist) { greatestRightWrist = right; rightWristContext = context; }
            if (left > greatestLeftWrist) { greatestLeftWrist = left; leftWristContext = context; }
            if (context == "ready" || context == "thumb press" || context == "full clip")
                Debug.Log($"FIRST PERSON WRIST SAMPLE: {context}: right {right:F2}deg, left {left:F2}deg.");
        }
        foreach (Renderer renderer in arms.GetComponentsInChildren<Renderer>())
            if (renderer.enabled)
                Assert.That(renderer.name == "Articulated hands" || renderer.name == "Tunic and long sleeves" ||
                    renderer.name == "Tunic placket and cuffs" || renderer.name == "Double stitched garment seams",
                    Is.True, "Head and full torso must not render inside the first-person camera.");
        foreach (bool aimed in new[] { false, true })
        {
            world.AimRifle(aimed);
            RecordWrists(aimed ? "aimed" : "ready");
            Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f));
            Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
            Assert.That(Vector3.Distance(world.PlayerMuzzle,
                arms.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle)), Is.LessThan(0.001f));
            PrototypeSmokeTests.SaveRifleView(aimed ? "reused-first-person-aimed" : "reused-first-person-ready");
        }
        world.AimRifle(true);
        Assert.That(world.IsAiming, Is.True);
        Assert.That(world.MuzzleBlocked, Is.False);
        foreach (Vector3 sight in new[] { world.PlayerRearSight, world.PlayerFrontSight })
        {
            Vector3 screen = Camera.main.WorldToViewportPoint(sight);
            Assert.That(screen.x, Is.EqualTo(0.5f).Within(0.002f));
            Assert.That(screen.y, Is.EqualTo(0.5f).Within(0.002f));
            Camera weaponCamera = Camera.main.transform.Find("First person viewmodel camera").GetComponent<Camera>();
            Vector3 visible = weaponCamera.WorldToViewportPoint(sight);
            Assert.That(visible.x, Is.EqualTo(0.5f).Within(0.002f));
            Assert.That(visible.y, Is.EqualTo(0.5f).Within(0.002f));
        }
        PrototypeSmokeTests.SaveRifleView("refined-street-first-person-sights");
        Assert.That(attacker.State.Health, Is.EqualTo(100));
        Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(player.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(attacker.State.IsAlive, Is.False);
        attacker.RefreshVisuals(false);
        Assert.That(attacker.HasFallenVisual, Is.True);
        Assert.That(attacker.transform.Find("Fallen soldier").GetComponentInChildren<SkinnedMeshRenderer>(), Is.Not.Null,
            "The defeated opposing prototype must retain its skinned body, not become a geometric corpse.");
        Assert.That(attacker.transform.Find("Dropped rifle"), Is.Not.Null);
        ServiceRifleAction action = arms.Rifle.GetComponent<ServiceRifleAction>();
        Assert.That(action, Is.Not.Null);
        float greatestRetraction = 0;
        Vector3 triggerGrip = arms.RightGrip;
        bool operated = false;
        for (int i = 0; i < 35; i++)
        {
            player.State.Weapon.Tick(0.02f);
            world.AimRifle(true);
            RecordWrists("cycling " + i);
            greatestRetraction = Mathf.Max(greatestRetraction, action.BoltRetraction);
            operated |= Vector3.Distance(arms.RightGrip, triggerGrip) > 0.06f;
            Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f));
            Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
            if (i == 15)
            {
                yield return null;
                PrototypeSmokeTests.SaveRifleView("reused-first-person-bolt-open");
            }
        }
        Assert.That(greatestRetraction, Is.GreaterThan(0.09f));
        Assert.That(operated, Is.True, "The firing hand must leave the trigger and operate the actual moving bolt.");
        Assert.That(player.State.Weapon.Rounds, Is.EqualTo(4), "Visual cycling must not add ammunition.");
        Assert.That(player.State.Weapon.RequestReload(), Is.EqualTo(WeaponResult.Accepted));
        float duration = player.State.Weapon.ReloadDuration;
        Camera reloadView = Camera.main.transform.Find("First person viewmodel camera").GetComponent<Camera>();
        Transform clip = arms.Rifle.Find("Visible rifle loading clip");
        for (int step = 0; step < 56; step++)
        {
            player.State.Weapon.Tick(duration * 0.01f);
            world.AimRifle(false);
            RecordWrists("partial reload " + (step + 1));
            Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f),
                $"The operating wrist must remain reachable through loading phase {step + 1}%.");
            Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
            if (step == 29) AssertClipStartsBelowView(clip, reloadView);
        }
        player.StepVisuals(0);
        foreach (Renderer renderer in player.RefinedVisual.GetComponentsInChildren<Renderer>(true))
            Assert.That(renderer.enabled, Is.False,
                "Initially inactive loading accessories must not leak the hidden third-person body into first-person play.");
        Assert.That(action.LoadingClipVisible, Is.True);
        Assert.That(action.BoltRetraction, Is.GreaterThan(0.09f));
        Vector3 thumbContact = reloadView.WorldToViewportPoint(action.LoadingThumbTarget);
        Assert.That(thumbContact.x, Is.InRange(0.40f, 0.74f));
        Assert.That(thumbContact.y, Is.InRange(0.20f, 0.65f));
        Vector3 muzzleScreen = reloadView.WorldToViewportPoint(world.PlayerMuzzle);
        Assert.That((thumbContact.x - muzzleScreen.x) * reloadView.aspect, Is.GreaterThan(0.29f),
            "The diagonal reload pose should open the composition horizontally between the muzzle and thumb.");
        Vector3 towardCamera = (reloadView.transform.position - action.LoadingThumbTarget).normalized;
        Assert.That(Vector3.Dot(towardCamera, arms.Rifle.up), Is.GreaterThan(0.34f),
            "The overlay camera should see down into the receiver during the press, not only its side.");
        Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f));
        Assert.That(Vector3.Distance(arms.Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position,
            action.OperatingPalm), Is.LessThan(0.02f), "The actual loading fingers must contact the clip, not only a proxy wrist.");
        Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
        yield return null;
        PrototypeSmokeTests.SaveRifleView("reused-first-person-loading");
        world.SetPause(true);
        float remaining = player.State.Weapon.ReloadRemaining;
        Vector3 pausedHand = arms.RightHand.position;
        yield return new WaitForSecondsRealtime(0.08f);
        Assert.That(player.State.Weapon.ReloadRemaining, Is.EqualTo(remaining));
        Assert.That(Vector3.Distance(arms.RightHand.position, pausedHand), Is.LessThan(0.001f));
        world.SetPause(false);
        player.State.Weapon.Tick(remaining);
        world.AimRifle(false);
        Assert.That(action.LoadingClipVisible, Is.False);
        Assert.That(action.BoltRetraction, Is.EqualTo(0).Within(0.001f));
        Assert.That(player.State.Weapon.Rounds, Is.EqualTo(5));

        for (int shot = 0; shot < WeaponState.Capacity; shot++)
        {
            Assert.That(player.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
            player.State.Weapon.Tick(WeaponState.CycleDuration);
        }
        Assert.That(player.State.Weapon.IsReloading, Is.True, "An empty rifle already queues its existing automatic reload.");
        duration = player.State.Weapon.ReloadDuration;
        Transform loadingKnuckle = arms.Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        Vector3 lastKnuckle = default;
        for (int step = 1; step <= 38; step++)
        {
            player.State.Weapon.Tick(duration * 0.01f);
            world.AimRifle(false);
            Vector3 knuckle = arms.Rifle.InverseTransformPoint(loadingKnuckle.position);
            if (step > 1)
                Assert.That(Vector3.Distance(knuckle, lastKnuckle), Is.LessThan(0.08f),
                    $"The hand must not jump between the bolt, receiver and clip (reload {step}%).");
            if (step >= 24)
            {
                Vector3 grip = reloadView.WorldToViewportPoint(loadingKnuckle.position);
                Assert.That(grip.z, Is.GreaterThan(reloadView.nearClipPlane));
                Assert.That(grip.x, Is.InRange(0.05f, 0.95f), $"Grip left the picture at {step}%.");
                Assert.That(grip.y, Is.InRange(0.06f, 0.94f), $"Grip left the picture at {step}%.");
            }
            if (step == 30) AssertClipStartsBelowView(clip, reloadView);
            if (step == 22)
            {
                Assert.That(action.LoadingClipVisible, Is.False);
                PrototypeSmokeTests.SaveRifleView("reused-first-person-before-clip");
                Assert.That(knuckle.y, Is.GreaterThan(0.08f),
                    $"The hand must clear the receiver before the clip comes into view (knuckle {knuckle:F3}).");
                Assert.That(knuckle.z, Is.GreaterThan(-0.08f),
                    "Before revealing the clip, the actual hand should sweep above and forward of the bolt.");
            }
            lastKnuckle = knuckle;
        }
        Assert.That(action.LoadingClipVisible, Is.True);
        Assert.That(Quaternion.Angle(Quaternion.identity, clip.localRotation), Is.GreaterThan(16),
            "The cartridge stack should be presented separately from the receiver.");
        Vector3 presentedClip = clip.localPosition;
        player.State.Weapon.Tick(duration * 0.11f);
        world.AimRifle(false);
        RecordWrists("full clip");
        Assert.That(Quaternion.Angle(Quaternion.identity, clip.localRotation), Is.LessThan(1));
        Assert.That(Vector3.Distance(presentedClip, clip.localPosition), Is.GreaterThan(0.055f));
        int rounds = 0;
        float previousHeight = float.NegativeInfinity;
        foreach (Transform round in clip)
        {
            if (!round.name.StartsWith("Rifle cartridge ")) continue;
            Assert.That(round.gameObject.activeInHierarchy, Is.True);
            Vector3 seat = arms.Rifle.InverseTransformPoint(round.position);
            Assert.That(seat.y, Is.GreaterThan(previousHeight));
            Assert.That(seat.x, Is.EqualTo(0).Within(0.001f));
            previousHeight = seat.y;
            var bounds = new Bounds();
            bool firstVertex = true;
            foreach (MeshFilter filter in round.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = arms.Rifle.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    if (firstVertex) { bounds = new Bounds(point, Vector3.zero); firstVertex = false; }
                    else bounds.Encapsulate(point);
                }
            Assert.That(firstVertex, Is.False);
            Assert.That(bounds.size.z, Is.GreaterThan(0.08f),
                "Actual cartridge geometry must point along the bore, not hang vertically below the hand.");
            Assert.That(bounds.size.y, Is.LessThan(0.013f));
            rounds++;
        }
        Assert.That(rounds, Is.EqualTo(WeaponState.Capacity));
        Assert.That(player.State.Weapon.Rounds, Is.Zero, "A visible clip cannot award ammunition before reload completes.");
        yield return null;
        PrototypeSmokeTests.SaveRifleView("reused-first-person-full-clip");
        Transform topCartridge = clip.Find("Rifle cartridge 5");
        float fullClipHeight = topCartridge.localPosition.y;
        player.State.Weapon.Tick(duration * 0.045f);
        world.AimRifle(false);
        Assert.That(topCartridge.localPosition.y, Is.EqualTo(fullClipHeight).Within(0.001f),
            "The seated cartridges should stay visible for a beat before the thumb pushes them down.");
        player.State.Weapon.Tick(duration * 0.115f);
        world.AimRifle(false);
        RecordWrists("thumb press");
        Assert.That(topCartridge.localPosition.y, Is.LessThan(fullClipHeight - 0.04f));
        Assert.That(player.State.Weapon.Rounds, Is.Zero);
        Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f));
        yield return null;
        PrototypeSmokeTests.SaveRifleView("reused-first-person-full-press");
        Vector3 pressKnuckle = arms.Rifle.InverseTransformPoint(loadingKnuckle.position);
        Assert.That(pressKnuckle.x, Is.LessThan(0.022f),
            "The pressing hand should move over the cartridge stack rather than stay out to its side.");
        Vector3 indexRoot = arms.Animator.GetBoneTransform(HumanBodyBones.RightIndexProximal).position;
        Vector3 littleRoot = arms.Animator.GetBoneTransform(HumanBodyBones.RightLittleProximal).position;
        Vector3 pressNormal = Vector3.Cross(indexRoot - arms.RightHand.position,
            littleRoot - arms.RightHand.position).normalized;
        Assert.That(Mathf.Abs(Vector3.Dot(pressNormal, arms.Rifle.up)), Is.GreaterThan(0.55f),
            "The palm should turn toward the receiver while the skinned thumb presses the round.");
        SkinnedMeshRenderer handSkin = null;
        foreach (SkinnedMeshRenderer skin in arms.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (skin.name == "Articulated hands") handSkin = skin;
        Assert.That(handSkin, Is.Not.Null);
        Transform thumb = arms.Animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
        int thumbBone = Array.IndexOf(handSkin.bones, thumb);
        Assert.That(thumbBone, Is.GreaterThanOrEqualTo(0));
        var posedHand = new Mesh();
        try
        {
            handSkin.BakeMesh(posedHand);
            Vector3[] vertices = posedHand.vertices;
            BoneWeight[] weights = handSkin.sharedMesh.boneWeights;
            float padGap = float.PositiveInfinity;
            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight w = weights[i];
                if (!(w.boneIndex0 == thumbBone && w.weight0 > 0.25f ||
                    w.boneIndex1 == thumbBone && w.weight1 > 0.25f ||
                    w.boneIndex2 == thumbBone && w.weight2 > 0.25f ||
                    w.boneIndex3 == thumbBone && w.weight3 > 0.25f)) continue;
                padGap = Mathf.Min(padGap, Vector3.Distance(handSkin.transform.TransformPoint(vertices[i]),
                    action.LoadingThumbTarget));
            }
            Assert.That(padGap, Is.LessThan(0.015f),
                "The actual skinned thumb must press the cartridge, not leave a floating circle above it.");
        }
        finally { UnityEngine.Object.Destroy(posedHand); }
        Transform reloadBolt = arms.Rifle.Find("Moving service rifle bolt");
        MeshFilter clipBody = clip.Find("Batched Loading clip spring steel")?.GetComponent<MeshFilter>();
        Assert.That(clipBody, Is.Not.Null);
        Bounds clipBounds = clipBody.sharedMesh.bounds;
        Vector3 size = clipBounds.extents;
        float ClipScreenTop()
        {
            float top = float.NegativeInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = clipBody.transform.TransformPoint(clipBounds.center + new Vector3(
                    (corner & 1) == 0 ? -size.x : size.x,
                    (corner & 2) == 0 ? -size.y : size.y,
                    (corner & 4) == 0 ? -size.z : size.z));
                Vector3 screenPoint = reloadView.WorldToViewportPoint(point);
                Assert.That(screenPoint.z, Is.GreaterThan(reloadView.nearClipPlane));
                top = Mathf.Max(top, screenPoint.y);
            }
            return top;
        }
        float seatedClipTop = ClipScreenTop();
        float pressedKnuckleHeight = reloadView.WorldToViewportPoint(loadingKnuckle.position).y;
        Assert.That(duration, Is.EqualTo(3.8f).Within(0.001f));
        for (int step = 1; step <= 20; step++)
        {
            player.State.Weapon.Tick(player.State.Weapon.ReloadDuration * 0.01f);
            world.AimRifle(false);
            RecordWrists("extraction " + step);
            Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.02f));
            Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
            Assert.That(player.State.Weapon.Rounds, Is.Zero);
            if (step <= 10)
                Assert.That(ClipScreenTop(), Is.LessThan(seatedClipTop + 0.02f),
                    $"The empty clip must not rise back into view during the low withdrawal (step {step}).");
            if (step == 8)
            {
                float knuckleHeight = reloadView.WorldToViewportPoint(loadingKnuckle.position).y;
                Assert.That(ClipScreenTop(), Is.LessThan(knuckleHeight - 0.045f),
                    "The clip should tuck below the hand before the fingers open, not linger against the palm.");
            }
            if (step == 9)
            {
                Assert.That(action.LoadingClipVisible, Is.True);
                Assert.That(clip.localPosition.x, Is.GreaterThan(0.08f),
                    "The emptied clip must leave promptly after the thumb press.");
                Assert.That(ClipScreenTop(), Is.LessThan(seatedClipTop - 0.06f));
                Assert.That(reloadView.WorldToViewportPoint(loadingKnuckle.position).y,
                    Is.LessThan(pressedKnuckleHeight - 0.03f),
                    "The actual hand should follow the clip down before reaching for the bolt.");
                Assert.That(topCartridge.gameObject.activeSelf, Is.False);
                Assert.That(action.BoltRetraction, Is.GreaterThan(0.095f));
                yield return null;
                PrototypeSmokeTests.SaveRifleView("reused-first-person-clip-withdraw");
            }
            if (step >= 11 && step <= 16)
            {
                Assert.That(action.LoadingClipVisible, Is.True,
                    "The emptied clip should travel out of view instead of disappearing against the fingers.");
                Assert.That(ClipScreenTop(), Is.LessThan(0),
                    $"The emptied clip must clear the bottom edge even on a wide screen and stay out (step {step}).");
            }
            if (step == 17)
            {
                Assert.That(action.LoadingClipVisible, Is.False);
                Vector3 travel = arms.Rifle.InverseTransformPoint(loadingKnuckle.position) - reloadBolt.localPosition;
                Assert.That(travel.y, Is.GreaterThan(0.10f));
                Assert.That(travel.z, Is.GreaterThan(0.083f),
                    "The visible hand should pass over the receiver after it lets go of the clip.");
            }
        }
        Assert.That(action.LoadingClipVisible, Is.False);
        SphereCollider knob = reloadBolt.Find("Bolt knob").GetComponent<SphereCollider>();
        Transform[] indexJoints =
        {
            arms.Animator.GetBoneTransform(HumanBodyBones.RightIndexProximal),
            arms.Animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate),
            arms.Animator.GetBoneTransform(HumanBodyBones.RightIndexDistal)
        };
        float greatestIndexStep = 0;
        float returnDuration = player.State.Weapon.ReloadRemaining;
        int returnFrames = Mathf.CeilToInt(returnDuration * 30);
        float returnStep = returnDuration / returnFrames;
        for (int step = 0; step < returnFrames; step++)
        {
            var previous = new Quaternion[indexJoints.Length];
            for (int joint = 0; joint < indexJoints.Length; joint++) previous[joint] = indexJoints[joint].localRotation;
            Quaternion previousRifleRotation = arms.Rifle.localRotation;
            Vector3 previousRiflePosition = arms.Rifle.localPosition;
            player.State.Weapon.Tick(step == returnFrames - 1 ? player.State.Weapon.ReloadRemaining : returnStep);
            world.AimRifle(false);
            RecordWrists("return to grip " + step);
            if (action.ReloadProgress >= 0.88f && action.ReloadProgress <= 0.90f)
                AssertReloadPalmClearsKnob(handSkin, arms.RightHand, knob);
            Assert.That(Quaternion.Angle(previousRifleRotation, arms.Rifle.localRotation), Is.LessThan(8),
                "Completing a reload must not teleport the rifle back to the ready orientation.");
            Assert.That(Vector3.Distance(previousRiflePosition, arms.Rifle.localPosition), Is.LessThan(0.025f),
                "The actual rifle and muzzle must return continuously with the hands.");
            for (int joint = 0; joint < indexJoints.Length; joint++)
            {
                float change = Quaternion.Angle(previous[joint], indexJoints[joint].localRotation);
                greatestIndexStep = Mathf.Max(greatestIndexStep, change);
                if (Environment.GetEnvironmentVariable("SHANHE_FIRST_PERSON_METRICS") == "1")
                    Debug.Log($"FIRST PERSON FINGER RETURN SAMPLE: step {step}, joint {joint}, " +
                        $"reload {action.ReloadProgress:F4}, hand weight {action.HandWeight:F4}, delta {change:F2}deg.");
                Assert.That(change, Is.LessThan(25),
                    $"The trigger finger must return smoothly, not snap between operating and gripping at step {step}, joint {joint}.");
            }
        }
        Debug.Log($"FIRST PERSON FINGER RETURN: {greatestIndexStep:F2}deg maximum per {returnStep:F4} simulation seconds.");
        player.State.Weapon.Tick(player.State.Weapon.ReloadRemaining);
        world.AimRifle(false);
        Assert.That(action.LoadingClipVisible, Is.False);
        Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
        bool captureReload = Environment.GetEnvironmentVariable("SHANHE_CAPTURE_HAND_SEQUENCE") == "1";
        if (captureReload)
            Assert.That(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"), Is.Not.Null.And.Not.Empty);
        for (int shot = 0; shot < WeaponState.Capacity; shot++)
        {
            Assert.That(player.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
            player.State.Weapon.Tick(WeaponState.CycleDuration);
        }
        float loadingDuration = player.State.Weapon.ReloadDuration;
        // The coarser non-capture step crosses both the lock cue and reload completion.
        int frameCount = captureReload ? Mathf.CeilToInt(loadingDuration * 30) : 10;
        var cues = new List<(float time, AudioClip clip, float gain)>();
        float cueTime = 0;
        void RecordCue(AudioClip sound, float gain) => cues.Add((cueTime, sound, gain));
        world.Feedback.ResetControl();
        world.Feedback.FirstPersonRifleCue += RecordCue;
        for (int frame = 0; frame <= frameCount; frame++)
        {
            cueTime = frame * loadingDuration / frameCount;
            if (frame == frameCount) player.State.Weapon.Tick(player.State.Weapon.ReloadRemaining);
            world.Feedback.Observe(player, 0);
            if (captureReload)
            {
                world.AimRifle(false);
                RecordWrists("recorded reload " + frame);
                yield return null;
                PrototypeSmokeTests.SaveRifleView("hand-full-reload-" + frame.ToString("D4"));
            }
            if (frame < frameCount) player.State.Weapon.Tick(loadingDuration / frameCount);
        }
        world.Feedback.FirstPersonRifleCue -= RecordCue;
        Assert.That(cues.ConvertAll(cue => cue.clip.name),
            Is.EqualTo(new[] { "Bolt back", "Clip seat", "Clip press", "Clip out", "Bolt lock" }));
        foreach (var cue in cues)
        {
            var samples = new float[cue.clip.samples];
            Assert.That(cue.clip.GetData(samples, 0), Is.True);
            double energy = 0;
            float peak = 0;
            foreach (float sample in samples)
            {
                energy += sample * sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            Assert.That(peak * cue.gain, Is.InRange(0.025f, 0.18f), $"{cue.clip.name} should be audible without spiking.");
            double strongestRepeat = 0;
            for (int lag = Mathf.CeilToInt(cue.clip.frequency * 0.00055f);
                lag < cue.clip.frequency * 0.0034f; lag++)
            {
                double correlation = 0;
                for (int i = lag; i < samples.Length; i++) correlation += samples[i] * samples[i - lag];
                strongestRepeat = Math.Max(strongestRepeat, correlation / energy);
            }
            Assert.That(strongestRepeat, Is.LessThan(0.23),
                $"{cue.clip.name} should read as dry contact or friction, not a repeating pitched ring.");
        }
        Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
        if (captureReload)
        {
            SaveRifleAudio("hand-full-reload.wav", cues, loadingDuration + 1f / 30);
            Debug.Log($"HAND MOTION: {frameCount + 1} actual GPU frames over {loadingDuration:F4} simulation seconds.");
        }
        Debug.Log($"FIRST PERSON WRISTS: right {greatestRightWrist:F2}deg at {rightWristContext}; " +
            $"left {greatestLeftWrist:F2}deg at {leftWristContext}.");
        Assert.That(greatestRightWrist, Is.LessThan(55),
            "First-person wrist flexion must be natural throughout ready, bolt, pickup, pressing and extraction.");
        Assert.That(greatestLeftWrist, Is.LessThan(55), "The support wrist must not fold back through the forearm.");
    }

    [UnityTest]
    public IEnumerator StreetLoadingHandStaysOutsideTheCartridgeStack()
    {
        Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        world.enabled = false;
        world.SetPause(false);
        SoldierActor player = world.Controlled;
        Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(6, 0.12f, 4)), Is.True);
        player.transform.rotation = Quaternion.identity;
        world.AimRifle(false);
        NraRifleman arms = Camera.main.GetComponentInChildren<NraRifleman>();
        Transform clip = arms.Rifle.Find("Visible rifle loading clip");
        var skin = Array.Find(arms.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name == "Articulated hands");
        Assert.That(skin, Is.Not.Null);
        Transform[] bones = skin.bones;
        var rightSkin = new List<int>();
        BoneWeight[] weights = skin.sharedMesh.boneWeights;
        for (int i = 0; i < weights.Length; i++)
            if (bones[weights[i].boneIndex0].IsChildOf(arms.RightHand))
                rightSkin.Add(i);
        Assert.That(rightSkin.Count, Is.GreaterThan(0));
        var rounds = new List<(Transform round, Bounds bounds)>();
        foreach (Transform round in clip)
        {
            if (!round.name.StartsWith("Rifle cartridge ", StringComparison.Ordinal)) continue;
            bool first = true;
            Bounds bounds = default;
            foreach (MeshFilter filter in round.GetComponentsInChildren<MeshFilter>(true))
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = round.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            Assert.That(first, Is.False);
            rounds.Add((round, bounds));
        }
        Assert.That(rounds.Count, Is.EqualTo(WeaponState.Capacity));
        var posed = new Mesh();
        var vertices = new List<Vector3>(weights.Length);
        var penetrations = new List<string>();
        try
        {
            for (int missing = 1; missing <= WeaponState.Capacity; missing++)
            {
                for (int shot = 0; shot < missing; shot++)
                {
                    Assert.That(player.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
                    player.State.Weapon.Tick(WeaponState.CycleDuration);
                }
                if (!player.State.Weapon.IsReloading)
                    Assert.That(player.State.Weapon.RequestReload(), Is.EqualTo(WeaponResult.Accepted));
                const int frames = 240;
                float step = player.State.Weapon.ReloadRemaining / frames;
                float deepest = 0;
                string sample = "";
                int occupiedFrames = 0;
                float greatestTilt = 0;
                var roundTiltPeaks = new float[WeaponState.Capacity];
                var roundTiltPeakFrames = new int[WeaponState.Capacity];
                for (int frame = 0; frame < frames; frame++)
                {
                    world.AimRifle(false);
                    bool any = false;
                    Bounds volume = default;
                    for (int index = 0; index < rounds.Count; index++)
                    {
                        var (round, bounds) = rounds[index];
                        if (!round.gameObject.activeInHierarchy) continue;
                        Quaternion roundRotation = round.localRotation;
                        Vector3 extent = roundRotation * bounds.extents;
                        extent = new Vector3(Mathf.Abs(extent.x), Mathf.Abs(extent.y), Mathf.Abs(extent.z));
                        Vector3 center = round.localPosition + roundRotation * bounds.center;
                        var current = new Bounds(center, extent * 2);
                        if (any) volume.Encapsulate(current);
                        else { volume = current; any = true; }
                        float tilt = Quaternion.Angle(Quaternion.identity, roundRotation);
                        greatestTilt = Mathf.Max(greatestTilt, tilt);
                        if (tilt > roundTiltPeaks[index])
                        {
                            roundTiltPeaks[index] = tilt;
                            roundTiltPeakFrames[index] = frame;
                        }
                    }
                    if (any)
                    {
                        occupiedFrames++;
                        skin.BakeMesh(posed);
                        posed.GetVertices(vertices);
                        Matrix4x4 toClip = clip.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                        Vector3 lo = volume.min, hi = volume.max;
                        foreach (int index in rightSkin)
                        {
                            Vector3 p = toClip.MultiplyPoint3x4(vertices[index]);
                            float depth = Mathf.Min(Mathf.Min(p.x - lo.x, hi.x - p.x),
                                Mathf.Min(Mathf.Min(p.y - lo.y, hi.y - p.y), Mathf.Min(p.z - lo.z, hi.z - p.z)));
                            if (depth <= deepest) continue;
                            deepest = depth;
                            sample = $"frame {frame}/{frames}, {bones[weights[index].boneIndex0].name} at {p:F4}";
                        }
                    }
                    player.State.Weapon.Tick(step);
                }
                player.State.Weapon.Tick(player.State.Weapon.ReloadRemaining);
                Assert.That(occupiedFrames, Is.GreaterThan(frames / 6), "The sampled clip should actually present cartridges.");
                Assert.That(greatestTilt, Is.GreaterThan(6f),
                    "The visible rounds should tip slightly as the thumb presses them into the receiver.");
                if (missing == WeaponState.Capacity)
                {
                    Assert.That(roundTiltPeakFrames[WeaponState.Capacity - 1],
                        Is.LessThan(roundTiltPeakFrames[WeaponState.Capacity - 2]),
                        "The uppermost cartridge should tip before the next cartridge follows.");
                    Assert.That(roundTiltPeakFrames[WeaponState.Capacity - 2] -
                        roundTiltPeakFrames[WeaponState.Capacity - 1], Is.GreaterThan(1));
                }
                foreach (var (round, _) in rounds)
                    Assert.That(Quaternion.Angle(Quaternion.identity, round.localRotation), Is.LessThan(0.01f),
                        "Cartridges should return to their neutral pose after the reload.");
                if (deepest > 0.0015f) penetrations.Add($"{missing} rounds: {deepest:F4} into the stack ({sample})");
            }
        }
        finally { UnityEngine.Object.Destroy(posed); }
        Assert.That(penetrations, Is.Empty,
            "The rendered fingers must stay out of the continuous cartridge envelope, including gaps between rounds.");
    }

    private static void AssertClipStartsBelowView(Transform clip, Camera view)
    {
        Assert.That(clip.gameObject.activeInHierarchy, Is.True);
        float top = float.NegativeInfinity;
        foreach (MeshFilter filter in clip.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.GetComponent<Renderer>().enabled) continue;
            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 screenPoint = view.WorldToViewportPoint(filter.transform.TransformPoint(vertex));
                if (screenPoint.z > view.nearClipPlane) top = Mathf.Max(top, screenPoint.y);
            }
        }
        Assert.That(top, Is.GreaterThan(float.NegativeInfinity).And.LessThan(0),
            "The rendered clip must start below the viewport, not appear suddenly inside it.");
    }

    private static void AssertReloadPalmClearsKnob(SkinnedMeshRenderer skin, Transform hand, SphereCollider knob)
    {
        int palm = Array.IndexOf(skin.bones, hand);
        Assert.That(palm, Is.GreaterThanOrEqualTo(0));
        var posed = new Mesh();
        try
        {
            skin.BakeMesh(posed);
            Vector3[] vertices = posed.vertices;
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (weights[i].boneIndex0 != palm || weights[i].weight0 < 0.5f) continue;
                Vector3 point = knob.transform.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]));
                nearest = Mathf.Min(nearest, Vector3.Distance(point, knob.center));
            }
            Assert.That(nearest, Is.InRange(knob.radius * 0.95f, float.MaxValue),
                "The knob must not visibly intersect the palm as the hand reaches around it.");
        }
        finally { UnityEngine.Object.Destroy(posed); }
    }

    private static void SaveRifleAudio(string name, List<(float time, AudioClip clip, float gain)> cues, float duration)
    {
        string directory = Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH");
        if (string.IsNullOrEmpty(directory)) return;
        int rate = cues[0].clip.frequency;
        var mix = new float[Mathf.CeilToInt(rate * duration)];
        foreach (var cue in cues)
        {
            Assert.That(cue.clip.channels, Is.EqualTo(1));
            Assert.That(cue.clip.frequency, Is.EqualTo(rate));
            var samples = new float[cue.clip.samples];
            Assert.That(cue.clip.GetData(samples, 0), Is.True);
            int start = Mathf.RoundToInt(rate * cue.time);
            for (int i = 0; i < samples.Length && start + i < mix.Length; i++)
                mix[start + i] += samples[i] * cue.gain;
        }
        Directory.CreateDirectory(directory);
        using var stream = new BinaryWriter(File.Create(Path.Combine(directory, name)));
        void WriteTag(string tag) => stream.Write(System.Text.Encoding.ASCII.GetBytes(tag));
        WriteTag("RIFF");
        stream.Write(36 + mix.Length * 2);
        WriteTag("WAVEfmt ");
        stream.Write(16);
        stream.Write((short)1);
        stream.Write((short)1);
        stream.Write(rate);
        stream.Write(rate * 2);
        stream.Write((short)2);
        stream.Write((short)16);
        WriteTag("data");
        stream.Write(mix.Length * 2);
        foreach (float sample in mix)
            stream.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1, 1) * short.MaxValue));
    }

    [UnityTest]
    public IEnumerator F1ReturnsFromPausedPlayDyingAndCasualtyWithoutLeavingTheMenuLocked()
    {
        Keyboard previous = Keyboard.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            // Let virtual input reach a batch editor's unfocused player loop; restore routing below.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            foreach (float casualtyTime in new[] { -1f, 0.2f, SoldierState.LastStandDuration + 0.7f })
            {
                Assert.That(launcher.Open(ReviewMode.Defense), Is.True);
                yield return WaitForLoad();
                PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
                Assert.That(world.Actors.Count, Is.EqualTo(3), "A new preparation must not retain actors from the old scene.");
                Assert.That(world.Controlled.State.Health, Is.EqualTo(100));
                Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(5));
                Transform fallen = null;
                Transform droppedRifle = null;
                if (casualtyTime >= 0)
                {
                    SoldierActor casualty = world.Controlled;
                    casualty.State.TakeDamage(100);
                    world.StepSimulation(casualtyTime);
                    Assert.That(world.Simulation.IsCasualtyActive, Is.True);
                    Assert.That(world.Controlled.State.IsDying,
                        Is.EqualTo(casualtyTime < SoldierState.LastStandDuration));
                    if (casualtyTime >= SoldierState.LastStandDuration)
                    {
                        fallen = casualty.transform.Find("Fallen soldier");
                        droppedRifle = casualty.transform.Find("Dropped rifle");
                        Assert.That(fallen, Is.Not.Null);
                        Assert.That(droppedRifle, Is.Not.Null);
                        Assert.That(casualty.HasFallenVisual, Is.True);
                    }
                }
                world.SetPause(true);
                InputSystem.EnableDevice(keyboard);
                Assert.That(keyboard.enabled, Is.True);
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F1));
                for (int frame = 0; frame < 10 && !launcher.InMenu; frame++) yield return null;
                yield return WaitForLoad();
                Assert.That(launcher.InMenu, Is.True, $"F1 must return from paused play; casualtyTime={casualtyTime}.");
                Assert.That(UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>(), Is.Null);
                Assert.That(world == null, Is.True, "Menu navigation must destroy the old world, not just hide it.");
                Assert.That(fallen == null, Is.True, "The old fallen body cannot survive in the persistent menu.");
                Assert.That(droppedRifle == null, Is.True, "The detached dropped rifle cannot leak across scene loads.");
                Assert.That(UnityEngine.Object.FindObjectsByType<SoldierActor>(FindObjectsSortMode.None).Length, Is.Zero);
                Assert.That(Time.timeScale, Is.EqualTo(1));
                Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
                AssertOneCameraAndListener();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            Assert.That(launcher.Open(ReviewMode.Sandbox), Is.True);
            yield return WaitForLoad();
            PrototypeBootstrap fresh = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            Assert.That(fresh.Actors.Count, Is.EqualTo(6));
            Assert.That(fresh.Mission, Is.Null);
            foreach (SoldierActor actor in fresh.Actors)
            {
                Assert.That(actor.State.Health, Is.EqualTo(100));
                Assert.That(actor.State.Weapon.Rounds, Is.EqualTo(5));
                Assert.That(actor.HasFallenVisual, Is.False);
            }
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
    public IEnumerator InvalidEntryCannotStartANavigation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => launcher.Open((ReviewMode)100));
        Assert.That(launcher.IsLoading, Is.False);
        Assert.That(launcher.InMenu, Is.True);
        yield return null;
    }

    [Test]
    public void SensitivitySurvivesRestartAndAtomicReplacement()
    {
        string directory = Path.Combine(Path.GetTempPath(), "shanhe-controls-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "controls.json");
        try
        {
            var store = new ControlSettingsStore(path);
            Assert.That(store.Error, Is.Null);
            Assert.That(store.Apply(new LookPreferences(300, 25)), Is.True, store.Error);
            var restarted = new ControlSettingsStore(path);
            Assert.That(restarted.Current.LookPercent, Is.EqualTo(300));
            Assert.That(restarted.Current.AimPercent, Is.EqualTo(25));
            Assert.That(restarted.Apply(new LookPreferences(25, 300)), Is.True, restarted.Error);
            var replaced = new ControlSettingsStore(path);
            Assert.That(replaced.Current.LookPercent, Is.EqualTo(25));
            Assert.That(replaced.Current.AimPercent, Is.EqualTo(300));
            Assert.That(Directory.GetFiles(directory).Length, Is.EqualTo(1), "No incomplete save should remain.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    [Test]
    public void InvalidSettingsReportTheProblemWithoutOverwritingTheSource()
    {
        string path = Path.Combine(Path.GetTempPath(), "shanhe-invalid-controls-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            foreach (string invalid in new[] { "not json", "{}", "{\"Version\":2,\"LookPercent\":100,\"AimPercent\":100}",
                "{\"Version\":1,\"LookPercent\":301,\"AimPercent\":100}" })
            {
                File.WriteAllText(path, invalid);
                var store = new ControlSettingsStore(path);
                Assert.That(store.Error, Is.Not.Null.And.Not.Empty);
                Assert.That(store.Current.LookPercent, Is.EqualTo(100));
                Assert.That(store.Current.AimPercent, Is.EqualTo(100));
                Assert.That(File.ReadAllText(path), Is.EqualTo(invalid));
            }
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Test]
    public void FailedSaveAppliesOnlyForThisRunAndPreservesTheLastGoodFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), "shanhe-locked-controls-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "controls.json");
        try
        {
            var store = new ControlSettingsStore(path);
            Assert.That(store.Apply(new LookPreferences(200, 40)), Is.True, store.Error);
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.That(store.Apply(new LookPreferences(300, 25)), Is.False);
                Assert.That(store.Error, Is.Not.Null.And.Not.Empty);
                Assert.That(store.Current.LookPercent, Is.EqualTo(300));
                Assert.That(store.Current.AimPercent, Is.EqualTo(25));
            }
            var restarted = new ControlSettingsStore(path);
            Assert.That(restarted.Current.LookPercent, Is.EqualTo(200));
            Assert.That(restarted.Current.AimPercent, Is.EqualTo(40));
            Assert.That(store.Apply(store.Current), Is.True, store.Error);
            Assert.That(store.Error, Is.Null, "A successful retry clears the previous failure.");
            Assert.That(new ControlSettingsStore(path).Current.LookPercent, Is.EqualTo(300));
            Assert.That(Directory.GetFiles(directory).Length, Is.EqualTo(1));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    [UnityTest]
    public IEnumerator EscapeClosesSensitivityBeforeResumingAndNavigationDiscardsItsPanel()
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
            launcher.OpenControls();
            Assert.That(launcher.ControlsOpen, Is.True);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.That(launcher.ControlsOpen, Is.False);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            launcher.OpenControls();
            launcher.Open(ReviewMode.Sandbox);
            Assert.That(launcher.ControlsOpen, Is.False);
            yield return WaitForLoad();
            PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            world.SetPause(true);
            world.Controlled.State.TakeDamage(40);
            launcher.OpenControls();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F2, Key.F5));
            yield return null;
            Assert.That(world.ShowcaseView, Is.False, "Settings must not pass shortcuts through to the paused game.");
            Assert.That(world.Controlled.State.Health, Is.EqualTo(60));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.That(launcher.ControlsOpen, Is.False);
            Assert.That(world.Simulation.Paused, Is.True, "Closing settings must not resume combat.");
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
    public IEnumerator UniformStudiesUseHumanoidHeadAndKeepInfantryHelmets()
    {
        Assert.That(launcher.Open(ReviewMode.Skirmish), Is.True);
        yield return WaitForLoad();
        PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world.IsReady, Is.True, world.FatalError);
        world.enabled = false;
        world.SetPause(true);
        Vector3 position = world.Actors[1].transform.position;
        foreach (SoldierActor actor in world.Actors) actor.gameObject.SetActive(false);
        Camera camera = Camera.main;
        Transform viewmodel = camera.transform.Find("First person viewmodel camera");
        if (viewmodel != null) viewmodel.gameObject.SetActive(false);
        bool capture = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"));
        const int studioLayer = 8;
        if (capture)
        {
            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                light.enabled = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f);
            camera.cullingMask = 1 << studioLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.63f, 0.63f, 0.63f);
            camera.orthographic = true;
            camera.orthographicSize = 1.01f;
        }
        string[] names = { "NraInfantryStudy", "NraOfficer", "OpposingInfantryStudy", "OpposingOfficer" };
        var rifleman = Resources.Load<GameObject>("Characters/NraRifleman");
        var gameplayHead = Array.Find(rifleman.GetComponentsInChildren<SkinnedMeshRenderer>(true),
            r => r.name == "Licensed human skin");
        Color? nraInfantryCloth = null;
        foreach (string name in names)
        {
            GameObject prefab = Resources.Load<GameObject>("Characters/" + name);
            Assert.That(prefab, Is.Not.Null, name);
            GameObject model = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
            Animator animator = model.GetComponent<Animator>();
            Assert.That(animator.isHuman, Is.True, name);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (name.StartsWith("Nra", StringComparison.Ordinal))
            {
                var portrait = (SkinnedMeshRenderer)Array.Find(renderers, r => r.name == "Licensed human skin");
                Assert.That(portrait.sharedMaterial.GetTexture("_BaseMap"),
                    Is.Not.SameAs(gameplayHead.sharedMaterial.GetTexture("_BaseMap")), name);
                Assert.That(portrait.sharedMaterial.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"),
                    Is.True, "Eyes, lips and cheeks need different smoothness");
                Assert.That(Array.Exists(renderers, r => r.name == "Neck skin under collar"), Is.False, name);
                int originalVertices = gameplayHead.sharedMesh.vertexCount;
                Assert.That(portrait.sharedMesh.vertexCount, Is.GreaterThan(originalVertices), name);
                Assert.That(portrait.sharedMesh.vertices.Skip(originalVertices)
                    .Min(v => model.transform.InverseTransformPoint(portrait.transform.TransformPoint(v)).y),
                    Is.LessThan(1.48f), "The continuous neck should reach below the folded collar");
            }
            bool officer = name.EndsWith("Officer");
            var cap = Array.Find(renderers, r => r.name == "Officer cloth cap") as SkinnedMeshRenderer;
            bool helmet = Array.Exists(renderers, r => r.name == "M1935 helmet shell" ||
                r.name == "Type 90 inspired helmet");
            Assert.That(cap != null, Is.EqualTo(officer), name);
            Assert.That(helmet, Is.Not.EqualTo(officer), name);
            var tunic = Array.Find(renderers, r => r.name == (officer ? "Officer tailored tunic" : "Infantry tunic and sleeves"));
            Assert.That(tunic, Is.Not.Null, name);
            Assert.That(tunic.sharedMaterial.GetTexture("_BaseMap").name, Is.EqualTo("Uniform study twill wear"), name);
            Color clothColor = tunic.sharedMaterial.GetColor("_BaseColor");
            if (name == "NraInfantryStudy")
            {
                Assert.That(clothColor.b, Is.GreaterThan(clothColor.g));
                nraInfantryCloth = clothColor;
                var helmetShell = Array.Find(renderers, r => r.name == "M1935 helmet shell") as SkinnedMeshRenderer;
                var helmetBadge = Array.Find(renderers, r => r.name == "Infantry helmet badge") as SkinnedMeshRenderer;
                Assert.That(helmetBadge, Is.Not.Null);
                AssertM35StudyProfile(helmetShell.sharedMesh, helmetBadge.sharedMesh);
                float helmetBadgeRatio = helmetBadge.sharedMesh.bounds.size.x * 0.94f / helmetShell.sharedMesh.bounds.size.x;
                Assert.That(helmetBadgeRatio, Is.InRange(0.17f, 0.20f), "Helmet badge size relative to shell");
                var insignia = (Texture2D)helmetBadge.sharedMaterial.GetTexture("_BaseMap");
                Assert.That(insignia.GetPixel(insignia.width / 2, insignia.height / 2).grayscale, Is.GreaterThan(0.9f),
                    "The white sun should be bright");
                var bottle = Array.Find(renderers, r => r.name == "Infantry canteen") as SkinnedMeshRenderer;
                var bottleCap = Array.Find(renderers, r => r.name == "Infantry canteen cap") as SkinnedMeshRenderer;
                AssertUniformPartFollows(bottle, animator.GetBoneTransform(HumanBodyBones.Spine));
                Assert.That(bottleCap, Is.Not.Null);
                Assert.That(bottle.sharedMesh.bounds.center.x, Is.GreaterThan(0.15f));
                Assert.That(bottle.sharedMesh.bounds.size.y, Is.GreaterThan(0.18f));
                Assert.That(bottle.sharedMaterial.GetColor("_BaseColor").grayscale,
                    Is.LessThan(Array.Find(renderers, r => r.name == "Infantry field bags").sharedMaterial.GetColor("_BaseColor").grayscale));
                var helmetPaint = (Texture2D)helmetShell.sharedMaterial.GetTexture("_BaseMap");
                Color[] paint = helmetPaint.GetPixels();
                Assert.That(paint.Max(c => c.grayscale) - paint.Min(c => c.grayscale), Is.GreaterThan(0.20f),
                    "The helmet paint should have visible light and dark wear");
            }
            else if (name == "NraOfficer")
            {
                Assert.That(clothColor, Is.EqualTo(nraInfantryCloth), "NRA officers and infantry share the cloth palette");
                Renderer trousers = Array.Find(renderers, r => r.name == "Officer trousers");
                Assert.That(cap.sharedMaterial, Is.SameAs(tunic.sharedMaterial));
                var capBadge = Array.Find(renderers, r => r.name == "Officer cap badge") as SkinnedMeshRenderer;
                Assert.That(capBadge, Is.Not.Null);
                float capBadgeRatio = capBadge.sharedMesh.bounds.size.x * 0.94f / cap.sharedMesh.bounds.size.x;
                Assert.That(capBadgeRatio, Is.InRange(0.18f, 0.21f), "Officer badge size relative to crown");
                var welts = Array.Find(renderers, r => r.name == "Officer cap welt seams") as SkinnedMeshRenderer;
                AssertUniformPartFollows(welts, animator.GetBoneTransform(HumanBodyBones.Head));
                float badgeY = capBadge.sharedMesh.bounds.center.y;
                Vector3[] seams = welts.sharedMesh.vertices;
                foreach (float side in new[] { -1f, 1f })
                    Assert.That(seams.Any(v => side * v.x > 0.028f && side * v.x < 0.055f &&
                        v.z > 0.10f && Mathf.Abs(v.y - badgeY) < 0.007f), Is.True,
                        "The cloth seam continues at badge height on both sides");
                Assert.That(trousers.sharedMaterial, Is.SameAs(tunic.sharedMaterial));
                Material visor = AssertUniformPolishedLeather(renderers, "Officer cap visor");
                Material strapLeather = Array.Find(renderers, r => r.name == "Officer cap leather band").sharedMaterial;
                Assert.That(visor, Is.Not.SameAs(strapLeather));
                Assert.That(visor.GetFloat("_Smoothness"), Is.GreaterThan(strapLeather.GetFloat("_Smoothness")));
                Assert.That(visor.GetFloat("_ClearCoatMask"), Is.GreaterThan(0.8f));
                Assert.That(visor.GetColor("_BaseColor").grayscale, Is.LessThan(0.08f));
                var visorMesh = (SkinnedMeshRenderer)Array.Find(renderers, r => r.name == "Officer cap visor");
                Vector3[] brim = visorMesh.sharedMesh.vertices;
                float centerLip = brim.Where(v => Mathf.Abs(v.x) < 0.008f && v.z > 0.172f).Min(v => v.y);
                Vector2[] brimUv = visorMesh.sharedMesh.uv;
                float sideLip = brim.Where((v, i) => Mathf.Abs(v.x) > 0.088f && brimUv[i].y >= 0.93f).Max(v => v.y);
                Assert.That(centerLip, Is.GreaterThan(1.705f), "The front edge should sit above the eyes");
                Assert.That(centerLip - sideLip, Is.GreaterThan(0.003f), "The visor arches down at the sides");
                Vector3[] crown = cap.sharedMesh.vertices;
                float crownFront = crown.Where(v => Mathf.Abs(v.x) < 0.01f && v.z > 0.08f).Max(v => v.y);
                float crownSide = crown.Where(v => Mathf.Abs(v.x) > 0.10f && Mathf.Abs(v.z - 0.004f) < 0.01f).Max(v => v.y);
                Assert.That(crownFront - crownSide, Is.GreaterThan(0.01f), "The crown curves down toward the sides");
                float rearCrown = crown.Where(v => Mathf.Abs(v.x) < 0.015f && v.z < -0.12f).Max(v => v.y);
                Assert.That(crownFront - rearCrown, Is.GreaterThan(0.025f), "The crown pitches down toward the back");
                var chestPatch = Array.Find(renderers, r => r.name == "Officer chest cloth patch") as SkinnedMeshRenderer;
                var pocketFlaps = Array.Find(renderers, r => r.name == "Officer four pocket flaps") as SkinnedMeshRenderer;
                var strap = Array.Find(renderers, r => r.name == "Officer shoulder strap") as SkinnedMeshRenderer;
                Assert.That(chestPatch, Is.Not.Null);
                float left = Mathf.Sign(model.transform.InverseTransformPoint(
                    animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position).x);
                Bounds patch = chestPatch.sharedMesh.bounds;
                float pocketTop = pocketFlaps.sharedMesh.vertices.Where(v => v.x * left > 0).Max(v => v.y);
                Assert.That(patch.center.x * left, Is.GreaterThan(0.08f), "Insignia belongs on the wearer's left chest");
                Assert.That(patch.min.y - pocketTop, Is.InRange(0.006f, 0.015f), "Just above the left pocket flap");
                Assert.That(patch.size.x, Is.EqualTo(patch.size.y).Within(0.001f), "Square cloth backing");
                Assert.That(strap.sharedMesh.vertices.Any(v => v.z > 0 && v.x >= patch.min.x && v.x <= patch.max.x &&
                    v.y >= patch.min.y && v.y <= patch.max.y), Is.False, "The shoulder strap must not hide the insignia");
            }
            string role = officer ? "Officer" : "Infantry";
            if (name.StartsWith("Nra"))
            {
                var trousers = Array.Find(renderers, r => r.name == role + " trousers") as SkinnedMeshRenderer;
                AssertNraThighProfile(trousers, animator);
                var sleeve = Array.Find(renderers, r => r.name == role + " sleeve patch") as SkinnedMeshRenderer;
                AssertUniformPartFollows(sleeve, animator.GetBoneTransform(HumanBodyBones.LeftUpperArm));
                var thread = sleeve.sharedMaterial.GetTexture("_BaseMap") as Texture2D;
                Assert.That(thread.width, Is.LessThan(thread.height), "Sleeve insignia is on a portrait cloth patch");
                Assert.That(thread.GetPixel(thread.width / 2, thread.height / 9).a, Is.EqualTo(1f),
                    "The cloth must extend below the sun motif");
                Assert.That(thread.GetPixel(0, 0).a, Is.Zero, "The corners of the patch are rounded");
            }
            AssertUniformPartFollows(Array.Find(renderers, r => r.name == role + " folded collar") as SkinnedMeshRenderer,
                animator.GetBoneTransform(HumanBodyBones.UpperChest));
            Assert.That(Array.Exists(renderers, r => r.name == role + " collar embroidery"), Is.True, name);
            string beltName = officer ? "Officer waist belt" : "Infantry waist belt";
            string bootName = officer ? "Officer tall boot shafts" : "Infantry short boots";
            Material beltLeather = AssertUniformPolishedLeather(renderers, beltName);
            Material bootLeather = AssertUniformPolishedLeather(renderers, bootName);
            Assert.That(bootLeather.GetFloat("_ClearCoatMask"),
                officer ? Is.GreaterThan(beltLeather.GetFloat("_ClearCoatMask"))
                    : Is.LessThan(beltLeather.GetFloat("_ClearCoatMask")), name);
            var pack = Array.Find(renderers, r => r.name == "Infantry field pack") as SkinnedMeshRenderer;
            Assert.That(pack != null, Is.Not.EqualTo(officer), name);
            if (officer)
            {
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Assert.That(Array.Find(renderers, r => r.name == "Articulated hands").sharedMaterial.name,
                    Does.Contain("white gloves"), name);
                Assert.That(Array.Exists(renderers, r => r.name == "Leather cartridge pouches" ||
                    r.name == "Cloth leg wraps"), Is.False, name);
                AssertUniformPartFollows(cap, head);
                AssertUniformPartFollows(Array.Find(renderers, r => r.name == "Officer cap visor") as SkinnedMeshRenderer, head);
                AssertUniformPartFollows(Array.Find(renderers, r => r.name == "Officer tall boot shafts") as SkinnedMeshRenderer,
                    animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg));
            }
            else
            {
                Assert.That(AssertUniformPolishedLeather(renderers, "Leather cartridge pouches"), Is.Not.SameAs(beltLeather));
                var helmetPart = Array.Find(renderers, r => r.name == "M1935 helmet shell" ||
                    r.name == "Type 90 inspired helmet") as SkinnedMeshRenderer;
                AssertUniformPartFollows(helmetPart, animator.GetBoneTransform(HumanBodyBones.Head));
                AssertUniformPartFollows(Array.Find(renderers, r => r.name == "Infantry field bags") as SkinnedMeshRenderer,
                    animator.GetBoneTransform(HumanBodyBones.Spine));
                AssertUniformPartFollows(pack, animator.GetBoneTransform(HumanBodyBones.Chest));
                var puttees = Array.Find(renderers, r => r.name == "Infantry wrapped puttees") as SkinnedMeshRenderer;
                AssertUniformPartFollows(puttees, animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg));
                AssertWrappedCalfProfile(puttees, name);
                AssertUniformPartFollows(Array.Find(renderers, r => r.name == "Infantry short boots") as SkinnedMeshRenderer,
                    animator.GetBoneTransform(HumanBodyBones.LeftFoot));
            }
            yield return null;
            if (capture)
            {
                foreach (Renderer renderer in renderers) renderer.gameObject.layer = studioLayer;
                var key = new GameObject("Uniform review key").AddComponent<Light>();
                key.type = LightType.Directional;
                key.intensity = 1.05f;
                key.cullingMask = camera.cullingMask;
                var fill = new GameObject("Uniform review fill").AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.intensity = 0.48f;
                fill.cullingMask = camera.cullingMask;
                Vector3 focus = position + Vector3.up * 0.94f;
                foreach (int side in new[] { 0, 1, 2 })
                {
                    Quaternion heading = Quaternion.Euler(0, side * 90, 0);
                    Vector3 offset = heading * Vector3.forward * 3.2f;
                    camera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
                    key.transform.rotation = heading * Quaternion.Euler(33, 155, 0);
                    fill.transform.rotation = heading * Quaternion.Euler(10, -137, 0);
                    PrototypeSmokeTests.SaveRifleView("uniform-" + name +
                        (side == 0 ? "-front" : side == 1 ? "-side" : "-back"));
                }
                camera.orthographicSize = 0.48f;
                Vector3 detailFocus = position + Vector3.up * 1.17f;
                camera.transform.SetPositionAndRotation(detailFocus + Vector3.forward * 3.2f,
                    Quaternion.LookRotation(Vector3.back));
                key.transform.rotation = Quaternion.Euler(33, 155, 0);
                fill.transform.rotation = Quaternion.Euler(10, -137, 0);
                PrototypeSmokeTests.SaveRifleView("uniform-" + name + "-detail");
                camera.orthographicSize = 0.18f;
                Vector3 collarFocus = position + Vector3.up * 1.50f;
                foreach (int angle in new[] { 0, 30 })
                {
                    Vector3 offset = Quaternion.Euler(0, angle, 0) * Vector3.forward * 3.2f;
                    camera.transform.SetPositionAndRotation(collarFocus + offset, Quaternion.LookRotation(-offset));
                    PrototypeSmokeTests.SaveRifleView("uniform-" + name + (angle == 0 ? "-collar" : "-collar-angle"));
                }
                if (name == "NraInfantryStudy" || name == "NraOfficer")
                {
                    void Detail(string view, int angle, Vector3 target, float size)
                    {
                        Quaternion heading = Quaternion.Euler(0, angle, 0);
                        Vector3 offset = heading * Vector3.forward * 3.2f;
                        camera.orthographicSize = size;
                        camera.transform.SetPositionAndRotation(target + offset, Quaternion.LookRotation(-offset));
                        key.transform.rotation = heading * Quaternion.Euler(33, 155, 0);
                        fill.transform.rotation = heading * Quaternion.Euler(10, -137, 0);
                        PrototypeSmokeTests.SaveRifleView("uniform-" + name + "-" + view);
                    }
                    Vector3 headFocus = position + Vector3.up * 1.71f;
                    Detail("upper-front", 0, position + Vector3.up * 1.48f, 0.39f);
                    Detail("head-front", 0, headFocus, 0.195f);
                    Detail("head-quarter", 35, headFocus, 0.195f);
                    Detail("head-side", 90, headFocus, 0.195f);
                    Detail("head-rear", 145, headFocus, 0.195f);
                    Detail("head-back", 180, headFocus, 0.195f);
                    Transform upperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    Transform lowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    Vector3 armFocus = Vector3.Lerp(upperArm.position, lowerArm.position, 0.33f);
                    Detail("sleeve", -65, armFocus, 0.18f);
                }
                camera.orthographicSize = 1.01f;
                UnityEngine.Object.Destroy(key.gameObject);
                UnityEngine.Object.Destroy(fill.gameObject);
            }
            UnityEngine.Object.Destroy(model);
            yield return null;
        }
    }

    private static void AssertNraThighProfile(SkinnedMeshRenderer trousers, Animator animator)
    {
        Assert.That(trousers, Is.Not.Null);
        Vector3[] vertices = trousers.sharedMesh.vertices;
        foreach (HumanBodyBones joint in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg })
        {
            Transform thigh = animator.GetBoneTransform(joint);
            Transform knee = animator.GetBoneTransform(joint == HumanBodyBones.LeftUpperLeg ?
                HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Vector3 hipPoint = trousers.transform.InverseTransformPoint(thigh.position);
            float kneeY = trousers.transform.InverseTransformPoint(knee.position).y;
            float side = Mathf.Sign(hipPoint.x);
            Vector3[] Section(float along)
            {
                float y = Mathf.Lerp(hipPoint.y + 0.08f, kneeY, along);
                return vertices.Where(v => v.x * side > 0 && Mathf.Abs(v.y - y) < 0.009f).ToArray();
            }
            float Width(Vector3[] section) => section.Max(v => v.x) - section.Min(v => v.x);
            Vector3[] thighSection = Section(0.72f);
            Vector3[] nearKnee = Section(0.96f);
            Assert.That(thighSection, Is.Not.Empty, joint.ToString());
            Assert.That(nearKnee, Is.Not.Empty, joint.ToString());
            Assert.That(Width(thighSection), Is.InRange(0.135f, 0.191f), trousers.name);
            Assert.That(thighSection.Max(v => v.z) - thighSection.Min(v => v.z), Is.InRange(0.155f, 0.204f), trousers.name);
            Assert.That(Width(nearKnee), Is.LessThan(Width(thighSection)), trousers.name + " should taper into the knee");
            AssertUniformPartFollows(trousers, thigh);
        }
    }

    private static void AssertM35StudyProfile(Mesh shell, Mesh badge)
    {
        Vector3[] vertices = shell.vertices;
        Bounds bounds = shell.bounds;
        Assert.That(bounds.size.x, Is.GreaterThan(0.24f), "The helmet has room around the head");
        float LowestAt(float depth) => vertices.Where(v => Mathf.Abs(v.x) < 0.016f &&
            Mathf.Abs(v.z - depth) < 0.008f).Min(v => v.y);
        float visorY = LowestAt(bounds.max.z);
        float napeY = LowestAt(bounds.min.z);
        float sideY = vertices.Where(v => Mathf.Abs(v.z) < 0.010f && Mathf.Abs(v.x) > 0.10f).Min(v => v.y);
        float aboveEar = vertices.Where(v => Mathf.Abs(v.z - 0.10f) < 0.007f).Min(v => v.y);
        float aheadOfEar = vertices.Where(v => Mathf.Abs(v.z - 0.035f) < 0.007f).Min(v => v.y);
        Vector2[] uv = shell.uv;
        IEnumerable<Vector3> At(float u, float v) => vertices.Where((_, i) =>
            Mathf.Abs(uv[i].x - u) < 0.0001f && Mathf.Abs(uv[i].y - v) < 0.0001f);
        Vector3 frontRim = At(0, 1).OrderByDescending(v => v.z).First();
        Vector3 aboveRim = At(0, 8f / 9).OrderByDescending(v => v.z).First();
        float browShoulder = At(0.125f, 1).OrderByDescending(v => v.z).First().y;
        Assert.That(frontRim.y - browShoulder, Is.GreaterThan(0.010f), "The short peak arches over the brow");
        Assert.That(aboveRim.y - frontRim.y, Is.GreaterThan(0.004f), "The shell slopes into the peak instead of forming a flat shelf");
        float rearFlare = At(0.5f, 7f / 9).Min(v => v.z) - At(0.5f, 1).Min(v => v.z);
        Assert.That(rearFlare, Is.InRange(0.009f, 0.021f), "The rear skirt stays close to the nape");
        Assert.That(aboveEar - aheadOfEar, Is.GreaterThan(0.040f),
            "The side edge steps down from the visor before flattening along the rear skirt");
        Assert.That(visorY - napeY, Is.GreaterThan(0.068f), "The rear skirt sits distinctly below the visor");
        Assert.That(sideY - napeY, Is.GreaterThan(0.015f), "The brim curves down from the temple to the nape");
        Assert.That(Mathf.InverseLerp(visorY, bounds.max.y, badge.bounds.center.y), Is.InRange(0.42f, 0.60f),
            "The badge belongs halfway up the front shell, not just above the visor");
    }

    private static void AssertWrappedCalfProfile(SkinnedMeshRenderer puttees, string name)
    {
        Mesh mesh = puttees.sharedMesh;
        Vector3[] vertices = mesh.vertices;
        foreach (float side in new[] { -1f, 1f })
        {
            float Depth(float height)
            {
                float depthMin = float.PositiveInfinity, depthMax = float.NegativeInfinity;
                float y = Mathf.Lerp(mesh.bounds.min.y, mesh.bounds.max.y, height);
                foreach (Vector3 vertex in vertices)
                    if (Mathf.Sign(vertex.x) == side && Mathf.Abs(vertex.y - y) < 0.005f)
                    {
                        depthMin = Mathf.Min(depthMin, vertex.z);
                        depthMax = Mathf.Max(depthMax, vertex.z);
                    }
                Assert.That(depthMax, Is.GreaterThan(depthMin), name);
                return depthMax - depthMin;
            }
            float belly = Depth(0.67f);
            Assert.That(belly, Is.GreaterThan(Depth(0.12f) * 1.35f), name);
            Assert.That(belly, Is.GreaterThan(Depth(0.96f) * 1.10f), name);
        }
    }

    private static Material AssertUniformPolishedLeather(Renderer[] renderers, string part)
    {
        Renderer renderer = Array.Find(renderers, r => r.name == part);
        Assert.That(renderer, Is.Not.Null, part);
        Material leather = renderer.sharedMaterial;
        Assert.That(leather.IsKeywordEnabled("_CLEARCOATMAP"), Is.True, part);
        Assert.That(leather.GetTexture("_ClearCoatMap"), Is.Not.Null, part);
        Assert.That(leather.GetFloat("_Metallic"), Is.Zero, part);
        return leather;
    }

    private static void AssertUniformPartFollows(SkinnedMeshRenderer part, Transform joint)
    {
        Assert.That(part, Is.Not.Null);
        Assert.That(Array.Exists(part.bones, bone => bone == joint), Is.True, part.name);
        var mesh = new Mesh();
        Quaternion rotation = joint.localRotation;
        try
        {
            part.BakeMesh(mesh);
            Vector3[] before = mesh.vertices;
            joint.localRotation = rotation * Quaternion.Euler(20, 0, 0);
            part.BakeMesh(mesh);
            Vector3[] after = mesh.vertices;
            float largestDisplacement = 0;
            for (int i = 0; i < before.Length; i++)
                largestDisplacement = Mathf.Max(largestDisplacement, (before[i] - after[i]).sqrMagnitude);
            Assert.That(largestDisplacement, Is.GreaterThan(0.005f * 0.005f), part.name);
        }
        finally
        {
            joint.localRotation = rotation;
            UnityEngine.Object.Destroy(mesh);
        }
    }

    private IEnumerator WaitForLoad()
    {
        float deadline = Time.realtimeSinceStartup + 40;
        while (launcher.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(launcher.IsLoading, Is.False, "Review scene navigation exceeded forty seconds.");
        Assert.That(launcher.Error, Is.Null, launcher.Error);
    }

    private static void AssertOneCameraAndListener(int expectedCameras = 1)
    {
        int cameras = 0, listeners = 0;
        foreach (Camera camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (camera.isActiveAndEnabled) cameras++;
        foreach (AudioListener listener in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (listener.isActiveAndEnabled) listeners++;
        Assert.That(cameras, Is.EqualTo(expectedCameras));
        Assert.That(listeners, Is.EqualTo(1));
    }
}
