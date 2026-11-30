using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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

    [UnitySetUp]
    public IEnumerator LoadMenu()
    {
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
    }

    [UnityTest]
    public IEnumerator AllFiveEntriesReturnToOneMenuWithoutExtraCamerasOrListeners()
    {
        ReviewLauncher original = launcher;
        ControlSettingsStore controls = launcher.Controls;
        foreach (ReviewMode mode in new[] { ReviewMode.Sandbox, ReviewMode.Defense, ReviewMode.Rifleman, ReviewMode.Street,
            ReviewMode.StreetCombat })
        {
            Assert.That(launcher.Open(mode), Is.True);
            Assert.That(launcher.ReturnToMenu(), Is.False, "A pending load must not accept another navigation.");
            yield return WaitForLoad();
            Assert.That(launcher.InMenu, Is.False);
            AssertOneCameraAndListener(mode == ReviewMode.StreetCombat ? 2 : 1);
            if (mode == ReviewMode.Sandbox || mode == ReviewMode.Defense || mode == ReviewMode.StreetCombat)
            {
                PrototypeBootstrap world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
                Assert.That(world, Is.Not.Null);
                Assert.That(world.IsReady, Is.True, world.FatalError);
                Assert.That(world.Controls, Is.SameAs(controls));
                Assert.That(world.Controlled.State.Health, Is.EqualTo(100));
                Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(5));
                if (mode != ReviewMode.Sandbox)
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
        for (int step = 0; step < 56; step++)
        {
            player.State.Weapon.Tick(duration * 0.01f);
            world.AimRifle(false);
            RecordWrists("partial reload " + (step + 1));
            Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f),
                $"The operating wrist must remain reachable through loading phase {step + 1}%.");
            Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
        }
        player.StepVisuals(0);
        foreach (Renderer renderer in player.RefinedVisual.GetComponentsInChildren<Renderer>(true))
            Assert.That(renderer.enabled, Is.False,
                "Initially inactive loading accessories must not leak the hidden third-person body into first-person play.");
        Assert.That(action.LoadingClipVisible, Is.True);
        Assert.That(action.BoltRetraction, Is.GreaterThan(0.09f));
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
        player.State.Weapon.Tick(duration * 0.46f);
        world.AimRifle(false);
        RecordWrists("full clip");
        Transform clip = arms.Rifle.Find("Visible rifle loading clip");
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
        player.State.Weapon.Tick(duration * 0.18f);
        world.AimRifle(false);
        RecordWrists("thumb press");
        Assert.That(player.State.Weapon.Rounds, Is.Zero);
        Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.035f));
        yield return null;
        PrototypeSmokeTests.SaveRifleView("reused-first-person-full-press");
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
        for (int step = 1; step <= 20; step++)
        {
            player.State.Weapon.Tick(player.State.Weapon.ReloadDuration * 0.01f);
            world.AimRifle(false);
            RecordWrists("extraction " + step);
            Assert.That(Vector3.Distance(arms.RightHand.position, arms.RightGrip), Is.LessThan(0.02f));
            Assert.That(Vector3.Distance(arms.LeftHand.position, arms.LeftGrip), Is.LessThan(0.035f));
            Assert.That(player.State.Weapon.Rounds, Is.Zero);
            if (step == 13)
            {
                Assert.That(action.LoadingClipVisible, Is.True);
                Assert.That(clip.localPosition.x, Is.GreaterThan(0.08f),
                    "The emptied clip must actually leave the receiver before the bolt closes.");
                Assert.That(action.BoltRetraction, Is.GreaterThan(0.095f));
                yield return null;
                PrototypeSmokeTests.SaveRifleView("reused-first-person-clip-withdraw");
            }
        }
        Assert.That(action.LoadingClipVisible, Is.False);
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
        if (Environment.GetEnvironmentVariable("SHANHE_CAPTURE_HAND_SEQUENCE") == "1")
        {
            Assert.That(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"), Is.Not.Null.And.Not.Empty);
            for (int shot = 0; shot < WeaponState.Capacity; shot++)
            {
                Assert.That(player.State.Weapon.Fire(), Is.EqualTo(WeaponResult.Accepted));
                player.State.Weapon.Tick(WeaponState.CycleDuration);
            }
            float loadingDuration = player.State.Weapon.ReloadDuration;
            int frameCount = Mathf.CeilToInt(loadingDuration * 30);
            for (int frame = 0; frame <= frameCount; frame++)
            {
                if (frame == frameCount) player.State.Weapon.Tick(player.State.Weapon.ReloadRemaining);
                world.AimRifle(false);
                RecordWrists("recorded reload " + frame);
                yield return null;
                PrototypeSmokeTests.SaveRifleView("hand-full-reload-" + frame.ToString("D4"));
                if (frame < frameCount) player.State.Weapon.Tick(loadingDuration / frameCount);
            }
            Assert.That(player.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
            Debug.Log($"HAND MOTION: {frameCount + 1} actual GPU frames over {loadingDuration:F4} simulation seconds.");
        }
        Debug.Log($"FIRST PERSON WRISTS: right {greatestRightWrist:F2}deg at {rightWristContext}; " +
            $"left {greatestLeftWrist:F2}deg at {leftWristContext}.");
        Assert.That(greatestRightWrist, Is.LessThan(55),
            "First-person wrist flexion must be natural throughout ready, bolt, pickup, pressing and extraction.");
        Assert.That(greatestLeftWrist, Is.LessThan(55), "The support wrist must not fold back through the forearm.");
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
