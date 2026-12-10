using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
#endif

public sealed class PrototypeSmokeTests
{
    private PrototypeBootstrap world;
    private UnityEngine.Random.State randomBeforeTest;
    private Application.LogCallback navigationLog;
    private readonly List<UnityEngine.Object> transientGaitAssets = new List<UnityEngine.Object>();

    [TestCase(1280, 720)]
    [TestCase(2560, 1080)]
    [TestCase(1024, 768)]
    [TestCase(720, 1280)]
    public void HudCanvasRemainsCenteredAndInsideTheScreen(int screenWidth, int screenHeight)
    {
        MethodInfo getViewport = typeof(PrototypeHud).GetMethod("GetCenteredViewport",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(getViewport, Is.Not.Null);
        Rect viewport = (Rect)getViewport.Invoke(null, new object[] { screenWidth, screenHeight });

        Assert.That(viewport.x, Is.GreaterThanOrEqualTo(0));
        Assert.That(viewport.y, Is.GreaterThanOrEqualTo(0));
        Assert.That(viewport.xMax, Is.LessThanOrEqualTo(screenWidth));
        Assert.That(viewport.yMax, Is.LessThanOrEqualTo(screenHeight));
        Assert.That(viewport.center.x, Is.EqualTo(screenWidth * 0.5f).Within(0.001f));
        Assert.That(viewport.center.y, Is.EqualTo(screenHeight * 0.5f).Within(0.001f));
    }

    [UnitySetUp]
    public IEnumerator LoadPrototype()
    {
        randomBeforeTest = UnityEngine.Random.state;
        yield return SceneManager.LoadSceneAsync("SquadPrototype");
        yield return null;
        world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
        Assert.That(world, Is.Not.Null);
        Assert.That(world.IsReady, Is.True, world.FatalError);
    }

    [UnityTearDown]
    public IEnumerator UnloadPrototype()
    {
        if (navigationLog != null) Application.logMessageReceived -= navigationLog;
        navigationLog = null;
        Time.timeScale = 1;
        Cursor.lockState = CursorLockMode.None;
        Scene empty = SceneManager.CreateScene("Test cleanup");
        Scene prototype = world.gameObject.scene;
        SceneManager.SetActiveScene(empty);
        yield return SceneManager.UnloadSceneAsync(prototype);
        foreach (UnityEngine.Object asset in transientGaitAssets) UnityEngine.Object.Destroy(asset);
        transientGaitAssets.Clear();
        UnityEngine.Random.state = randomBeforeTest;
    }

    [UnityTest]
    public IEnumerator SceneHasThreeNavigableSquadMembersAndAnUpperFloorPath()
    {
        Assert.That(world.Simulation.Members.Count, Is.EqualTo(3));
        Assert.That(world.Actors.Count, Is.EqualTo(6));
        foreach (SoldierActor actor in world.Actors)
            Assert.That(actor.NavigationReady, Is.True, actor.name);
        Assert.That(NavMesh.SamplePosition(new Vector3(-8, 3.1f, 17), out NavMeshHit upper, 1, NavMesh.AllAreas), Is.True);
        var path = new NavMeshPath();
        Assert.That(NavMesh.CalculatePath(world.Controlled.transform.position, upper.position, NavMesh.AllAreas, path), Is.True);
        Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        yield return null;
    }

    [UnityTest]
    public IEnumerator SkirmishStartsWithSixSoldiersFinishesAndRestarts()
    {
        world.StartSkirmish();
        world.enabled = false;
        Assert.That(world.Skirmish, Is.Not.Null);
        Assert.That(world.Mission, Is.Null);
        Assert.That(world.Actors.Count, Is.EqualTo(6));
        Assert.That(world.LivingFriends, Is.EqualTo(3));
        Assert.That(world.LivingEnemies, Is.EqualTo(3));
        Assert.That(world.CombatEnabled, Is.True);
        foreach (SoldierActor actor in world.Actors)
        {
            Assert.That(actor.NavigationReady, Is.True);
            if (!actor.Friendly) actor.TakeShotDamage(100, Vector3.forward);
        }
        world.StepSimulation(0.01f);
        Assert.That(world.Skirmish.Result, Is.EqualTo(SkirmishResult.Victory));
        Assert.That(world.Simulation.Paused, Is.True);
        foreach (SoldierActor actor in world.Actors)
            if (!actor.Friendly) Assert.That(actor.HasFallenVisual, Is.True);
        world.SetPause(false);
        Assert.That(world.Simulation.Paused, Is.True);
        world.Restart();
        Assert.That(world.Skirmish.Result, Is.EqualTo(SkirmishResult.InProgress));
        Assert.That(world.LivingFriends, Is.EqualTo(3));
        Assert.That(world.LivingEnemies, Is.EqualTo(3));
        Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(GrenadeRules.StartingCount));
        yield return null;
    }

    [UnityTest]
    public IEnumerator SkirmishWaitsForFatalWoundBeforeScoringAMutualElimination()
    {
        world.StartSkirmish();
        world.enabled = false;
        foreach (SoldierActor actor in world.Actors) actor.State.TakeDamage(100);
        Assert.That(world.Controlled.State.IsDying, Is.True);
        world.StepSimulation(0.1f);
        Assert.That(world.Skirmish.Result, Is.EqualTo(SkirmishResult.InProgress));
        world.StepSimulation(SoldierState.LastStandDuration + SquadSimulation.HandoffDuration + 0.1f);
        Assert.That(world.Skirmish.Result, Is.EqualTo(SkirmishResult.Draw));
        Assert.That(world.Simulation.Paused, Is.True);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SkirmishGrenadeFuseFreezesOnPauseAndCanHurtBothTeams()
    {
        world.StartSkirmish();
        world.enabled = false;
        world.SetPause(true);
        Assert.That(world.TryThrowGrenade(), Is.False);
        Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(GrenadeRules.StartingCount));
        world.SetPause(false);
        SoldierActor ally = world.Actors[1];
        SoldierActor enemy = world.Actors[3];
        Assert.That(NavMesh.SamplePosition(new Vector3(1, 0, -6), out NavMeshHit allyPosition, 1, NavMesh.AllAreas), Is.True);
        Assert.That(NavMesh.SamplePosition(new Vector3(-1, 0, -6), out NavMeshHit enemyPosition, 1, NavMesh.AllAreas), Is.True);
        Assert.That(ally.GetComponent<NavMeshAgent>().Warp(allyPosition.position), Is.True);
        Assert.That(enemy.GetComponent<NavMeshAgent>().Warp(enemyPosition.position), Is.True);
        Assert.That(world.TryThrowGrenade(), Is.True);
        Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(1));
        GameObject grenade = GameObject.Find("Armed grenade");
        Assert.That(grenade, Is.Not.Null);
        grenade.GetComponent<Rigidbody>().isKinematic = true;
        grenade.transform.position = new Vector3(0, 0.8f, -6);
        Physics.SyncTransforms();
        world.SetPause(true);
        world.StepSimulation(10);
        Assert.That(ally.State.Health, Is.EqualTo(100));
        Assert.That(enemy.State.Health, Is.EqualTo(100));
        Assert.That(grenade.activeSelf, Is.True);
        world.SetPause(false);
        world.StepSimulation(GrenadeRules.FuseSeconds - 0.01f);
        Assert.That(ally.State.Health, Is.EqualTo(100));
        Assert.That(enemy.State.Health, Is.EqualTo(100));
        world.StepSimulation(0.02f);
        Assert.That(ally.State.Health, Is.Zero);
        Assert.That(enemy.State.Health, Is.Zero);
        bool friendlyCasualty = false, enemyCasualty = false;
        foreach (KillFeedEntry entry in world.KillFeed.Entries)
        {
            if (!entry.Explosive) continue;
            if (entry.Victim == ally.State.Name) friendlyCasualty = entry.VictimFriendly;
            if (entry.Victim == enemy.State.Name) enemyCasualty = !entry.VictimFriendly;
        }
        Assert.That(friendlyCasualty, Is.True);
        Assert.That(enemyCasualty, Is.True);
        yield return null;
    }

    [UnityTest]
    public IEnumerator BlockedGrenadeDoesNotConsumeInventoryAndRestartClearsIt()
    {
        world.StartSkirmish();
        world.enabled = false;
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetParent(world.transform);
        wall.transform.position = world.Controlled.Eye + world.Controlled.transform.forward * 0.25f;
        wall.transform.localScale = new Vector3(0.5f, 0.5f, 0.05f);
        Physics.SyncTransforms();
        Assert.That(world.TryThrowGrenade(), Is.False);
        Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(GrenadeRules.StartingCount));
        wall.SetActive(false);
        Physics.SyncTransforms();
        Assert.That(world.TryThrowGrenade(), Is.True);
        Assert.That(GameObject.Find("Armed grenade"), Is.Not.Null);
        world.Restart();
        Assert.That(GameObject.Find("Armed grenade"), Is.Null);
        Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(GrenadeRules.StartingCount));
        yield return null;
    }

    [UnityTest]
    public IEnumerator SkirmishWaitsForAThrownGrenadeBeforeScoring()
    {
        world.StartSkirmish();
        world.enabled = false;
        Assert.That(world.TryThrowGrenade(), Is.True);
        GameObject grenade = GameObject.Find("Armed grenade");
        grenade.GetComponent<Rigidbody>().isKinematic = true;
        grenade.transform.position = new Vector3(0, 0.8f, -18);
        foreach (SoldierActor actor in world.Actors)
            if (!actor.Friendly) actor.State.TakeDamage(100);
        Physics.SyncTransforms();
        world.StepSimulation(0.1f);
        Assert.That(world.Skirmish.Result, Is.EqualTo(SkirmishResult.InProgress));
        world.StepSimulation(GrenadeRules.FuseSeconds);
        Assert.That(world.Skirmish.Result, Is.EqualTo(SkirmishResult.Victory));
        Assert.That(world.Simulation.Paused, Is.True);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SolidCoverBlocksGrenadeDamage()
    {
        world.StartSkirmish();
        world.enabled = false;
        SoldierActor protectedEnemy = world.Actors[3];
        SoldierActor exposedEnemy = world.Actors[4];
        Assert.That(NavMesh.SamplePosition(new Vector3(2, 0, -4), out NavMeshHit protectedPosition, 1, NavMesh.AllAreas), Is.True);
        Assert.That(NavMesh.SamplePosition(new Vector3(-2, 0, -4), out NavMeshHit exposedPosition, 1, NavMesh.AllAreas), Is.True);
        Assert.That(protectedEnemy.GetComponent<NavMeshAgent>().Warp(protectedPosition.position), Is.True);
        Assert.That(exposedEnemy.GetComponent<NavMeshAgent>().Warp(exposedPosition.position), Is.True);
        Assert.That(world.TryThrowGrenade(), Is.True);
        GameObject grenade = GameObject.Find("Armed grenade");
        grenade.GetComponent<Rigidbody>().isKinematic = true;
        grenade.transform.position = new Vector3(0, 0.8f, -4);
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.SetParent(world.transform);
        cover.transform.position = new Vector3(1, 1, -4);
        cover.transform.localScale = new Vector3(0.3f, 2, 2);
        Physics.SyncTransforms();
        world.StepSimulation(GrenadeRules.FuseSeconds + 0.01f);
        Assert.That(protectedEnemy.State.Health, Is.EqualTo(100));
        Assert.That(exposedEnemy.State.Health, Is.LessThan(100));
        yield return null;
    }

    [UnityTest]
    public IEnumerator GKeyThrowsOnceUntilReleased()
    {
        world.StartSkirmish();
        world.enabled = false;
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
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
            yield return null;
            Assert.That(keyboard.gKey.wasPressedThisFrame, Is.True, "The synthetic G press must reach the input system.");
            Assert.That(world.Simulation.Paused, Is.False, "The skirmish must remain unpaused for input.");
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(1), world.Notification);
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Controlled.State.GrenadesRemaining, Is.EqualTo(1));
            GameObject grenade = GameObject.Find("Armed grenade");
            grenade.GetComponent<Rigidbody>().isKinematic = true;
            grenade.transform.position = new Vector3(0, 0.8f, -18);
            Physics.SyncTransforms();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
            yield return null;
            Assert.That(keyboard.gKey.wasPressedThisFrame, Is.True);
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Controlled.State.GrenadesRemaining, Is.Zero, world.Notification);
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
    public IEnumerator RefinedSquadMembersDoNotMarchInLockstepOrMoveTheirNavigationRoots()
    {
        world.enabled = false;
        world.SetPause(true);
        SoldierActor first = world.Actors[1], second = world.Actors[2];
        UnityEngine.Random.State previousRandom = UnityEngine.Random.state;
        first.EnableRefinedVisual();
        second.EnableRefinedVisual();
        Assert.That(UnityEngine.Random.state, Is.EqualTo(previousRandom),
            "Animation variation must not consume the combat accuracy random stream.");
        float firstPhase = first.RefinedVisual.Animator.GetFloat(NraRifleman.LocomotionPhaseParameter);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            first.RefinedVisual.Initialize(world.GetComponent<PrototypeArt>(), float.NaN));
        Assert.That(first.RefinedVisual.Animator.GetFloat(NraRifleman.LocomotionPhaseParameter), Is.EqualTo(firstPhase),
            "Rejected phase input must not reinitialize the visual.");
        Vector3 firstPosition = first.transform.position, secondPosition = second.transform.position;
        Transform firstLeg = first.RefinedVisual.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Transform secondLeg = second.RefinedVisual.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        SkinnedMeshRenderer[] soles = {
            Array.Find(first.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(), skin => skin.name == "Layered shoe soles"),
            Array.Find(second.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(), skin => skin.name == "Layered shoe soles")
        };
        Assert.That(soles[0], Is.Not.Null);
        Assert.That(soles[1], Is.Not.Null);
        var bakedSoles = new Mesh();
        var intent = new GameObject("Shared gait intent");
        float separation = 0;
        try
        {
            foreach (Stance stance in new[] { Stance.Standing, Stance.Crouching, Stance.Prone })
            {
                float speed = stance == Stance.Standing ? NraRifleman.WalkingSpeed : stance == Stance.Crouching ? 0.6f : 0.35f;
                float stanceSeparation = 0;
                for (int frame = 0; frame < 72; frame++)
                {
                    first.RefinedVisual.DriveCombat(1f / 30, speed, false, intent.transform, stance);
                    second.RefinedVisual.DriveCombat(1f / 30, speed, false, intent.transform, stance);
                    if (frame >= 12)
                    {
                        stanceSeparation = Mathf.Max(stanceSeparation, Quaternion.Angle(firstLeg.localRotation, secondLeg.localRotation));
                        if (stance == Stance.Standing)
                        {
                            for (int member = 0; member < soles.Length; member++)
                            {
                                soles[member].BakeMesh(bakedSoles, false);
                                float clearance = float.PositiveInfinity;
                                foreach (Vector3 vertex in bakedSoles.vertices)
                                    clearance = Mathf.Min(clearance, soles[member].transform.TransformPoint(vertex).y -
                                        (member == 0 ? firstPosition.y : secondPosition.y));
                                Assert.That(clearance, Is.InRange(-0.02f, 0.05f),
                                    "Different source phases must retain a grounded walking sole.");
                            }
                        }
                    }
                    Assert.That(Vector3.Distance(first.RefinedVisual.RightHand.position, first.RefinedVisual.RightGrip), Is.LessThan(0.025f));
                    Assert.That(Vector3.Distance(second.RefinedVisual.LeftHand.position, second.RefinedVisual.LeftGrip), Is.LessThan(0.025f));
                    yield return null;
                }
                Assert.That(stanceSeparation, Is.GreaterThan(5), $"{stance}: the cyclic source poses must actually differ.");
                separation = Mathf.Max(separation, stanceSeparation);
                Debug.Log($"REUSED SQUAD GAIT {stance}: thigh separation {stanceSeparation:F2}deg.");
            }
            Assert.That(separation, Is.GreaterThan(5),
                "Identical soldiers advancing on the same simulation tick must not reuse the same gait phase.");
            Assert.That(Vector3.Distance(first.transform.position, firstPosition), Is.LessThan(0.0001f));
            Assert.That(Vector3.Distance(second.transform.position, secondPosition), Is.LessThan(0.0001f));
            Quaternion pausedFirst = firstLeg.localRotation, pausedSecond = secondLeg.localRotation;
            world.StepSimulation(5);
            Assert.That(Quaternion.Angle(firstLeg.localRotation, pausedFirst), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(secondLeg.localRotation, pausedSecond), Is.LessThan(0.01f));
            Debug.Log($"REUSED SQUAD GAIT: real thigh separation {separation:F2}deg; unchanged navigation roots and paused poses.");
        }
        finally { UnityEngine.Object.Destroy(intent); UnityEngine.Object.Destroy(bakedSoles); }
    }

    [UnityTest]
    public IEnumerator RefinedStreetSquadKeepsItsSourcePhasesDuringLiveNavigation()
    {
        float previousCaptureDelta = Time.captureDeltaTime;
        Mesh posedSoles = null;
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.MenuScene);
        ReviewLauncher launcher = ReviewLauncher.Instance;
        try
        {
            Assert.That(launcher.Open(ReviewMode.StreetCombat), Is.True);
            float deadline = Time.realtimeSinceStartup + 30;
            while (launcher.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(launcher.IsLoading, Is.False);
            world = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            Assert.That(world.IsReady, Is.True, world.FatalError);
            world.enabled = false;
            SoldierActor first = world.Actors[1], second = world.Actors[2];
            Assert.That(first.RefinedVisual, Is.Not.Null);
            Assert.That(second.RefinedVisual, Is.Not.Null);
            float firstPhase = first.RefinedVisual.Animator.GetFloat(NraRifleman.LocomotionPhaseParameter);
            float secondPhase = second.RefinedVisual.Animator.GetFloat(NraRifleman.LocomotionPhaseParameter);
            Assert.That(Mathf.Abs(firstPhase - secondPhase), Is.GreaterThan(0.1f));
            Vector3 firstStart = first.transform.position, secondStart = second.transform.position;
            float firstTravel = 0, secondTravel = 0;
            float firstPath = 0, secondPath = 0;
            float cachedGripDrift = 0, actualGripGap = 0;
            SoldierActor[] squad = { first, second };
            var heads = new Transform[squad.Length];
            var headFrames = new Quaternion[squad.Length];
            var headRanges = new Vector3[squad.Length];
            var lastPositions = new Vector3[squad.Length];
            var lastRiflePositions = new Vector3[squad.Length];
            var lastRifleRotations = new Quaternion[squad.Length];
            float[] peakSpeeds = new float[squad.Length];
            float[] currentSpeeds = new float[squad.Length];
            float peakHipShoulderTwist = 0, steepestCarry = float.NegativeInfinity;
            float minimumCarryYaw = float.PositiveInfinity, maximumCarryYaw = float.NegativeInfinity;
            float peakCarryPositionStep = 0, peakCarryRotationStep = 0;
            string peakCarryPositionContext = "", peakCarryRotationContext = "";
            Transform firstThigh = first.RefinedVisual.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform secondThigh = second.RefinedVisual.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            float peakThighSeparation = 0;
            bool followSide = Environment.GetEnvironmentVariable("SHANHE_GAIT_SIDE_REVIEW") == "1";
            bool originalLegs = Environment.GetEnvironmentVariable("SHANHE_GAIT_ORIGINAL_LEGS") == "1";
            bool longReview = Environment.GetEnvironmentVariable("SHANHE_GAIT_LONG_REVIEW") == "1";
            bool fixedSide = Environment.GetEnvironmentVariable("SHANHE_GAIT_FIXED_SIDE") == "1";
            bool measureSoles = Environment.GetEnvironmentVariable("SHANHE_GAIT_SOLE_DRIFT") == "1";
            string coherentReview = Environment.GetEnvironmentVariable("SHANHE_GAIT_COHERENT_REVIEW");
            int frameCount = longReview ? 300 : 90;
            SkinnedMeshRenderer soles = null;
            var soleDrift = new List<float>();
            Vector3[] previousSole = null;
            float[] previousHeight = null;
            Quaternion previousHeading = first.transform.rotation;
            bool previousStraight = false;
            if (measureSoles)
            {
                soles = Array.Find(first.RefinedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(),
                    skin => skin.name == "Layered shoe soles");
                Assert.That(soles, Is.Not.Null);
                posedSoles = new Mesh();
            }
            if (!string.IsNullOrEmpty(coherentReview))
                foreach (SoldierActor member in squad)
                    ConfigureCoherentGaitReview(member.RefinedVisual.Animator, coherentReview, transientGaitAssets);
            if (originalLegs)
                foreach (SoldierActor member in squad)
                {
                    int layer = member.RefinedVisual.Animator.GetLayerIndex("Free soldier legs");
                    Assert.That(layer, Is.GreaterThan(0));
                    member.RefinedVisual.Animator.SetLayerWeight(layer, 0);
                }
            int reviewSide = 1;
            for (int i = 0; i < squad.Length; i++)
            {
                heads[i] = squad[i].RefinedVisual.Animator.GetBoneTransform(HumanBodyBones.Head);
                headFrames[i] = Quaternion.Inverse(squad[i].transform.rotation) * heads[i].rotation;
                lastPositions[i] = squad[i].transform.position;
            }
            Camera camera = Camera.main;
            camera.transform.Find("First person viewmodel camera").GetComponent<Camera>().enabled = false;
            camera.transform.SetPositionAndRotation(new Vector3(8, 1.6f, 10),
                Quaternion.LookRotation(new Vector3(6.2f, 1.1f, 7) - new Vector3(8, 1.6f, 10)));
            Time.captureFramerate = 30;
            world.SetPause(false);
            Assert.That(world.TryOrderHold(new Vector3(6, 0.12f, 12)), Is.True);
            for (int frame = 0; frame < frameCount; frame++)
            {
                if (longReview && frame == 90) world.OrderFollow();
                if (longReview && frame == 180)
                    Assert.That(world.TryOrderHold(new Vector3(6, 0.12f, 12)), Is.True);
                Assert.That(world.Simulation.Paused, Is.False);
                world.StepSimulation(Time.captureDeltaTime);
                // Match the normal late pose refresh after navigation and aim have changed the actor's heading.
                first.RefinedVisual.AdvancePose(0);
                second.RefinedVisual.AdvancePose(0);
                // Navigation can translate the actor before this coroutine resumes; keep the target on the actual rifle.
                Vector3 firstGrip = first.RefinedVisual.Rifle.InverseTransformPoint(first.RefinedVisual.RightGrip);
                Vector3 secondGrip = second.RefinedVisual.Rifle.InverseTransformPoint(second.RefinedVisual.LeftGrip);
                yield return null;
                Vector3 centre = (first.transform.position + second.transform.position) * 0.5f + Vector3.up * 1.1f;
                if (fixedSide)
                {
                    centre = first.transform.position + Vector3.up * 0.95f;
                    Vector3 offset = new Vector3(3.1f, 0.25f, 0);
                    float distance = GaitCameraClearance(first.transform, centre, offset);
                    camera.transform.position = centre + offset.normalized * Mathf.Max(0.7f, distance - 0.12f);
                    camera.fieldOfView = Mathf.Clamp(2 * Mathf.Atan(1.05f /
                        Vector3.Distance(camera.transform.position, centre)) * Mathf.Rad2Deg + 8, 40, 85);
                }
                else if (followSide)
                {
                    centre = first.transform.position + Vector3.up * 0.95f;
                    camera.transform.position = GaitReviewCameraPosition(first.transform, centre, ref reviewSide);
                    float distance = Vector3.Distance(camera.transform.position, centre);
                    camera.fieldOfView = Mathf.Clamp(2 * Mathf.Atan(1.05f / distance) * Mathf.Rad2Deg + 8, 40, 85);
                }
                camera.transform.rotation = Quaternion.LookRotation(centre - camera.transform.position);
                firstTravel = Mathf.Max(firstTravel, Vector3.Distance(first.transform.position, firstStart));
                secondTravel = Mathf.Max(secondTravel, Vector3.Distance(second.transform.position, secondStart));
                Assert.That(first.RefinedVisual.Animator.GetFloat(NraRifleman.LocomotionPhaseParameter), Is.EqualTo(firstPhase));
                Assert.That(second.RefinedVisual.Animator.GetFloat(NraRifleman.LocomotionPhaseParameter), Is.EqualTo(secondPhase));
                float firstGap = Vector3.Distance(first.RefinedVisual.RightHand.position,
                    first.RefinedVisual.Rifle.TransformPoint(firstGrip));
                float secondGap = Vector3.Distance(second.RefinedVisual.LeftHand.position,
                    second.RefinedVisual.Rifle.TransformPoint(secondGrip));
                cachedGripDrift = Mathf.Max(cachedGripDrift,
                    Vector3.Distance(first.RefinedVisual.RightHand.position, first.RefinedVisual.RightGrip));
                actualGripGap = Mathf.Max(actualGripGap, firstGap, secondGap);
                Vector3 firstStep = first.transform.position - lastPositions[0];
                for (int i = 0; i < squad.Length; i++)
                {
                    Transform actor = squad[i].transform;
                    float speed = Vector3.ProjectOnPlane(actor.position - lastPositions[i], Vector3.up).magnitude /
                        Time.captureDeltaTime;
                    lastPositions[i] = actor.position;
                    currentSpeeds[i] = speed;
                    peakSpeeds[i] = Mathf.Max(peakSpeeds[i], speed);
                    Vector3 localRifle = actor.InverseTransformPoint(squad[i].RefinedVisual.Rifle.position);
                    Quaternion localRifleRotation = Quaternion.Inverse(actor.rotation) * squad[i].RefinedVisual.Rifle.rotation;
                    if (frame > 0)
                    {
                        float step = Vector3.Distance(lastRiflePositions[i], localRifle);
                        float turn = Quaternion.Angle(lastRifleRotations[i], localRifleRotation);
                        if (step > peakCarryPositionStep)
                        {
                            peakCarryPositionStep = step;
                            peakCarryPositionContext = $"actor {i}, frame {frame}, speed {speed:F2}m/s";
                        }
                        if (turn > peakCarryRotationStep)
                        {
                            peakCarryRotationStep = turn;
                            peakCarryRotationContext = $"actor {i}, frame {frame}, speed {speed:F2}m/s";
                        }
                    }
                    lastRiflePositions[i] = localRifle;
                    lastRifleRotations[i] = localRifleRotation;
                    if (speed < 0.5f || squad[i].RefinedVisual.AimBlend > 0) continue;
                    Animator body = squad[i].RefinedVisual.Animator;
                    Vector3 hipAxis = Vector3.ProjectOnPlane(
                        body.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position -
                        body.GetBoneTransform(HumanBodyBones.RightUpperLeg).position, Vector3.up);
                    Vector3 shoulderAxis = Vector3.ProjectOnPlane(
                        body.GetBoneTransform(HumanBodyBones.LeftUpperArm).position -
                        body.GetBoneTransform(HumanBodyBones.RightUpperArm).position, Vector3.up);
                    peakHipShoulderTwist = Mathf.Max(peakHipShoulderTwist,
                        Mathf.Abs(Vector3.SignedAngle(hipAxis, shoulderAxis, Vector3.up)));
                    steepestCarry = Mathf.Max(steepestCarry,
                        Mathf.Asin(-squad[i].RefinedVisual.Rifle.forward.y) * Mathf.Rad2Deg);
                    float carryYaw = Vector3.SignedAngle(actor.forward,
                        Vector3.ProjectOnPlane(squad[i].RefinedVisual.Rifle.forward, Vector3.up), Vector3.up);
                    minimumCarryYaw = Mathf.Min(minimumCarryYaw, carryYaw);
                    maximumCarryYaw = Mathf.Max(maximumCarryYaw, carryYaw);
                    Vector3 angles = (Quaternion.Inverse(actor.rotation) * heads[i].rotation *
                        Quaternion.Inverse(headFrames[i])).eulerAngles;
                    for (int axis = 0; axis < 3; axis++)
                        headRanges[i][axis] = Mathf.Max(headRanges[i][axis], Mathf.Abs(Mathf.DeltaAngle(0, angles[axis])));
                }
                if (measureSoles)
                {
                    bool straight = currentSpeeds[0] > 2.5f &&
                        Quaternion.Angle(previousHeading, first.transform.rotation) < 1.5f &&
                        Vector3.Dot(firstStep.normalized, first.transform.forward) > 0.98f;
                    soles.BakeMesh(posedSoles, false);
                    Vector3[] currentSole = posedSoles.vertices;
                    var currentHeight = new float[currentSole.Length];
                    for (int vertex = 0; vertex < currentSole.Length; vertex++)
                    {
                        currentSole[vertex] = soles.transform.TransformPoint(currentSole[vertex]);
                        currentHeight[vertex] = currentSole[vertex].y - first.RefinedVisual.transform.position.y;
                        if (straight && previousStraight && previousSole != null &&
                            Mathf.Max(currentHeight[vertex], previousHeight[vertex]) < 0.02f)
                            soleDrift.Add(Mathf.Abs(Vector3.Dot(currentSole[vertex] - previousSole[vertex],
                                first.transform.forward)) / Time.captureDeltaTime);
                    }
                    previousSole = currentSole;
                    previousHeight = currentHeight;
                    previousHeading = first.transform.rotation;
                    previousStraight = straight;
                }
                firstPath += currentSpeeds[0] * Time.captureDeltaTime;
                secondPath += currentSpeeds[1] * Time.captureDeltaTime;
                if (currentSpeeds[0] > 0.5f && currentSpeeds[1] > 0.5f)
                    peakThighSeparation = Mathf.Max(peakThighSeparation,
                        Quaternion.Angle(firstThigh.localRotation, secondThigh.localRotation));
                Assert.That(firstGap, Is.LessThan(0.025f));
                Assert.That(secondGap, Is.LessThan(0.025f));
                SaveRifleView("squad-live-source-phase-" + frame.ToString("D4"));
            }
            Assert.That(firstTravel, Is.GreaterThan(1));
            Assert.That(secondTravel, Is.GreaterThan(1));
            if (longReview)
            {
                Assert.That(firstPath, Is.GreaterThan(4));
                Assert.That(secondPath, Is.GreaterThan(4));
            }
            Debug.Log($"LIVE WALK DIAGNOSTIC: actual grip gap {actualGripGap:F4}m; " +
                $"shoulder-to-hip yaw {peakHipShoulderTwist:F2}deg; muzzle-down angle {steepestCarry:F2}deg.");
            if (measureSoles)
            {
                Assert.That(soleDrift.Count, Is.GreaterThan(6), "The route needs straight, grounded sole samples.");
                soleDrift.Sort();
                Debug.Log($"LIVE STREET SOLE DRIFT: median {soleDrift[soleDrift.Count / 2]:F3}m/s, " +
                    $"90th percentile {soleDrift[Mathf.FloorToInt((soleDrift.Count - 1) * 0.9f)]:F3}m/s; " +
                    $"{soleDrift.Count} vertex samples during straight navigation.");
            }
            for (int i = 0; i < squad.Length; i++)
            {
                Debug.Log($"LIVE WALK POSE {i}: peak speed {peakSpeeds[i]:F2}m/s, " +
                    $"head relative to planted idle (pitch, yaw, roll) {headRanges[i].ToString("F2")}deg.");
                Assert.That(peakSpeeds[i], Is.GreaterThan(NraRifleman.WalkingSpeed),
                    "The route must exercise the walk/jog blend where the head sway was visible.");
                Assert.That(headRanges[i].x, Is.LessThan(8f), "Moving head pitch should not tilt conspicuously upward.");
                Assert.That(headRanges[i].y, Is.InRange(2f, 9f), "Moving head yaw should be reduced, not frozen.");
                Assert.That(headRanges[i].z, Is.InRange(1f, 6f), "Moving head roll should be reduced, not frozen.");
            }
            Assert.That(peakThighSeparation, Is.GreaterThan(5),
                "Different phase parameters must produce visibly different leg motion during navigation.");
            Debug.Log($"LIVE REUSED SQUAD: {frameCount} unpaused frames; travel {firstTravel:F3}/{secondTravel:F3}m; " +
                $"path {firstPath:F3}/{secondPath:F3}m; " +
                $"stable source phases {firstPhase:F3}/{secondPhase:F3}; actual grip gap {actualGripGap:F4}m; " +
                $"thigh separation {peakThighSeparation:F2}deg; cached world-target drift {cachedGripDrift:F4}m " +
                "after navigation; scripted navigation, not keyboard playthrough.");
            Debug.Log($"LIVE WALK STRUCTURE: peak shoulder-to-hip yaw {peakHipShoulderTwist:F2}deg; " +
                $"steepest muzzle-down angle {steepestCarry:F2}deg; " +
                $"moving rifle yaw relative to body {minimumCarryYaw:F2}..{maximumCarryYaw:F2}deg.");
            Debug.Log($"LIVE CARRY TRANSITIONS: peak frame position {peakCarryPositionStep:F3}m " +
                $"({peakCarryPositionContext}); rotation {peakCarryRotationStep:F1}deg ({peakCarryRotationContext}).");
            world.SetPause(true);
        }
        finally
        {
            Time.captureDeltaTime = previousCaptureDelta;
            if (posedSoles != null) UnityEngine.Object.Destroy(posedSoles);
            if (launcher != null) UnityEngine.Object.Destroy(launcher.gameObject);
        }
    }

    internal static void ConfigureCoherentGaitReview(Animator animator, string variant,
        List<UnityEngine.Object> transientAssets)
    {
#if UNITY_EDITOR
        if (variant != "legs" && variant != "body" && variant != "hold")
            throw new ArgumentException("Expected the legs, body or hold gait review variant.", nameof(variant));
        if (!(animator.runtimeAnimatorController is AnimatorController original))
            throw new InvalidOperationException("The gait review requires the existing AnimatorController.");
        var controller = new AnimatorController { parameters = original.parameters };
        transientAssets.Add(controller);
        AnimatorControllerLayer[] layers = original.layers;
        int legs = animator.GetLayerIndex("Free soldier legs");
        int upper = animator.GetLayerIndex("Rifle upper body");
        Assert.That(legs, Is.GreaterThan(upper));
        var legMask = UnityEngine.Object.Instantiate(layers[legs].avatarMask);
        transientAssets.Add(legMask);
        legMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, variant != "legs");
        layers[legs].avatarMask = legMask;
        if (variant == "hold")
        {
            var upperMask = UnityEngine.Object.Instantiate(layers[upper].avatarMask);
            transientAssets.Add(upperMask);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, false);
            layers[upper].avatarMask = upperMask;
            AnimatorState locomotion = Array.Find(layers[0].stateMachine.states,
                child => child.state.name == "Locomotion").state;
            AnimationClip hold = Array.Find(AssetDatabase.LoadAllAssetsAtPath(
                "Assets/Art/Animations/KevinSoldierFree/HumanM@WeaponHold_Rifle01.fbx"),
                asset => asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) as AnimationClip;
            Assert.That(locomotion, Is.Not.Null);
            Assert.That(hold, Is.Not.Null);
            Assert.That(hold.humanMotion, Is.True);
            layers[upper].SetOverrideMotion(locomotion, hold);
        }
        controller.layers = layers;
        float phase = animator.GetFloat(NraRifleman.LocomotionPhaseParameter);
        animator.runtimeAnimatorController = controller;
        animator.SetFloat(NraRifleman.LocomotionPhaseParameter, phase);
#else
        throw new InvalidOperationException("Coherent gait review is available only in the Unity editor.");
#endif
    }

    private static Vector3 GaitReviewCameraPosition(Transform subject, Vector3 centre, ref int side)
    {
        Vector3 offset = subject.right * side * 3.1f + Vector3.up * 0.25f;
        Vector3 alternative = -subject.right * side * 3.1f + Vector3.up * 0.25f;
        float distance = GaitCameraClearance(subject, centre, offset);
        float opposite = GaitCameraClearance(subject, centre, alternative);
        if (distance < 2.1f && opposite > distance + 0.5f)
        {
            side = -side;
            offset = alternative;
            distance = opposite;
        }
        return centre + offset.normalized * Mathf.Max(0.7f, distance - 0.12f);
    }

    private static float GaitCameraClearance(Transform subject, Vector3 centre, Vector3 offset)
    {
        float distance = offset.magnitude;
        foreach (RaycastHit hit in Physics.RaycastAll(centre, offset.normalized, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(subject)) continue;
            distance = Mathf.Min(distance, hit.distance);
        }
        return distance;
    }

    [UnityTest]
    public IEnumerator FallenGeometricSoldierAndRifleRemainVisibleWithoutBlockingOrStandingAgain()
    {
        BeginAiSimulation();
        foreach (Stance stance in new[] { Stance.Standing, Stance.Crouching, Stance.Prone })
        {
            SoldierActor actor = world.Actors[1];
            Assert.That(actor.TrySetStance(stance), Is.True);
            actor.State.TakeDamage(100);
            actor.RefreshVisuals(false);
            Transform fallen = actor.transform.Find("Fallen soldier");
            Assert.That(fallen, Is.Not.Null, "An actual dead actor must not simply disappear.");
            Assert.That(actor.GetComponent<NavMeshAgent>().enabled, Is.False);
            Assert.That(actor.GetComponent<CapsuleCollider>().enabled, Is.False);
            var bodyRenderers = new List<Renderer>();
            foreach (Renderer renderer in fallen.GetComponentsInChildren<Renderer>())
                if (renderer.enabled) bodyRenderers.Add(renderer);
            Assert.That(bodyRenderers.Count, Is.GreaterThan(0));
            Bounds bounds = bodyRenderers[0].bounds;
            foreach (Renderer renderer in bodyRenderers) bounds.Encapsulate(renderer.bounds);
            Assert.That(bounds.max.y - actor.transform.position.y, Is.LessThan(0.65f),
                "A fallen or already prone soldier must not stand or kneel back up.");
            Assert.That(Mathf.Max(bounds.size.x, bounds.size.z), Is.GreaterThan(1.45f),
                "Crouching or prone state must not vertically compress the whole fallen body's proportions.");
            Transform dropped = actor.transform.Find("Dropped rifle");
            Assert.That(dropped, Is.Not.Null);
            bool rifleVisible = false;
            foreach (Renderer renderer in dropped.GetComponentsInChildren<Renderer>())
                rifleVisible |= renderer.enabled;
            Assert.That(rifleVisible, Is.True);
            Vector3 position = fallen.position;
            Quaternion rotation = fallen.rotation;
            Quaternion rifleRotation = dropped.rotation;
            actor.SetControlled(false);
            for (int i = 0; i < 4; i++) actor.RefreshVisuals(false);
            Assert.That(Vector3.Distance(fallen.position, position), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(fallen.rotation, rotation), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(dropped.rotation, rifleRotation), Is.LessThan(0.01f),
                "Returning a dead controlled actor to AI must not raise its dropped rifle.");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")))
                SaveAiCarryView(actor, "fallen-geometric-" + stance);
            world.StartDefense();
            world.SetPause(false);
            yield return null;
        }
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator FallenGeometricPoseUsesAClearDirectionInsteadOfExtendingIntoAWall()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        actor.transform.rotation = Quaternion.identity;
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetParent(world.transform);
        wall.transform.position = actor.transform.position + Vector3.back * 0.8f + Vector3.up;
        wall.transform.localScale = new Vector3(2, 2, 0.2f);
        Physics.SyncTransforms();
        actor.State.TakeDamage(100);
        actor.RefreshVisuals(false);
        yield return null;
        Transform fallen = actor.transform.Find("Fallen soldier");
        Assert.That(fallen, Is.Not.Null);
        foreach (Renderer renderer in fallen.GetComponentsInChildren<Renderer>())
            if (renderer.enabled)
                Assert.That(renderer.bounds.Intersects(wall.GetComponent<Collider>().bounds), Is.False,
                    "A bounded alternate fall direction must avoid the adjacent real wall.");
        Assert.That(Vector3.Angle(fallen.rotation * Vector3.up, Vector3.forward), Is.LessThan(0.01f));
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator FallenSoldierFoldsItsLegsToFitInsideANarrowPhysicalEnclosure([Values(1.5f, 0.95f)] float width)
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        Assert.That(actor.TrySetStance(Stance.Prone), Is.True);
        actor.transform.rotation = Quaternion.identity;
        var walls = new List<Collider>();
        foreach (Vector3 direction in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Compact corpse enclosure";
            wall.transform.SetParent(world.transform);
            wall.transform.position = actor.transform.position +
                direction * (Mathf.Abs(direction.x) > 0 ? width * 0.5f + 0.1f : 0.85f) + Vector3.up;
            wall.transform.localScale = Mathf.Abs(direction.x) > 0 ?
                new Vector3(0.2f, 2, 1.9f) : new Vector3(width + 0.4f, 2, 0.2f);
            walls.Add(wall.GetComponent<Collider>());
        }
        Physics.SyncTransforms();
        actor.State.TakeDamage(100);
        actor.RefreshVisuals(false);
        yield return null;
        Transform fallen = actor.transform.Find("Fallen soldier");
        Bounds bounds = new Bounds();
        bool found = false;
        foreach (Renderer renderer in fallen.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
            foreach (Collider wall in walls)
                Assert.That(renderer.bounds.Intersects(wall.bounds), Is.False,
                    "When every extended pose hits a wall, genuinely folded legs must fit without scaling the soldier down.");
        }
        Assert.That(found, Is.True);
        Assert.That(bounds.size.x, Is.LessThan(width));
        Assert.That(bounds.size.z, Is.LessThan(1.5f));
        Assert.That(bounds.max.y - actor.transform.position.y, Is.LessThan(0.75f));
        Assert.That(Physics.Raycast(actor.transform.position + Vector3.up, Vector3.down,
            out RaycastHit ground, 2, 1, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(bounds.min.y - ground.point.y, Is.EqualTo(0.025f).Within(0.005f));
        Assert.That(fallen.Find("Segmented placeholder uniform").localScale, Is.EqualTo(Vector3.one));
        Transform rifle = actor.transform.Find("Dropped rifle");
        foreach (Renderer renderer in rifle.GetComponentsInChildren<Renderer>())
            if (renderer.enabled)
                foreach (Collider wall in walls) Assert.That(renderer.bounds.Intersects(wall.bounds), Is.False);
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")))
        {
            Camera camera = Camera.main;
            camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
            camera.transform.position = bounds.center + new Vector3(0.2f, 2.3f, -0.3f);
            camera.transform.LookAt(bounds.center);
            SaveRifleView("fallen-compact-enclosure-" + width.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator CompactGeometryRotatesLegSegmentsWithoutShorteningTheBodyOrBoots()
    {
        var art = (PrototypeArt)typeof(PrototypeBootstrap).GetField("art",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
        Material uniform = art.Uniform("Compact proportion fixture", Color.gray);
        GameObject root = new GameObject("Compact proportion fixture");
        root.transform.SetParent(world.transform);
        root.transform.position = new Vector3(0, 0, 300);
        Transform extended = art.CreateBody(root.transform, uniform, art.Equipment, relaxedArms: true);
        Transform compact = art.CreateBody(root.transform, uniform, art.Equipment, relaxedArms: true, foldedLegs: true);
        var extendedSegments = new List<Transform>();
        var compactSegments = new List<Transform>();
        foreach (Transform child in extended)
            if (child.name == "Uniform sleeve / trouser") extendedSegments.Add(child);
        foreach (Transform child in compact)
            if (child.name == "Uniform sleeve / trouser") compactSegments.Add(child);
        Assert.That(extendedSegments.Count, Is.EqualTo(8));
        Assert.That(compactSegments.Count, Is.EqualTo(extendedSegments.Count));
        for (int i = 0; i < extendedSegments.Count; i++)
            Assert.That(Vector3.Distance(compactSegments[i].localScale, extendedSegments[i].localScale),
                Is.LessThan(0.00001f), "Only joint positions and rotations may change, not limb length or thickness.");
        foreach (string part in new[] { "Tunic", "Belt", "Field pack", "Boot" })
            Assert.That(compact.Find(part).localScale, Is.EqualTo(extended.Find(part).localScale));
        Assert.That(Quaternion.Angle(extendedSegments[0].localRotation, compactSegments[0].localRotation),
            Is.GreaterThan(40));
        Assert.That(Quaternion.Angle(extendedSegments[1].localRotation, compactSegments[1].localRotation),
            Is.GreaterThan(120));
        UnityEngine.Object.Destroy(root);
        yield return null;
    }

    [UnityTest]
    public IEnumerator RefinedCombatRifleMatchesPhysicalShotsAndWaitsForTheReusedShoulderingPose(
        [Values(false, true)] bool opposingShooter)
    {
        BeginAiSimulation();
        world.StartDefense();
        world.enabled = false;
        world.StepSimulation(12);
        SoldierActor shooter = world.Actors[opposingShooter ? 3 : 1];
        SoldierActor target = world.Actors[opposingShooter ? 1 : 3];
        Vector3 firingPosition = world.Actors[1].transform.position;
        foreach (SoldierActor actor in world.Actors)
            if (actor != shooter && actor != target) actor.gameObject.SetActive(false);
        Assert.That(shooter.GetComponent<NavMeshAgent>().Warp(firingPosition), Is.True);
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(
            shooter.transform.position + Vector3.forward * 6), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        shooter.EnableRefinedVisual();
        Physics.SyncTransforms();
        UnityEngine.Random.InitState(1937);
        var hold = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        int shots = 0;
        int previousRounds = shooter.State.Weapon.Rounds;
        bool captured = false;
        for (int i = 0; i < 1500 && target.State.IsAlive; i++)
        {
            world.Simulation.Tick(0.02f);
            if (!shooter.Friendly) shooter.State.Tick(0.02f);
            if (!target.Friendly) target.State.Tick(0.02f);
            shooter.StepVisuals(0.02f);
            shooter.StepAi(world, hold, 0.02f);
            shooter.RefreshVisuals(false);
            Assert.That(Vector3.Distance(shooter.Muzzle,
                shooter.RefinedVisual.Rifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle)), Is.LessThan(0.001f));
            if (shooter.State.Weapon.Rounds < previousRounds)
            {
                shots++;
                Assert.That(shooter.RefinedVisual.AimBlend, Is.EqualTo(1),
                    "The visible shouldering transition must finish before the real weapon spends ammunition.");
                Assert.That(Vector3.Angle(shooter.RefinedVisual.Rifle.forward,
                    target.Eye - shooter.Muzzle), Is.LessThan(0.1f),
                    "The visible barrel must point along the physical shot, not at the old placeholder's height.");
                Assert.That(Vector3.Distance(shooter.RefinedVisual.RightHand.position,
                    shooter.RefinedVisual.RightGrip), Is.LessThan(0.025f));
                Assert.That(Vector3.Distance(shooter.RefinedVisual.LeftHand.position,
                    shooter.RefinedVisual.LeftGrip), Is.LessThan(0.025f));
                LineRenderer latest = null;
                foreach (LineRenderer trace in world.GetComponentsInChildren<LineRenderer>())
                    if (trace.name == "Shot") latest = trace;
                Assert.That(latest, Is.Not.Null);
                Assert.That(Vector3.Distance(latest.GetPosition(0), shooter.Muzzle), Is.LessThan(0.001f));
            }
            previousRounds = shooter.State.Weapon.Rounds;
            if (!captured && shooter.RefinedVisual.AimBlend == 1)
            {
                SaveAiCarryView(shooter, opposingShooter ? "refined-opposing-actual-rifle-aim" : "refined-actual-rifle-aim");
                captured = true;
            }
        }
        Assert.That(shots, Is.GreaterThan(0));
        Assert.That(target.State.IsAlive, Is.False, "Normal physical shots, including possible misses, must remain lethal.");
        Assert.That(shooter.RefinedVisual.transform.localPosition.sqrMagnitude, Is.LessThan(0.00001f));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator LivingLowStancesBendFullLengthSegmentsInsteadOfSquashingTheUniform()
    {
        var art = (PrototypeArt)typeof(PrototypeBootstrap).GetField("art",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
        Material uniform = art.Uniform("Living stance proportion fixture", Color.gray);
        GameObject root = new GameObject("Living stance proportion fixture");
        root.transform.SetParent(world.transform);
        root.transform.position = Vector3.forward * 300;
        Transform standing = art.CreateBody(root.transform, uniform, art.Equipment);
        foreach (Stance stance in new[] { Stance.Crouching, Stance.Prone })
        {
            Transform posed = art.CreateBody(root.transform, uniform, art.Equipment, stance: stance);
            Assert.That(posed.localScale, Is.EqualTo(Vector3.one));
            var originalSegments = new List<Transform>();
            var posedSegments = new List<Transform>();
            foreach (Transform child in standing)
                if (child.name == "Uniform sleeve / trouser") originalSegments.Add(child);
            foreach (Transform child in posed)
                if (child.name == "Uniform sleeve / trouser") posedSegments.Add(child);
            Assert.That(posedSegments.Count, Is.EqualTo(8));
            for (int i = 0; i < originalSegments.Count; i++)
                Assert.That(Vector3.Distance(originalSegments[i].localScale, posedSegments[i].localScale),
                    Is.LessThan(0.00001f), $"{stance}: limb {i} must retain its length and thickness.");
            foreach (string part in new[] { "Tunic", "Belt", "Field pack", "Boot", "Hand" })
                Assert.That(posed.Find(part).localScale, Is.EqualTo(standing.Find(part).localScale));
            Assert.That(Quaternion.Angle(posedSegments[0].localRotation, originalSegments[0].localRotation),
                Is.GreaterThan(35), "The lowered pelvis must be supported by bent or horizontal legs.");
            Assert.That(Quaternion.Angle(posed.Find("Tunic").localRotation, Quaternion.identity),
                Is.GreaterThan(15));
        }
        UnityEngine.Object.Destroy(root);
        yield return null;
    }

    [UnityTest]
    public IEnumerator LivingStanceMeshesStayVisibleAcrossControlAndRepeatedPoseChanges()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        actor.transform.rotation = Quaternion.identity;
        foreach (Stance stance in new[] { Stance.Crouching, Stance.Prone, Stance.Standing,
            Stance.Prone, Stance.Crouching })
        {
            Assert.That(actor.TrySetStance(stance), Is.True);
            Transform active = null;
            int activeBodies = 0;
            foreach (Transform child in actor.transform)
                if (child.name == "Segmented placeholder uniform" && child.gameObject.activeSelf)
                {
                    active = child;
                    activeBodies++;
                }
            Assert.That(activeBodies, Is.EqualTo(1));
            Assert.That(active.localScale, Is.EqualTo(Vector3.one));
            Renderer[] renderers = active.GetComponentsInChildren<Renderer>();
            bool visible = false;
            Bounds bounds = new Bounds();
            foreach (Renderer renderer in renderers)
                if (renderer.enabled)
                {
                    if (!visible) bounds = renderer.bounds;
                    else bounds.Encapsulate(renderer.bounds);
                    visible = true;
                }
            Assert.That(visible, Is.True, "Returning to a cached stance must restore its visible mesh.");
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(actor.transform.position.y - 0.01f));
            if (stance == Stance.Prone)
            {
                Assert.That(bounds.size.z, Is.GreaterThan(1.6f));
                Assert.That(bounds.max.y - actor.transform.position.y, Is.LessThan(0.66f));
            }
            actor.SetControlled(true);
            foreach (Renderer renderer in renderers) Assert.That(renderer.enabled, Is.False);
            actor.SetControlled(false);
            visible = false;
            foreach (Renderer renderer in renderers) visible |= renderer.enabled;
            Assert.That(visible, Is.True);
            SaveAiCarryView(actor, "articulated-stance-" + stance.ToString().ToLowerInvariant());
        }
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator CasualtyHandoffDoesNotAgeANewControlledCorpseByTheWholeSimulationFrame()
    {
        BeginAiSimulation();
        SoldierActor casualty = world.Controlled;
        casualty.State.TakeDamage(100);
        world.StepSimulation(10);
        Assert.That(casualty.HasFallenVisual, Is.True);
        Assert.That(casualty.FallenAge, Is.Zero,
            "Control synchronization can create the corpse before the actor loop; it still must not count the death frame.");
        world.StepSimulation(0.25f);
        Assert.That(casualty.FallenAge, Is.EqualTo(0.25));
        Assert.That(world.Controlled, Is.Not.SameAs(casualty));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FallenBodyAndRifleAvoidActualStairRisers(
        [Values(0f, 90f)] float yaw, [Values(2, 7, 12)] int step)
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        Vector3 location = new Vector3(-8, (step + 1) * 0.2f, 5 + step * 0.45f);
        Assert.That(NavMesh.SamplePosition(location, out NavMeshHit stair, 0.35f, NavMesh.AllAreas), Is.True);
        Assert.That(actor.GetComponent<NavMeshAgent>().Warp(stair.position), Is.True);
        actor.StopMoving();
        actor.transform.rotation = Quaternion.Euler(0, yaw, 0);
        Physics.SyncTransforms();
        actor.State.TakeDamage(100);
        actor.RefreshVisuals(false);
        yield return null;
        foreach (string part in new[] { "Fallen soldier", "Dropped rifle" })
        {
            Transform visual = actor.transform.Find(part);
            Assert.That(visual, Is.Not.Null);
            Bounds bounds = new Bounds();
            bool found = false;
            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            Assert.That(found, Is.True);
            Assert.That(Physics.CheckBox(bounds.center, bounds.extents, Quaternion.identity, 1,
                QueryTriggerInteraction.Ignore), Is.False, $"{part} must not penetrate real staircase risers.");
            Vector3 origin = new Vector3(bounds.center.x, actor.transform.position.y + 0.5f, bounds.center.z);
            Assert.That(Physics.Raycast(origin, Vector3.down, out RaycastHit ground, 2, 1,
                QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(bounds.min.y - ground.point.y, Is.InRange(0.02f, 0.23f),
                "A rigid placeholder may bridge only one0.2m tread, not float above several steps.");
            Vector3 contact = new Vector3(bounds.center.x, bounds.min.y - 0.025f, bounds.center.z);
            Assert.That(Physics.CheckBox(contact, new Vector3(bounds.extents.x, 0.005f, bounds.extents.z),
                Quaternion.identity, 1, QueryTriggerInteraction.Ignore), Is.True,
                "At least one actual tread must support the bottom, not merely a nearby center ray.");
        }
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")) && step == 7)
        {
            Camera camera = Camera.main;
            camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
            camera.transform.position = actor.transform.position + new Vector3(3, 2, -2.5f);
            camera.transform.LookAt(actor.transform.position + Vector3.up * 0.3f);
            SaveRifleView("fallen-stair-" + yaw.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
        }
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator FallenBodyAndDroppedRifleRestOnTheActualUpperFloor(
        [Values(Stance.Standing, Stance.Prone)] Stance stance)
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        Assert.That(NavMesh.SamplePosition(new Vector3(-8, 3.05f, 17),
            out NavMeshHit upper, 0.3f, NavMesh.AllAreas), Is.True);
        Assert.That(actor.GetComponent<NavMeshAgent>().Warp(upper.position), Is.True);
        actor.StopMoving();
        Assert.That(actor.TrySetStance(stance), Is.True);
        Physics.SyncTransforms();
        actor.State.TakeDamage(100);
        actor.RefreshVisuals(false);
        yield return null;
        foreach (string part in new[] { "Fallen soldier", "Dropped rifle" })
        {
            Transform visual = actor.transform.Find(part);
            Assert.That(visual, Is.Not.Null);
            bool found = false;
            Bounds bounds = new Bounds();
            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            Assert.That(found, Is.True);
            Vector3 origin = new Vector3(bounds.center.x, actor.transform.position.y + 0.5f, bounds.center.z);
            Assert.That(Physics.Raycast(origin, Vector3.down, out RaycastHit ground, 2, 1,
                QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(ground.point.y, Is.GreaterThan(2.8f), "The floor below the casualty is the upper slab, not ground level.");
            Assert.That(bounds.min.y - ground.point.y, Is.EqualTo(0.025f).Within(0.005f));
            Assert.That(Physics.CheckBox(bounds.center, bounds.extents, Quaternion.identity, 1,
                QueryTriggerInteraction.Ignore), Is.False, "The visual cannot penetrate the upper slab or surrounding geometry.");
        }
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")))
        {
            Camera camera = Camera.main;
            camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
            camera.transform.position = actor.transform.position + new Vector3(2.5f, 2, -2);
            camera.transform.LookAt(actor.transform.position + Vector3.up * 0.3f);
            SaveRifleView("fallen-upper-floor-" + stance);
        }
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator RejectedLastStandShotsPreserveTheFatalDirectionThroughPauseAndHandoff()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Controlled;
        actor.transform.rotation = Quaternion.identity;
        Assert.That(actor.TakeShotDamage(100, Vector3.forward), Is.True);
        Assert.That(actor.State.IsDying, Is.True);
        actor.RefreshVisuals(true);
        Assert.That(actor.HasFallenVisual, Is.False, "The existing last-shot window must not become an expired corpse early.");
        Assert.That(actor.TakeShotDamage(100, Vector3.back), Is.False);
        world.SetPause(true);
        world.StepSimulation(20);
        Assert.That(actor.State.DyingRemaining, Is.EqualTo(SoldierState.LastStandDuration));
        world.SetPause(false);
        world.StepSimulation(SoldierState.LastStandDuration);
        Assert.That(actor.HasFallenVisual, Is.True);
        Assert.That(actor.FallenAge, Is.Zero);
        Transform fallen = actor.transform.Find("Fallen soldier");
        Assert.That(Vector3.Dot(fallen.rotation * Vector3.up, Vector3.forward), Is.GreaterThan(0.99f),
            "A rejected hit during last stand must not replace the accepted fatal shot direction.");
        Quaternion rotation = fallen.rotation;
        world.StepSimulation(3);
        Assert.That(world.Controlled, Is.Not.SameAs(actor));
        Assert.That(Quaternion.Angle(fallen.rotation, rotation), Is.LessThan(0.01f));
        Assert.That(actor.TakeShotDamage(100, Vector3.right), Is.False);
        actor.RefreshVisuals(false);
        Assert.That(Quaternion.Angle(fallen.rotation, rotation), Is.LessThan(0.01f));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FallenLifetimeFreezesDuringPauseAndDoesNotExpireBelowTheBudget()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[3];
        actor.State.TakeDamage(100);
        world.StepSimulation(0.02f);
        Assert.That(actor.HasFallenVisual, Is.True);
        Assert.That(actor.FallenAge, Is.Zero, "The death frame must not charge its full duration to a newly created corpse.");
        world.StepSimulation(179.9f);
        world.SetPause(true);
        double age = actor.FallenAge;
        world.StepSimulation(500);
        yield return new WaitForSecondsRealtime(0.1f);
        Assert.That(actor.FallenAge, Is.EqualTo(age));
        Assert.That(actor.HasFallenVisual, Is.True);
        world.SetPause(false);
        world.StepSimulation(1);
        Assert.That(actor.FallenAge, Is.GreaterThan(180));
        Assert.That(actor.HasFallenVisual, Is.True,
            "Age alone does not delete a body when there are fewer than120.");
        Assert.That(world.LivingEnemies, Is.EqualTo(2));
        Transform fallen = actor.transform.Find("Fallen soldier");
        Transform dropped = actor.transform.Find("Dropped rifle");
        world.StartDefense();
        yield return null;
        Assert.That(fallen == null && dropped == null, Is.True, "A new encounter clears both corpse and rifle.");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator CorpseBudgetKeepsYoungBodiesAndRemovesOnlyTheOldestEligibleVisuals()
    {
        BeginAiSimulation();
        SoldierActor oldest = world.Actors[3];
        oldest.State.TakeDamage(100);
        world.StepSimulation(0.02f);
        world.StepSimulation(179.5f);
        var actors = (List<SoldierActor>)typeof(PrototypeBootstrap).GetField("actors",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
        var art = (PrototypeArt)typeof(PrototypeBootstrap).GetField("art",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
        var uniform = (Material)typeof(PrototypeBootstrap).GetField("enemyUniform",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
        var equipment = (Material)typeof(PrototypeBootstrap).GetField("equipment",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
        var young = new List<SoldierActor>();
        for (int i = 0; i < 121; i++)
        {
            GameObject item = new GameObject("Budget casualty " + i);
            item.transform.SetParent(world.transform);
            item.transform.position = world.Actors[1].transform.position;
            SoldierActor actor = item.AddComponent<SoldierActor>();
            actor.Initialize(item.name, false, uniform, equipment, art);
            actor.SetNavigationPriority(60);
            actor.State.TakeDamage(100);
            actor.RefreshVisuals(false);
            actors.Add(actor);
            young.Add(actor);
        }
        world.StepSimulation(0.25f);
        Assert.That(oldest.HasFallenVisual, Is.True);
        Assert.That(oldest.FallenAge, Is.EqualTo(179.75));
        foreach (SoldierActor actor in young) Assert.That(actor.HasFallenVisual, Is.True);
        world.StepSimulation(0.25f);
        Assert.That(oldest.FallenAge, Is.EqualTo(180), "Removal is eligible at exactly180 simulation seconds.");
        Assert.That(oldest.HasFallenVisual, Is.False);
        foreach (SoldierActor actor in young) Assert.That(actor.HasFallenVisual, Is.True,
            "The count may exceed120 until a young body actually becomes eligible.");
        world.StepSimulation(180);
        int remaining = 0;
        foreach (SoldierActor actor in young) if (actor.HasFallenVisual) remaining++;
        Assert.That(remaining, Is.EqualTo(120));
        Assert.That(young[0].HasFallenVisual, Is.False, "Equal-age casualties use encounter order as an oldest-first tie break.");
        foreach (SoldierActor actor in actors) actor.RefreshVisuals(actor == world.Controlled);
        Assert.That(oldest.HasFallenVisual, Is.False, "Refreshing a dead actor must not recreate an expired visual.");
        Assert.That(world.LivingEnemies, Is.EqualTo(2));
        TestContext.WriteLine($"Corpse budget: youngest retained before180s, oldest removed, remaining={remaining}");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator HandoffKeepsTheActorAndItsReload()
    {
        SoldierActor old = world.Controlled;
        old.State.Weapon.Fire();
        old.State.Weapon.RequestReload();
        world.Simulation.SetPaused(false);
        Assert.That(world.TryCycleControl(), Is.True);
        world.Simulation.Tick(1);
        Assert.That(old.State.Weapon.ReloadRemaining, Is.EqualTo(2.85f).Within(0.001f));
        world.Simulation.SetPaused(true);
        yield return null;
        Assert.That(world.Controlled, Is.Not.SameAs(old));
        Assert.That(old.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(old.State.IsPlayerControlled, Is.False);
    }

    [UnityTest]
    public IEnumerator CasualtyHandoffKeepsTheNearestActualActorAndLocksTheWholeTransition()
    {
        BeginAiSimulation();
        SoldierActor old = world.Controlled;
        SoldierActor nearest = world.Actors[2];
        Assert.That(world.Actors[1].GetComponent<NavMeshAgent>().Warp(old.transform.position + Vector3.right * 8), Is.True);
        Assert.That(nearest.GetComponent<NavMeshAgent>().Warp(old.transform.position + Vector3.right * 1.5f), Is.True);
        old.State.TakeDamage(100);
        world.StepSimulation(SoldierState.LastStandDuration);
        nearest.State.TakeDamage(40);
        nearest.State.IsSprinting = true;
        nearest.State.Tick(2);
        Assert.That(nearest.TrySetStance(Stance.Crouching), Is.True);
        nearest.Pitch = -10;
        nearest.State.Weapon.Fire();
        nearest.State.Weapon.RequestReload();
        float stamina = nearest.State.Stamina;
        world.Feedback.Damage();
        Assert.That(world.TryCycleControl(), Is.False);
        world.StepSimulation(0.3f);
        Assert.That(world.Controlled, Is.SameAs(old));
        Assert.That(world.TryFireControlled(), Is.Null);
        world.StepSimulation(0.3f);
        Assert.That(world.Controlled, Is.SameAs(nearest));
        Assert.That(old.State.IsPlayerControlled, Is.False);
        Assert.That(nearest.State.Health, Is.EqualTo(60));
        Assert.That(nearest.State.Stamina, Is.EqualTo(stamina).Within(0.001f));
        Assert.That(nearest.State.Stance, Is.EqualTo(Stance.Crouching));
        Assert.That(nearest.Pitch, Is.EqualTo(-10));
        Assert.That(nearest.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(nearest.State.Weapon.CycleRemaining, Is.EqualTo(0.05f).Within(0.001f));
        Assert.That(world.Feedback.ShowingDamage, Is.False);
        world.AimRifle(true);
        Assert.That(world.IsAiming, Is.False);
        Assert.That(world.TryCycleControl(), Is.False);
        Assert.That(world.TryFireControlled(), Is.Null);
        Assert.That(world.Simulation.ReloadControlled(), Is.Null);
        world.StepSimulation(2.29f);
        Assert.That(world.Simulation.InputLocked, Is.True);
        Assert.That(nearest.State.Weapon.IsReloading, Is.True);
        world.StepSimulation(0.02f);
        Assert.That(world.Simulation.InputLocked, Is.False);
        Assert.That(nearest.State.Weapon.ReloadRemaining, Is.EqualTo(0.94f).Within(0.002f));
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.Controlled, Is.SameAs(world.Actors[1]),
            "Manual Y still follows roster order, wrapping past the dead member.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ActualSprintRequiresRecoveryBeforeAimingOrSpendingTheNextRound()
    {
        BeginAiSimulation();
        world.StepSimulation(0.5f);
        SoldierActor soldier = world.Controlled;
        Vector3 start = soldier.transform.position;
        soldier.State.IsSprinting = true;
        soldier.MovePlayer(Vector3.forward, 4.1f, 0.1f);
        Assert.That(Vector3.Distance(start, soldier.transform.position), Is.GreaterThan(0.01f),
            "Recovery must be tested after actual sprint displacement.");
        world.StepSimulation(0.02f);
        soldier.StopMoving();
        Assert.That(world.TryFireControlled(), Is.Null,
            "Releasing sprint must not bypass the 0.45-second weapon recovery.");
        Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(5));
        world.AimRifle(true);
        Assert.That(world.IsAiming, Is.False);
        SaveRifleView("sprint-recovery-lowered");
        world.SetPause(true);
        world.StepSimulation(20);
        Assert.That(world.TryFireControlled(), Is.Null);
        world.SetPause(false);
        world.StepSimulation(0.44f);
        world.AimRifle(true);
        Assert.That(world.IsAiming, Is.False);
        Assert.That(world.TryFireControlled(), Is.Null);
        SaveRifleView("sprint-recovery-almost-ready");
        world.StepSimulation(0.011f);
        world.AimRifle(true);
        Assert.That(world.IsAiming, Is.True);
        SaveRifleView("sprint-recovery-ready");
        Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(4));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ChineseCombatNamesAndLiveRestrictionsFitTheirHudPanels()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        PrototypeHud hud = world.GetComponent<PrototypeHud>();
        Font font = (Font)typeof(PrototypeHud).GetField("font", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(hud);
        Assert.That(font, Is.Not.Null);
        SoldierActor target = world.Actors[3];
        world.ResolveShot(world.Controlled, target.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(1));
        var feed = new GUIStyle { font = font, fontSize = 14 };
        foreach (KillFeedEntry entry in world.KillFeed.Entries)
        {
            foreach (string text in new[] { entry.Attacker, entry.Victim })
            {
                foreach (char character in text)
                    Assert.That(font.HasCharacter(character), Is.True, "Missing combat glyph: " + character);
                Assert.That(feed.CalcSize(new GUIContent(text)).x, Is.LessThanOrEqualTo(104),
                    "The real combat attribution must fit rather than clipping off the soldier identity.");
            }
        }
        world.Controlled.State.IsSprinting = true;
        world.Controlled.MovePlayer(Vector3.forward, 4.1f, 0.1f);
        world.StepSimulation(0.02f);
        world.Controlled.StopMoving();
        world.AimRifle(true);
        string restriction = world.ShotRestriction;
        Assert.That(restriction, Is.Not.Empty);
        foreach (char character in restriction)
            Assert.That(font.HasCharacter(character), Is.True, "Missing restriction glyph: " + character);
        Assert.That(new GUIStyle { font = font, fontSize = 17 }.CalcSize(new GUIContent(restriction)).x,
            Is.LessThanOrEqualTo(324), "The live recovery countdown must fit its center-screen panel.");
        Assert.That(new GUIStyle { font = font, fontSize = 25 }.CalcHeight(
            new GUIContent("山河 | 仓库战斗切片"), 430), Is.LessThanOrEqualTo(42),
            "The bundled Chinese font needs its full line height, not the former Latin title rectangle.");
        Assert.That(feed.CalcHeight(new GUIContent("白：玩家 | 绿：队员\n红：敌军 | 蓝：据点"), 200),
            Is.LessThanOrEqualTo(48), "Both map legend lines must remain inside the expanded map panel.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator CKeySlowWalkRecoveryFollowsActualInputAndAimPrecedence()
    {
        BeginAiSimulation();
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
            SoldierActor soldier = world.Controlled;
            soldier.State.IsSprinting = true;
            soldier.MovePlayer(Vector3.forward, 4.1f, 0.1f);
            world.StepSimulation(3);
            soldier.StopMoving();
            world.StepSimulation(1.4f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.C, Key.LeftShift));
            yield return null;
            float stamina = soldier.State.Stamina;
            Vector3 start = soldier.transform.position;
            float elapsed = 0;
            while (elapsed < 0.8f)
            {
                readInput.Invoke(world, new object[] { keyboard, mouse });
                Assert.That(soldier.State.IsMoving, Is.True);
                Assert.That(soldier.State.IsSlowWalking, Is.True);
                Assert.That(soldier.State.IsSprinting, Is.False, "C must take precedence over a held Shift.");
                world.StepSimulation(Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.That(Vector3.Distance(start, soldier.transform.position), Is.GreaterThan(0.8f));
            Assert.That(soldier.State.Stamina - stamina, Is.EqualTo(14 * elapsed).Within(0.01f));
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 2 });
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.IsAiming, Is.True);
            Assert.That(soldier.State.IsSlowWalking, Is.False, "ADS takes precedence over C, even while both are held.");
            stamina = soldier.State.Stamina;
            world.StepSimulation(Time.deltaTime);
            Assert.That(soldier.State.Stamina - stamina, Is.EqualTo(6.5f * Time.deltaTime).Within(0.001f));
            world.SetPause(true);
            world.SetPause(false);
            start = soldier.transform.position;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(Vector3.Distance(start, soldier.transform.position), Is.LessThan(0.001f),
                "Resuming must still require neutral movement/mouse input.");
            Assert.That(soldier.State.IsSlowWalking, Is.False);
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
    public IEnumerator ShiftReportsBlockedStandingAndResumesFromBothLowPosturesWhenClear()
    {
        BeginAiSimulation();
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        MethodInfo readInput = typeof(PrototypeBootstrap).GetMethod("ReadPlayerInput",
            BindingFlags.Instance | BindingFlags.NonPublic);
        GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ceiling.transform.SetParent(world.transform);
        ceiling.transform.localScale = new Vector3(3, 0.2f, 3);
        ceiling.SetActive(false);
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
            SoldierActor soldier = world.Controlled;
            foreach (Stance low in new[] { Stance.Crouching, Stance.Prone })
            {
                soldier.StopMoving();
                Assert.That(soldier.TrySetStance(low), Is.True);
                ceiling.transform.position = soldier.transform.position + Vector3.up * 1.55f;
                ceiling.SetActive(true);
                Physics.SyncTransforms();
                Assert.That(soldier.TrySetStance(Stance.Standing), Is.False, "The real ceiling must block standing.");
                float stamina = soldier.State.Stamina;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
                yield return null;
                readInput.Invoke(world, new object[] { keyboard, mouse });
                Assert.That(soldier.State.Stance, Is.EqualTo(low));
                Assert.That(soldier.State.IsSprinting, Is.False);
                Assert.That(world.Notification, Is.EqualTo("上方空间不足，暂时无法站起冲刺"));
                world.StepSimulation(0.1f);
                Assert.That(soldier.State.Stamina, Is.EqualTo(stamina).Within(0.001f));
                ceiling.SetActive(false);
                Physics.SyncTransforms();
                yield return null;
                readInput.Invoke(world, new object[] { keyboard, mouse });
                Assert.That(soldier.State.Stance, Is.EqualTo(Stance.Standing));
                Assert.That(soldier.State.IsSprinting, Is.True,
                    "Holding the same valid sprint input must recover once standing is physically clear.");
                world.StepSimulation(0.1f);
                Assert.That(soldier.State.Stamina, Is.LessThan(stamina));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                readInput.Invoke(world, new object[] { keyboard, mouse });
            }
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
    public IEnumerator MouseDeltaUsesSavedSensitivityAndIndependentAimMultiplier()
    {
        BeginAiSimulation();
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        MethodInfo readInput = typeof(PrototypeBootstrap).GetMethod("ReadPlayerInput",
            BindingFlags.Instance | BindingFlags.NonPublic);
        string path = Path.Combine(Path.GetTempPath(), "shanhe-input-controls-" + Guid.NewGuid().ToString("N") + ".json");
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
            var store = new ControlSettingsStore(path);
            world.ConfigureControls(store);
            foreach (LookPreferences preferences in new[] { LookPreferences.Default,
                new LookPreferences(300, 25), new LookPreferences(25, 300) })
            {
                Assert.That(store.Apply(preferences), Is.True, store.Error);
                foreach (bool aim in new[] { false, true })
                {
                    world.Controlled.transform.rotation = Quaternion.identity;
                    InputSystem.QueueStateEvent(mouse, new MouseState { buttons = (ushort)(aim ? 2 : 0),
                        delta = new Vector2(100, 0) });
                    yield return null;
                    readInput.Invoke(world, new object[] { keyboard, mouse });
                    Assert.That(world.IsAiming, Is.EqualTo(aim), "The sensitivity test requires an unobstructed actual ADS pose.");
                    float expected = 0.0022f * Mathf.Rad2Deg * (aim ? 0.6f * preferences.AimPercent : preferences.LookPercent);
                    Assert.That(Mathf.DeltaAngle(0, world.Controlled.transform.eulerAngles.y),
                        Is.EqualTo(expected).Within(0.005f));
                }
            }
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [UnityTest]
    public IEnumerator DyingInputKeepsLookButCannotMoveChangePostureOrReload()
    {
        BeginAiSimulation();
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        MethodInfo readInput = typeof(PrototypeBootstrap).GetMethod("ReadPlayerInput",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(readInput, Is.Not.Null);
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
            world.StepSimulation(0.5f);

            SoldierActor soldier = world.Controlled;
            Vector3 position = soldier.transform.position;
            float pitch = soldier.Pitch;
            Quaternion rotation = soldier.transform.rotation;
            soldier.State.TakeDamage(100);
            InputSystem.QueueStateEvent(keyboard,
                new KeyboardState(Key.W, Key.LeftShift, Key.LeftCtrl, Key.Z, Key.R, Key.X, Key.F));
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(30, 20) });
            yield return null;
            Assert.That(keyboard.wKey.isPressed, Is.True);
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(soldier.Pitch, Is.Not.EqualTo(pitch));
            Assert.That(Quaternion.Angle(rotation, soldier.transform.rotation), Is.GreaterThan(1));
            Assert.That(Vector3.Distance(position, soldier.transform.position), Is.LessThan(0.001f));
            Assert.That(soldier.State.Stance, Is.EqualTo(Stance.Standing));
            Assert.That(soldier.State.IsMoving, Is.False);
            Assert.That(soldier.State.IsSprinting, Is.False);
            Assert.That(soldier.State.Weapon.IsReloading, Is.False);
            Assert.That(soldier.State.LastShotAvailable, Is.True);
            Assert.That(world.TryCycleControl(), Is.False);
            world.StartShowcase();
            Assert.That(world.ShowcaseView, Is.False);
            soldier.MovePlayer(Vector3.forward, 4, 1);
            Assert.That(Vector3.Distance(position, soldier.GetComponent<NavMeshAgent>().nextPosition),
                Is.LessThan(0.001f));
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 1 });
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(4));
            Assert.That(soldier.State.LastShotAvailable, Is.False);
            world.StepSimulation(0.66f);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 1 });
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(4));
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
            world.SetPause(true);
        }
    }

    [UnityTest]
    public IEnumerator ObstructedLastShotIsNotSpentAndOnlyOneActualShotCanFire()
    {
        BeginAiSimulation();
        world.StepSimulation(0.5f);
        SoldierActor soldier = world.Controlled;
        soldier.State.TakeDamage(100);
        GameObject obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            obstruction.transform.position = soldier.Eye + soldier.transform.forward * 0.3f;
            obstruction.transform.localScale = new Vector3(3, 3, 0.1f);
            Physics.SyncTransforms();
            Assert.That(world.TryFireControlled(), Is.Null);
            Assert.That(world.MuzzleBlocked, Is.True);
            Assert.That(soldier.State.LastShotAvailable, Is.True);
            Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(5));
            float remaining = soldier.State.DyingRemaining;
            world.SetPause(true);
            world.StepSimulation(10);
            Assert.That(soldier.State.DyingRemaining, Is.EqualTo(remaining));
            world.SetPause(false);

            obstruction.SetActive(false);
            Physics.SyncTransforms();
            Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
            Assert.That(soldier.State.LastShotAvailable, Is.False);
            Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(4));
            world.StepSimulation(0.66f);
            Assert.That(soldier.State.Weapon.IsCycling, Is.False);
            Assert.That(soldier.State.IsDying, Is.True);
            Assert.That(world.TryFireControlled(), Is.Null);
            Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(4));
        }
        finally
        {
            UnityEngine.Object.Destroy(obstruction);
            world.SetPause(true);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator FatalWoundCancelsReloadAndRestoresExistingRoundsForTheLastShot()
    {
        BeginAiSimulation();
        try
        {
            world.StepSimulation(0.5f);
            SoldierActor soldier = world.Controlled;
            Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
            world.StepSimulation(WeaponState.CycleDuration);
            Assert.That(world.Simulation.ReloadControlled(), Is.EqualTo(WeaponResult.Accepted));
            world.AimRifle(true);
            Assert.That(world.IsAiming, Is.False);
            Assert.That(soldier.State.Weapon.IsReloading, Is.True);

            soldier.State.TakeDamage(100);
            world.AimRifle(true);
            Assert.That(soldier.State.Weapon.IsReloading, Is.False);
            Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(4));
            Assert.That(world.IsAiming, Is.True);
            Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
            Assert.That(soldier.State.Weapon.Rounds, Is.EqualTo(3));
            world.StepSimulation(0.66f);
            Assert.That(soldier.State.Weapon.IsReloading, Is.False);
            Assert.That(world.TryFireControlled(), Is.Null);
        }
        finally
        {
            world.SetPause(true);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator RepeatedShotDuringLastStandDoesNotReportNewDamage()
    {
        BeginAiSimulation();
        SoldierActor casualty = world.Controlled;
        casualty.State.TakeDamage(100);
        world.Feedback.ResetControl();
        string notification = world.Notification;
        Physics.SyncTransforms();
        world.ResolveShot(world.Actors[3], casualty.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(casualty.State.Health, Is.Zero);
        Assert.That(casualty.State.DyingRemaining, Is.EqualTo(SoldierState.LastStandDuration));
        Assert.That(world.Feedback.ShowingDamage, Is.False);
        Assert.That(world.Feedback.ShowingHit, Is.False);
        Assert.That(world.Notification, Is.EqualTo(notification));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SquadLossFinishesTheTransitionBeforeOpeningTheDefenseResult()
    {
        BeginAiSimulation();
        world.StartDefense();
        foreach (SoldierActor actor in world.Actors) actor.State.TakeDamage(100);
        world.StartShowcase();
        Assert.That(world.ShowcaseView, Is.False, "Scene viewing must not bypass the last stand.");
        world.StepSimulation(SoldierState.LastStandDuration);
        world.StepSimulation(0.1f);
        Assert.That(world.Mission.Failure, Is.EqualTo(DefenseFailure.SquadLost));
        Assert.That(world.Simulation.IsHandoffActive, Is.True);
        Assert.That(world.Simulation.Paused, Is.False);
        world.StartShowcase();
        Assert.That(world.ShowcaseView, Is.False, "Scene viewing must not bypass the casualty handoff.");
        world.SetPause(true);
        world.StepSimulation(20);
        Assert.That(world.Simulation.HandoffElapsed, Is.EqualTo(0.1f).Within(0.001f));
        world.SetPause(false);
        Assert.That(world.Simulation.Paused, Is.False, "Pausing a finished drill must not strand an active handoff.");
        world.StepSimulation(0.5f);
        Assert.That(world.Controlled, Is.Null);
        Assert.That(world.Simulation.Paused, Is.False);
        world.StepSimulation(2.29f);
        Assert.That(world.Simulation.Paused, Is.False);
        world.StepSimulation(0.02f);
        Assert.That(world.Simulation.IsHandoffActive, Is.False);
        Assert.That(world.Simulation.Paused, Is.True);
        double elapsed = world.Simulation.Elapsed;
        world.SetPause(false);
        world.StepSimulation(10);
        Assert.That(world.Simulation.Elapsed, Is.EqualTo(elapsed));
        world.StartShowcase();
        Assert.That(world.ShowcaseView, Is.True,
            "The result's scene-view button must work once the squad-loss handoff has finished.");
        Assert.That(world.Simulation.Paused, Is.True);
        world.EndShowcase();
        Assert.That(world.ShowcaseView, Is.False);
        Assert.That(world.Simulation.Paused, Is.True);
        Assert.That(world.Controlled, Is.Null);
        world.StartShowcase();
        world.StartDefense();
        Assert.That(world.ShowcaseView, Is.False);
        Assert.That(world.Simulation.LastCasualty, Is.Null);
        Assert.That(world.Simulation.InputLocked, Is.False);
        Assert.That(world.Controlled.State.Health, Is.EqualTo(100));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AttackersKeepAdvancingDuringTheBlackMemorial()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        SoldierActor attacker = world.Actors[3];
        Vector3 before = attacker.transform.position;
        double started = world.Simulation.Elapsed;
        world.Controlled.State.TakeDamage(100);
        world.StepSimulation(0.02f);
        yield return AdvanceUntil(() => world.Simulation.IsHandoffActive &&
            world.Simulation.HandoffElapsed >= 1.6f, 4);
        Assert.That(world.Simulation.IsHandoffActive, Is.True);
        Assert.That(world.Simulation.HandoffOpacity, Is.EqualTo(1));
        Assert.That(world.Simulation.Paused, Is.False);
        Assert.That(world.Simulation.Elapsed - started, Is.GreaterThanOrEqualTo(1.6));
        Assert.That(Vector3.Distance(before, attacker.transform.position), Is.GreaterThan(0.2f),
            "The black memorial must not freeze the actual enemy agents.");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator SceneViewShortcutWorksAfterTheLastCasualtyFinishes()
    {
        BeginAiSimulation();
        world.StartDefense();
        foreach (SoldierActor actor in world.Actors) actor.State.TakeDamage(100);
        world.StepSimulation(SoldierState.LastStandDuration);
        world.StepSimulation(SquadSimulation.HandoffDuration + 0.01f);
        Assert.That(world.Controlled, Is.Null);
        Assert.That(world.Simulation.IsCasualtyActive, Is.False);
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            InputSystem.EnableDevice(mouse);
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            world.enabled = true;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F2));
            yield return null;
            Assert.That(world.ShowcaseView, Is.True,
                "The advertised F2 shortcut must match the result button when no soldier survives.");
            Assert.That(world.Simulation.Paused, Is.True);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F2));
            yield return null;
            Assert.That(world.ShowcaseView, Is.False);
            Assert.That(world.Simulation.Paused, Is.True);
        }
        finally
        {
            world.enabled = false;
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
    public IEnumerator ScriptedPlayerDefendsAllThreeWavesUsingRealMouseShotsAndReloads()
    {
        BeginAiSimulation();
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        MethodInfo readInput = typeof(PrototypeBootstrap).GetMethod("ReadPlayerInput",
            BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo lateUpdate = typeof(PrototypeBootstrap).GetMethod("LateUpdate",
            BindingFlags.Instance | BindingFlags.NonPublic);
        int shots = 0;
        int playerKills = 0;
        int reloadStarts = 0;
        int reloadFinishes = 0;
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            InputSystem.EnableDevice(mouse);
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            UnityEngine.Random.InitState(1937);
            world.StartDefense();
            Time.timeScale = 2;
            SoldierActor previousActor = null;
            bool neutral = true;
            bool fireHeld = false;
            DefensePhase previousPhase = world.Mission.Phase;
            float deadline = Time.realtimeSinceStartup + 115;
            while ((!world.Mission.Finished || world.Simulation.IsCasualtyActive) &&
                Time.realtimeSinceStartup < deadline)
            {
                SoldierActor actor = world.Controlled;
                if (actor != previousActor)
                {
                    neutral = true;
                    previousActor = actor;
                    TestContext.WriteLine($"CONTROL t={world.Mission.Elapsed:F2} actor={actor?.State.Name}");
                }
                SoldierActor target = null;
                Vector3 targetPoint = Vector3.zero;
                float nearest = float.PositiveInfinity;
                if (actor != null && !world.Simulation.InputLocked)
                    foreach (SoldierActor candidate in world.Actors)
                    {
                        if (candidate.Friendly || !candidate.State.IsAlive) continue;
                        Vector3 point = candidate.Eye - Vector3.up * 0.1f;
                        Vector3 sight = point - actor.Eye;
                        if (sight.magnitude > 75 || sight.sqrMagnitude >= nearest) continue;
                        if (!Physics.Raycast(actor.Eye, sight.normalized, out RaycastHit visible,
                            sight.magnitude + 0.1f, ~0, QueryTriggerInteraction.Ignore) ||
                            visible.collider.GetComponentInParent<SoldierActor>() != candidate) continue;
                        nearest = sight.sqrMagnitude;
                        target = candidate;
                        targetPoint = point;
                    }
                Vector2 pixels = Vector2.zero;
                bool fire = false;
                bool reload = false;
                if (!neutral && actor != null && !world.Simulation.InputLocked)
                {
                    WeaponState weapon = actor.State.Weapon;
                    reload = world.Mission.Phase == DefensePhase.Regrouping &&
                        weapon.Rounds < WeaponState.Capacity && !weapon.IsReloading && !weapon.ReloadQueued;
                    if (target != null)
                    {
                        Vector3 sight = targetPoint - actor.Eye;
                        float yaw = Mathf.Atan2(sight.x, sight.z) * Mathf.Rad2Deg;
                        float pitch = -Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg;
                        float yawChange = Mathf.DeltaAngle(actor.transform.eulerAngles.y, yaw);
                        float pitchChange = pitch - actor.Pitch;
                        bool aiming = !weapon.IsReloading && !actor.State.IsSprinting &&
                            actor.State.SprintRecoveryRemaining <= 0 && !world.MuzzleBlocked;
                        float sensitivity = (world.Controls?.Current ?? LookPreferences.Default).DegreesPerPixel(aiming);
                        pixels = new Vector2(yawChange, -pitchChange) / sensitivity;
                        fire = !fireHeld && !weapon.IsCycling && !weapon.IsReloading &&
                            weapon.Rounds > 0 && Mathf.Abs(yawChange) < 0.8f && Mathf.Abs(pitchChange) < 0.8f;
                    }
                }
                var mouseState = new MouseState { delta = pixels }
                    .WithButton(MouseButton.Right, !neutral)
                    .WithButton(MouseButton.Left, fire);
                InputSystem.QueueStateEvent(keyboard, reload ? new KeyboardState(Key.R) : new KeyboardState());
                InputSystem.QueueStateEvent(mouse, mouseState);
                yield return null;
                int rounds = actor == null ? 0 : actor.State.Weapon.Rounds;
                bool reloading = actor != null && actor.State.Weapon.IsReloading;
                int targetHealth = target == null ? 0 : target.State.Health;
                if (actor != null && !world.Simulation.InputLocked)
                {
                    readInput.Invoke(world, new object[] { keyboard, mouse });
                    neutral = false;
                    if (actor.State.Weapon.Rounds < rounds)
                    {
                        shots++;
                        Assert.That(actor.State.Weapon.Rounds, Is.EqualTo(rounds - 1));
                        Assert.That(actor.State.Weapon.CycleRemaining, Is.EqualTo(WeaponState.CycleDuration));
                        LineRenderer trace = world.transform.GetChild(world.transform.childCount - 1)
                            .GetComponent<LineRenderer>();
                        Assert.That(trace, Is.Not.Null, "An accepted input shot must produce the real muzzle trace.");
                        Assert.That(Vector3.Distance(trace.GetPosition(0), world.PlayerMuzzle), Is.LessThan(0.001f));
                        if (target != null && targetHealth > 0 && !target.State.IsAlive) playerKills++;
                        TestContext.WriteLine($"INPUT SHOT t={world.Mission.Elapsed:F2} wave={world.Mission.CurrentWave}" +
                            $" rounds={rounds}->{actor.State.Weapon.Rounds} target={target?.State.Name}" +
                            $" health={targetHealth}->{target?.State.Health} start={trace.GetPosition(0)} end={trace.GetPosition(1)}");
                    }
                }
                fireHeld = fire;
                world.StepSimulation(Time.deltaTime);
                lateUpdate.Invoke(world, null);
                if (actor != null)
                {
                    if (!reloading && actor.State.Weapon.IsReloading)
                    {
                        reloadStarts++;
                        TestContext.WriteLine($"RELOAD START t={world.Mission.Elapsed:F2}" +
                            $" actor={actor.State.Name} rounds={actor.State.Weapon.Rounds}");
                    }
                    if (reloading && !actor.State.Weapon.IsReloading &&
                        actor.State.Weapon.Rounds == WeaponState.Capacity)
                    {
                        reloadFinishes++;
                        TestContext.WriteLine($"RELOAD COMPLETE t={world.Mission.Elapsed:F2} actor={actor.State.Name}");
                    }
                }
                if (world.Mission.Phase != previousPhase)
                {
                    TestContext.WriteLine($"MISSION t={world.Mission.Elapsed:F2} wave={world.Mission.CurrentWave}" +
                        $" {previousPhase}->{world.Mission.Phase} enemiesLost={world.EnemyCasualties}" +
                        $" friends={world.LivingFriends}");
                    previousPhase = world.Mission.Phase;
                }
            }
            TestContext.WriteLine($"SCRIPTED INPUT RESULT phase={world.Mission.Phase} failure={world.Mission.Failure}" +
                $" t={world.Mission.Elapsed:F2} wave={world.Mission.CurrentWave} shots={shots} playerKills={playerKills}" +
                $" reloads={reloadStarts}/{reloadFinishes} enemiesLost={world.EnemyCasualties} friends={world.LivingFriends}");
            Assert.That(world.Mission.Phase, Is.EqualTo(DefensePhase.Won),
                "This scenario uses normal spawns, damage, weapons and navigation; no actor is warped or directly damaged.");
            Assert.That(world.Mission.CurrentWave, Is.EqualTo(3));
            Assert.That(world.EnemyCasualties, Is.EqualTo(12));
            Assert.That(shots, Is.GreaterThan(0));
            Assert.That(playerKills, Is.GreaterThan(0));
            Assert.That(reloadStarts, Is.GreaterThan(0));
            Assert.That(reloadFinishes, Is.GreaterThan(0));
            Assert.That(world.Simulation.Paused, Is.True);
            var casualtyVisuals = new List<Transform>();
            foreach (SoldierActor casualty in world.Actors)
            {
                if (casualty.Friendly) continue;
                Assert.That(casualty.State.IsAlive, Is.False);
                Assert.That(casualty.HasFallenVisual, Is.True,
                    "Normal player and AI shots must leave each actual battlefield casualty visible.");
                Assert.That(casualty.GetComponent<NavMeshAgent>().enabled, Is.False);
                foreach (Collider collider in casualty.GetComponentsInChildren<Collider>())
                    Assert.That(collider.enabled, Is.False, "A fallen body or gun cannot block later physical shots.");
                Transform fallen = casualty.transform.Find("Fallen soldier");
                Transform dropped = casualty.transform.Find("Dropped rifle");
                Assert.That(fallen, Is.Not.Null);
                Assert.That(dropped, Is.Not.Null);
                casualtyVisuals.Add(fallen);
                casualtyVisuals.Add(dropped);
            }
            Assert.That(casualtyVisuals.Count, Is.EqualTo(24));
            TestContext.WriteLine("CASUALTY INTEGRATION: all12 normal-shot corpses and rifles visible; no active colliders or agents.");
            world.StartShowcase();
            Assert.That(world.ShowcaseView, Is.True);
            world.EndShowcase();
            Assert.That(world.Simulation.Paused, Is.True);
            world.Restart();
            Assert.That(world.Mission.Phase, Is.EqualTo(DefensePhase.Preparing));
            Assert.That(world.Mission.Elapsed, Is.Zero);
            Assert.That(world.EnemyCasualties, Is.Zero);
            Assert.That(world.LivingFriends, Is.EqualTo(3));
            Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
            yield return null;
            foreach (Transform casualtyVisual in casualtyVisuals)
                Assert.That(casualtyVisual == null, Is.True, "Normal result restart must destroy the previous battlefield visuals.");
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
    public IEnumerator SandboxSquadLossReleasesTheMouseAfterTheTransition()
    {
        BeginAiSimulation();
        foreach (SoldierActor actor in world.Actors)
            if (actor.Friendly) actor.State.TakeDamage(100);
        world.StepSimulation(SoldierState.LastStandDuration + 2.91f);
        Assert.That(world.Controlled, Is.Null);
        Assert.That(world.Simulation.IsHandoffActive, Is.False);
        Assert.That(world.Simulation.Paused, Is.True);
        Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
        yield return null;
    }

    [UnityTest]
    public IEnumerator SlowWalkRecoveryRequiresTheActualGaitAndCannotSkipBraking()
    {
        BeginAiSimulation();
        SoldierActor soldier = world.Controlled;
        soldier.State.IsSprinting = true;
        soldier.MovePlayer(Vector3.forward, 4.1f, 0.1f);
        world.StepSimulation(3);
        soldier.StopMoving();
        world.StepSimulation(1.4f);
        float before = soldier.State.Stamina;
        soldier.MovePlayer(Vector3.forward, 2.7f, 0.1f);
        Assert.That(soldier.State.IsMoving, Is.True);
        Assert.That(soldier.State.IsSlowWalking, Is.False,
            "A normal run accelerating through low speed is not the C-key gait.");
        world.StepSimulation(0.2f);
        Assert.That(soldier.State.Stamina - before, Is.EqualTo(1.3f).Within(0.001f));
        before = soldier.State.Stamina;
        soldier.MovePlayer(Vector3.forward, 1.75f, 0.2f, slowWalking: true);
        Assert.That(soldier.State.IsSlowWalking, Is.True);
        world.StepSimulation(0.2f);
        Assert.That(soldier.State.Stamina - before, Is.EqualTo(2.8f).Within(0.001f));
        soldier.State.IsSprinting = true;
        soldier.MovePlayer(Vector3.forward, 4.1f, 0.4f);
        world.StepSimulation(0.02f);
        soldier.State.IsSprinting = false;
        soldier.MovePlayer(Vector3.forward, 1.75f, 0.02f, slowWalking: true);
        Assert.That(soldier.State.IsSlowWalking, Is.False,
            "Requesting C cannot grant slow-walk recovery while sprint momentum is still high.");
        for (int i = 0; i < 20; i++)
            soldier.MovePlayer(Vector3.forward, 1.75f, 0.02f, slowWalking: true);
        Assert.That(soldier.State.IsSlowWalking, Is.True);
        soldier.StopMoving();
        Assert.That(soldier.GetComponent<NavMeshAgent>().Warp(new Vector3(15.35f, 0, -9)), Is.True);
        for (int i = 0; i < 100; i++)
            soldier.MovePlayer(Vector3.right, 1.75f, 0.02f, slowWalking: true);
        Assert.That(soldier.State.IsMoving, Is.False);
        Assert.That(soldier.State.IsSlowWalking, Is.False, "A blocked gait is standing, not moving recovery.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ControlledMovementDescendsTheStairsAndDropsItsMomentumOnHandoff()
    {
        BeginAiSimulation();
        SoldierActor old = world.Controlled;
        Assert.That(NavMesh.SamplePosition(new Vector3(-8, 3.05f, 17), out NavMeshHit upper,
            0.3f, NavMesh.AllAreas), Is.True);
        Assert.That(old.GetComponent<NavMeshAgent>().Warp(upper.position), Is.True);
        for (int i = 0; i < 280; i++) old.MovePlayer(Vector3.back, 2.7f, 0.02f);
        Assert.That(old.transform.position.y, Is.LessThan(0.15f), "Descending must reach the actual lower floor.");
        Assert.That(old.transform.position.z, Is.LessThan(4.2f));
        Vector3 position = old.transform.position;
        Assert.That(world.TryCycleControl(), Is.True);
        old.MovePlayer(Vector3.zero, 2.7f, 0.02f);
        Assert.That(Vector3.Distance(position, old.transform.position), Is.LessThan(0.001f),
            "The former controlled actor must not retain its controlled braking impulse.");
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.Controlled, Is.SameAs(old));
        old.MovePlayer(Vector3.zero, 2.7f, 0.02f);
        Assert.That(Vector3.Distance(position, old.transform.position), Is.LessThan(0.001f),
            "Cycling back must not restore discarded momentum.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ControlledMovementAcceleratesBrakesAndDropsMomentumOnPause()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Controlled;
        Vector3 start = actor.transform.position;
        actor.MovePlayer(Vector3.forward, 2.7f, 0.02f);
        float initialStep = Vector3.Distance(start, actor.transform.position);
        Assert.That(initialStep, Is.GreaterThan(0));
        Assert.That(initialStep, Is.LessThan(0.01f), "Starting must ramp up instead of instantly reaching 2.7 m/s.");
        for (int step = 1; step < 50; step++) actor.MovePlayer(Vector3.forward, 2.7f, 0.02f);
        Vector3 beforeRelease = actor.transform.position;
        actor.MovePlayer(Vector3.zero, 2.7f, 0.02f);
        Assert.That(Vector3.Distance(beforeRelease, actor.transform.position), Is.GreaterThan(0.03f),
            "Releasing movement should brake over a short distance, not stop instantly.");
        for (int step = 1; step < 20; step++) actor.MovePlayer(Vector3.zero, 2.7f, 0.02f);
        Assert.That(Vector3.Distance(beforeRelease, actor.transform.position), Is.InRange(0.29f, 0.32f));
        Assert.That(actor.State.IsMoving, Is.False);
        actor.MovePlayer(Vector3.forward, 2.7f, 0.1f);
        world.SetPause(true);
        world.SetPause(false);
        Vector3 pausedAt = actor.transform.position;
        actor.MovePlayer(Vector3.zero, 2.7f, 0.1f);
        Assert.That(Vector3.Distance(pausedAt, actor.transform.position), Is.LessThan(0.001f),
            "Pause must discard momentum instead of moving a neutral player on resume.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ControlledMovementKeepsItsCruiseAndBrakingDistancesAcrossFrameRates()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Controlled;
        NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
        Vector3 start = actor.transform.position;
        foreach (float speed in new[] { 0.55f, 1.35f, 1.5f, 1.75f, 2.7f, 4.1f })
        {
            foreach (int frequency in new[] { 30, 60, 120 })
            {
                actor.StopMoving();
                Assert.That(agent.Warp(start), Is.True);
                float seconds = 1f / frequency;
                for (int step = 0; step < frequency; step++)
                    actor.MovePlayer(Vector3.forward, speed, seconds);
                float beforeCruise = actor.transform.position.z;
                for (int step = 0; step < frequency / 2; step++)
                    actor.MovePlayer(Vector3.forward, speed, seconds);
                Assert.That(actor.transform.position.z - beforeCruise, Is.EqualTo(speed * 0.5f).Within(0.005f),
                    $"{speed}m/s cruise at {frequency}Hz must retain the documented top speed.");
                for (int step = 0; step < frequency / 2; step++)
                    actor.MovePlayer(Vector3.zero, speed, seconds);
                float expected = speed * 1.5f - speed * speed / 16 + speed * speed / 24;
                Assert.That(actor.transform.position.z - start.z, Is.EqualTo(expected).Within(0.006f),
                    $"Integrated acceleration and braking must agree at {frequency}Hz.");
                Assert.That(actor.State.IsMoving, Is.False);
            }
        }
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ABlockedSprintDoesNotDrainStaminaOrStoreAnExitImpulse()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Controlled;
        NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
        Assert.That(agent.Warp(new Vector3(15.35f, 0, -9)), Is.True);
        actor.StopMoving();
        for (int step = 0; step < 100; step++)
        {
            actor.State.IsSprinting = true;
            actor.MovePlayer(Vector3.right, 4.1f, 0.02f);
            world.StepSimulation(0.02f);
        }
        float stamina = actor.State.Stamina;
        Assert.That(actor.State.IsMoving, Is.False,
            $"Wall fixture position {actor.transform.position}, navigation {agent.nextPosition}, stamina {stamina:F3}.");
        Assert.That(actor.State.IsSprinting, Is.False);
        Assert.That(actor.State.SprintRecoveryRemaining, Is.Zero);
        for (int step = 0; step < 25; step++)
        {
            actor.State.IsSprinting = true;
            actor.MovePlayer(Vector3.right, 4.1f, 0.02f);
            world.StepSimulation(0.02f);
        }
        Assert.That(actor.State.Stamina, Is.GreaterThanOrEqualTo(stamina),
            "Holding sprint against the actual boundary must not keep draining stamina.");
        Vector3 before = actor.transform.position;
        actor.MovePlayer(-Vector3.right, 2.7f, 0.02f);
        Assert.That(before.x - actor.transform.position.x, Is.InRange(0.0005f, 0.005f),
            "Moving away starts gently, without a stored full-speed wall impulse.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ControlledMovementSlidesAlongTheBoundaryAndClimbsTheRealStairs()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Controlled;
        NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
        Assert.That(agent.Warp(new Vector3(15.1f, 0, -9)), Is.True);
        for (int step = 0; step < 50; step++)
            actor.MovePlayer(new Vector3(1, 0, 1).normalized, 2.7f, 0.02f);
        Assert.That(actor.transform.position.x, Is.LessThanOrEqualTo(15.32f));
        Assert.That(actor.transform.position.z, Is.GreaterThan(-8),
            "The boundary must block the normal component without freezing tangential walking.");
        actor.StopMoving();
        Assert.That(agent.Warp(new Vector3(-8, 0, 3.5f)), Is.True);
        for (int step = 0; step < 250; step++)
            actor.MovePlayer(Vector3.forward, 2.7f, 0.02f);
        Assert.That(actor.transform.position.y, Is.GreaterThan(2.9f),
            "Collision clipping must preserve controlled movement up the actual stair NavMesh.");
        Assert.That(actor.transform.position.z, Is.GreaterThan(13));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AReversalBrakesBeforeChangingDirectionAndAStanceChangeStopsMomentum()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Controlled;
        for (int step = 0; step < 30; step++)
            actor.MovePlayer(Vector3.forward, 2.7f, 0.02f);
        Vector3 turn = actor.transform.position;
        actor.MovePlayer(-Vector3.forward, 2.16f, 0.02f);
        Assert.That(actor.transform.position.z, Is.GreaterThan(turn.z),
            "A reversal must brake existing forward momentum before traveling backward.");
        for (int step = 0; step < 40; step++)
            actor.MovePlayer(-Vector3.forward, 2.16f, 0.02f);
        Assert.That(actor.transform.position.z, Is.LessThan(turn.z));
        Assert.That(actor.TrySetStance(Stance.Prone), Is.True);
        Vector3 prone = actor.transform.position;
        actor.MovePlayer(Vector3.zero, 0.55f, 0.1f);
        Assert.That(Vector3.Distance(prone, actor.transform.position), Is.LessThan(0.001f),
            "An immediate placeholder stance change must not carry standing velocity into prone.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator PlayerMovementAdvancesNavigationAndConsumesSprintStamina()
    {
        SoldierActor actor = world.Controlled;
        var agent = actor.GetComponent<NavMeshAgent>();
        Vector3 before = agent.nextPosition;
        world.Simulation.SetPaused(false);
        actor.State.IsSprinting = true;
        actor.MovePlayer(Vector3.forward, 4.1f, 0.25f);
        Assert.That(Vector3.Distance(before, agent.nextPosition), Is.EqualTo(0.25f).Within(0.005f),
            "The first quarter second accelerates at 8 m/s squared instead of teleporting to sprint speed.");
        Assert.That(actor.State.IsMoving, Is.True);
        world.Simulation.Tick(0.25f);
        Assert.That(actor.State.Stamina, Is.EqualTo(100 - 14f / 1.5f * 0.25f).Within(0.01f));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ShotDamagesOnlyTheFirstVisibleEnemy()
    {
        SoldierActor target = world.Actors[3];
        world.ResolveShot(world.Controlled, target.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(target.State.IsAlive, Is.False);
        Assert.That(world.Actors[4].State.Health, Is.EqualTo(100));
        Assert.That(world.Controlled.State.Health, Is.EqualTo(100));
        yield return null;
    }

    [UnityTest]
    public IEnumerator RifleKillFeedPreservesAttributionAcrossHandoffAndExpiresOnlyInSimulationTime()
    {
        BeginAiSimulation();
        SoldierActor shooter = world.Actors[1];
        SoldierActor victim = world.Actors[3];
        Vector3 origin = victim.Eye - Vector3.forward * 2;
        world.ResolveShot(shooter, origin, Vector3.forward);
        Assert.That(victim.State.Health, Is.Zero);
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(1));
        KillFeedEntry first = world.KillFeed.Entries[0];
        Assert.That(first.Attacker, Is.EqualTo(shooter.State.Name));
        Assert.That(first.Victim, Is.EqualTo(victim.State.Name));
        Assert.That(first.AttackerFriendly, Is.True);
        Assert.That(world.Feedback.ShowingHit, Is.False, "An AI kill must not light the player's hit marker.");
        world.ResolveShot(shooter, origin, Vector3.forward);
        world.ResolveShot(shooter, world.Controlled.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(world.Controlled.State.Health, Is.EqualTo(100));
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(1), "Dead targets and friendly fire must not award entries.");
        Assert.That(world.Simulation.SelectNext(), Is.True);
        world.StepSimulation(0);
        Assert.That(world.Controlled, Is.SameAs(shooter));
        Assert.That(world.KillFeed.Entries[0], Is.SameAs(first));
        SoldierActor second = world.Actors[4];
        world.ResolveShot(shooter, second.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(second.State.Health, Is.Zero);
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(2));
        Assert.That(world.Feedback.ShowingHit, Is.True);
        world.SetPause(true);
        yield return new WaitForSecondsRealtime(0.25f);
        world.StepSimulation(20);
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(2));
        world.SetPause(false);
        world.StepSimulation(4.9f);
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(2));
        world.StepSimulation(0.11f);
        Assert.That(world.KillFeed.Entries.Count, Is.Zero);
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator FatalRifleHitsRecordOnceAndANewDefenseClearsTheFeedClock()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        SoldierActor shooter = world.Actors[3];
        SoldierActor victim = world.Controlled;
        Vector3 origin = victim.Eye - Vector3.forward * 2;
        for (int hit = 0; hit < 2; hit++)
        {
            world.ResolveShot(shooter, origin, Vector3.forward);
            Assert.That(victim.State.Health, Is.GreaterThan(0));
            Assert.That(world.KillFeed.Entries.Count, Is.Zero, "A nonlethal wound is not a kill.");
        }
        world.ResolveShot(shooter, origin, Vector3.forward);
        Assert.That(victim.State.IsDying, Is.True);
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(1));
        Assert.That(world.KillFeed.Entries[0].Attacker, Is.EqualTo(shooter.State.Name));
        Assert.That(world.KillFeed.Entries[0].Victim, Is.EqualTo(victim.State.Name));
        Assert.That(world.KillFeed.Entries[0].AttackerFriendly, Is.False);
        world.ResolveShot(shooter, origin, Vector3.forward);
        Assert.That(world.KillFeed.Entries.Count, Is.EqualTo(1), "A repeated hit on a dying soldier must not duplicate credit.");
        world.StartDefense();
        Assert.That(world.KillFeed.Entries.Count, Is.Zero);
        world.StepSimulation(0);
        Assert.That(world.Simulation.Elapsed, Is.Zero);
        Assert.That(world.FatalError, Is.Null);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator WallBlocksDamage()
    {
        SoldierActor target = world.Actors[4];
        Vector3 origin = target.Eye + Vector3.forward * 10;
        world.ResolveShot(world.Controlled, origin, -Vector3.forward);
        Assert.That(target.State.Health, Is.EqualTo(100));
        yield return null;
    }

    [UnityTest]
    public IEnumerator EyeClearLowCoverBlocksTheBarrelWithoutSpendingAmmunition()
    {
        SoldierActor target = PreparePlayerShot();
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.SetParent(world.transform);
        cover.transform.position = world.Controlled.Eye + new Vector3(0, -0.29f, 0.7f);
        cover.transform.localScale = new Vector3(1, 0.5f, 0.1f);
        Physics.SyncTransforms();
        Camera camera = Camera.main;
        Assert.That(Physics.Raycast(world.Controlled.Eye, Vector3.forward, out RaycastHit visible, 10), Is.True);
        Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target),
            "The fixture must leave the camera's aim ray clear.");
        for (int repeat = 0; repeat < 3; repeat++)
        {
            world.AimRifle(true);
            Assert.That(world.MuzzleBlocked, Is.True);
            Assert.That(world.IsAiming, Is.False);
            Assert.That(camera.fieldOfView, Is.EqualTo(72));
            Assert.That(world.TryFireControlled(), Is.Null);
        }
        Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(5));
        Assert.That(world.Controlled.State.Weapon.IsCycling, Is.False);
        Assert.That(target.State.Health, Is.EqualTo(100));
        SaveRifleView("blocked-barrel");

        cover.SetActive(false);
        Physics.SyncTransforms();
        world.AimRifle(true);
        Assert.That(world.MuzzleBlocked, Is.False);
        Assert.That(world.IsAiming, Is.True);
        SaveRifleView("clear-again");
        Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(target.State.IsAlive, Is.False);
        Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(4));
        yield return null;
    }

    [UnityTest]
    public IEnumerator TheMuzzleRayConvergesOnTheCameraTargetButDoesNotPassThroughCover()
    {
        SoldierActor target = PreparePlayerShot();
        SaveRifleView("hip-fire");
        Vector3 muzzle = world.PlayerMuzzle;
        Assert.That(Physics.Raycast(world.Controlled.Eye, Vector3.forward, out RaycastHit aim, 10), Is.True);
        Assert.That(aim.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.SetParent(world.transform);
        cover.transform.position = Vector3.Lerp(muzzle, aim.point, 0.35f);
        cover.transform.localScale = Vector3.one * 0.08f;
        Physics.SyncTransforms();
        Assert.That(Physics.Raycast(world.Controlled.Eye, Vector3.forward, out RaycastHit visible, 10), Is.True);
        Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
        world.AimRifle(false);
        Assert.That(world.MuzzleBlocked, Is.False, "The fixture is beyond the barrel, not touching it.");
        Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(target.State.Health, Is.EqualTo(100), "A camera-origin shot would incorrectly hit the visible target.");
        LineRenderer trace = world.transform.Find("Shot").GetComponent<LineRenderer>();
        Assert.That(Vector3.Distance(trace.GetPosition(0), muzzle), Is.LessThan(0.001f));
        Bounds coverBounds = cover.GetComponent<Collider>().bounds;
        coverBounds.Expand(0.002f);
        Assert.That(coverBounds.Contains(trace.GetPosition(1)), Is.True);
        yield return null;
    }

    [UnityTest]
    public IEnumerator RecoilCannotMoveTheActualMuzzleInsideCoverAndPermitAnotherShot()
    {
        PreparePlayerShot();
        Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
        world.AimRifle(false);
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.SetParent(world.transform);
        cover.transform.position = world.PlayerMuzzle;
        cover.transform.localScale = Vector3.one * 0.04f;
        Physics.SyncTransforms();
        world.AimRifle(false);
        Assert.That(world.MuzzleBlocked, Is.True);
        Assert.That(world.TryFireControlled(), Is.Null);
        Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(world.Controlled.State.Weapon.CycleRemaining, Is.EqualTo(0.65f).Within(0.001f));
        yield return null;
    }

    [UnityTest]
    public IEnumerator IronSightsAlignWithTheViewAndReloadLeavesAimWithoutResettingProgress()
    {
        PreparePlayerShot();
        world.AimRifle(true);
        Camera camera = Camera.main;
        Assert.That(world.IsAiming, Is.True);
        Vector3 rear = camera.WorldToViewportPoint(world.PlayerRearSight);
        Vector3 front = camera.WorldToViewportPoint(world.PlayerFrontSight);
        Assert.That(Vector2.Distance(rear, new Vector2(0.5f, 0.5f)), Is.LessThan(0.001f));
        Assert.That(Vector2.Distance(front, new Vector2(0.5f, 0.5f)), Is.LessThan(0.001f));
        Assert.That(front.z, Is.GreaterThan(rear.z));
        Assert.That(rear.z, Is.GreaterThan(camera.nearClipPlane));
        SaveRifleView("iron-sights");
        Assert.That(world.TryFireControlled(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(world.Simulation.ReloadControlled(), Is.EqualTo(WeaponResult.Accepted));
        world.Simulation.Tick(0.65f);
        Assert.That(world.Controlled.State.Weapon.IsReloading, Is.True);
        float remaining = world.Controlled.State.Weapon.ReloadRemaining;
        world.AimRifle(true);
        Assert.That(world.IsAiming, Is.False);
        Assert.That(camera.fieldOfView, Is.EqualTo(72));
        world.AimRifle(false);
        world.AimRifle(true);
        Assert.That(world.Controlled.State.Weapon.ReloadRemaining, Is.EqualTo(remaining));
        Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(4));
        yield return null;
    }

    [UnityTest]
    public IEnumerator AttackerAdvancesAroundLowCoverWhenItsEyeCanSeeButItsBarrelCannotFire()
    {
        yield return AdvanceAttackerPastLowCover(0.7f);
    }

    [UnityTest]
    public IEnumerator AttackerAdvancesAroundCoverThatOnlyBlocksItsDownrangeMuzzleRay()
    {
        yield return AdvanceAttackerPastLowCover(2.5f);
    }

    IEnumerator AdvanceAttackerPastLowCover(float coverDistance)
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        SoldierActor shooter = world.Actors[3];
        SoldierActor target = world.Controlled;
        Vector3 start = world.Actors[1].transform.position;
        NavMeshAgent agent = shooter.GetComponent<NavMeshAgent>();
        Assert.That(agent.Warp(start), Is.True);
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(start + Vector3.forward * 6), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        foreach (SoldierActor actor in world.Actors)
        {
            if (actor == shooter || actor == target) continue;
            actor.State.TakeDamage(100);
            actor.RefreshVisuals(false);
        }
        float height = shooter.Eye.y - start.y - 0.04f;
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.SetParent(world.transform);
        cover.transform.position = start + Vector3.forward * coverDistance + Vector3.up * (height * 0.5f);
        cover.transform.localScale = new Vector3(1.4f, height, 0.15f);
        NavMeshObstacle obstacle = cover.AddComponent<NavMeshObstacle>();
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
        Physics.SyncTransforms();
        yield return null;
        yield return null;
        var order = new SquadMoveOrder(start + Vector3.forward * 4, Vector3.forward, false, false);
        var path = new NavMeshPath();
        Assert.That(agent.CalculatePath(order.Destination, path), Is.True);
        Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        Assert.That(path.corners.Length, Is.GreaterThan(2), "The fixture must require a real route around cover.");
        Assert.That(Physics.Raycast(shooter.Eye, (target.Eye - shooter.Eye).normalized,
            out RaycastHit visible, 7), Is.True);
        Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
        Assert.That(world.IsMuzzleObstructed(shooter), Is.EqualTo(coverDistance < 1),
            "The two fixtures must distinguish a blocked barrel from a blocked downrange trajectory.");
        Vector3 muzzleAim = target.Eye - shooter.Muzzle;
        Assert.That(Physics.Raycast(shooter.Muzzle, muzzleAim.normalized, out RaycastHit muzzleHit,
            muzzleAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(muzzleHit.collider.gameObject, Is.SameAs(coverDistance < 1 ? target.gameObject : cover),
            "Near cover is behind the muzzle and must be caught by the separate barrel check.");
        foreach (SquadMoveOrder stationary in new[] {
            new SquadMoveOrder(order.Destination, Vector3.forward, false, false, reachable: false),
            new SquadMoveOrder(start, Vector3.forward, false, false) })
        {
            shooter.StepAi(world, stationary, 0.02f);
            world.Simulation.Tick(0.95f);
            shooter.StepAi(world, stationary, 0.02f);
            yield return null;
            Assert.That(agent.isStopped, Is.True, "An unreachable or already-reached goal must not invent an advance.");
            Assert.That(Vector3.Distance(start, shooter.transform.position), Is.LessThan(0.01f));
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        }
        shooter.StepAi(world, order, 0.02f);
        world.Simulation.Tick(0.95f);
        shooter.StepAi(world, order, 0.02f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Blocked fire must not consume ammunition.");
        Assert.That(target.State.Health, Is.EqualTo(100));
        float deadline = Time.realtimeSinceStartup + 4;
        while (shooter.State.Weapon.Rounds == 5 && Time.realtimeSinceStartup < deadline)
        {
            world.Simulation.Tick(Time.deltaTime);
            shooter.StepAi(world, order, Time.deltaTime);
            yield return null;
        }
        Assert.That(Vector3.Distance(start, shooter.transform.position), Is.GreaterThan(0.5f),
            "An advancing attacker must not remain in ENGAGING forever behind a blocked barrel.");
        Assert.That(world.IsMuzzleObstructed(shooter), Is.False);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
            $"Actual movement must recover a legal shot. Status={shooter.NavigationStatus}" +
            $" position={shooter.transform.position} yaw={shooter.transform.eulerAngles.y}" +
            $" stopped={agent.isStopped} path={agent.hasPath} speed={agent.velocity.magnitude:F3}");
        Debug.Log($"Blocked attacker recovered over {path.corners.Length} path corners: " +
            $"{Vector3.Distance(start, shooter.transform.position):F3}m traveled, 4 rounds remaining.");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator AttackerWaitsInsteadOfAdvancingOrFiringAcrossATeammate()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        SoldierActor shooter = world.Actors[3];
        SoldierActor blocker = world.Actors[4];
        SoldierActor target = world.Controlled;
        Vector3 start = world.Actors[1].transform.position;
        Assert.That(shooter.GetComponent<NavMeshAgent>().Warp(start), Is.True);
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(start + Vector3.forward * 8), Is.True);
        Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(start + new Vector3(0.43f, 0, 2.5f)), Is.True);
        foreach (SoldierActor actor in world.Actors)
        {
            if (actor == shooter || actor == target || actor == blocker) continue;
            actor.State.TakeDamage(100);
            actor.RefreshVisuals(false);
        }
        shooter.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        var order = new SquadMoveOrder(start + Vector3.forward * 6, Vector3.forward, false, false);
        AdvanceAiAim(shooter, order, 1.2f);
        Assert.That(shooter.GetComponent<NavMeshAgent>().isStopped, Is.True,
            "A teammate is not structural cover to navigate through while aiming.");
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        Vector3 muzzleAim = target.Eye - shooter.Muzzle;
        Assert.That(Physics.Raycast(shooter.Muzzle, muzzleAim.normalized, out RaycastHit muzzleHit,
            muzzleAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(muzzleHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(blocker));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiWaitsWhenATeammateBlocksTheActualMuzzleRayButNotItsEyes()
    {
        BeginAiSimulation();
        SeedNextAiHit();
        world.StartDefense();
        world.StepSimulation(12);
        world.Simulation.Tick(0.21f);
        SoldierActor shooter = world.Actors[1];
        SoldierActor blocker = world.Actors[2];
        SoldierActor target = world.Actors[3];
        Vector3 start = shooter.transform.position;
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(start + Vector3.forward * 8), Is.True);
        Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(start + new Vector3(0.43f, 0, 2.5f)), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        var order = new SquadMoveOrder(start, Vector3.forward, false, false);
        AdvanceAiAim(shooter, order, 0.1f);
        Vector3 eyeAim = target.Eye - shooter.Eye;
        Assert.That(Physics.Raycast(shooter.Eye, eyeAim.normalized, out RaycastHit eyeHit,
            eyeAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(eyeHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
        Vector3 muzzleAim = target.Eye - shooter.Muzzle;
        Assert.That(Physics.Raycast(shooter.Muzzle, muzzleAim.normalized, out RaycastHit muzzleHit,
            muzzleAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(muzzleHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(blocker));
        Assert.That(world.IsMuzzleObstructed(shooter), Is.False,
            "The teammate is beyond the barrel; this must test the actual downrange trajectory.");
        AdvanceAiAim(shooter, order, 0.8f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Eye visibility must not authorize firing across a teammate.");
        Assert.That(shooter.State.Weapon.IsCycling, Is.False);
        Assert.That(blocker.State.Health, Is.EqualTo(100));
        Assert.That(target.State.Health, Is.EqualTo(100));
        Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(start + Vector3.left * 3), Is.True);
        Physics.SyncTransforms();
        AdvanceAiAim(shooter, order, 0.48f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        AdvanceAiAim(shooter, order, 0.12f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(target.State.IsAlive, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator PhysicalAiShotChoosesTheIncomingFallDirectionUnlessAWallBlocksIt(
        [Values(0f, 90f, 180f, 270f)] float victimYaw, [Values(false, true)] bool blocked)
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        try
        {
            UnityEngine.Random.InitState(1937);
            PlaceAiRifleRangeActors(3, out SoldierActor shooter, out SoldierActor victim);
            victim.transform.rotation = Quaternion.Euler(0, victimYaw, 0);
            Collider wall = null;
            if (blocked)
            {
                GameObject obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obstacle.name = "Incoming fall direction wall";
                obstacle.transform.SetParent(world.transform);
                obstacle.transform.position = victim.transform.position + Vector3.right * 0.8f + Vector3.up;
                obstacle.transform.localScale = new Vector3(0.2f, 2, 4);
                wall = obstacle.GetComponent<Collider>();
            }
            Physics.SyncTransforms();
            yield return null;
            var hold = new SquadMoveOrder(shooter.transform.position, Vector3.right, false, false);
            for (int i = 0; victim.State.IsAlive && i < 1500; i++)
                AdvanceAiAim(shooter, hold, 0.02f);
            Assert.That(victim.State.IsAlive, Is.False, "The casualty must result from normal physical AI shots.");
            victim.RefreshVisuals(false);
            Transform fallen = victim.transform.Find("Fallen soldier");
            Vector3 fallDirection = fallen.rotation * Vector3.up;
            if (!blocked)
                Assert.That(Vector3.Dot(fallDirection, Vector3.right), Is.GreaterThan(0.99f),
                    "Actual incoming shots travel right regardless of the victim's original facing.");
            else
            {
                Assert.That(Vector3.Dot(fallDirection, Vector3.right), Is.LessThan(0.1f),
                    "Incoming preference must not override physical wall clearance.");
                foreach (Renderer renderer in fallen.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled) Assert.That(renderer.bounds.Intersects(wall.bounds), Is.False);
            }
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")) &&
                victimYaw == 0)
            {
                Camera camera = Camera.main;
                camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
                camera.transform.position = victim.transform.position + new Vector3(-2.7f, 2.2f, -2);
                camera.transform.LookAt(victim.transform.position + Vector3.up * 0.3f);
                SaveRifleView(blocked ? "incoming-fall-wall" : "incoming-fall-clear");
            }
        }
        finally
        {
            ReleaseAiRifleRangeLane(lane, data, floor);
        }
    }

    [UnityTest]
    public IEnumerator AiShootsThroughTheFirstCasualtyThenPhysicallyWalksAcrossBothFallenBodies()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        try
        {
            UnityEngine.Random.InitState(1937);
            PlaceAiRifleRangeActors(3, out SoldierActor shooter, out SoldierActor first);
            yield return null;
            var hold = new SquadMoveOrder(shooter.transform.position, Vector3.right, false, false);
            for (int i = 0; first.State.IsAlive && i < 1500; i++)
                AdvanceAiAim(shooter, hold, 0.02f);
            Assert.That(first.State.IsAlive, Is.False, "Use an actual close-range AI rifle shot, not direct damage.");
            Assert.That(shooter.State.Weapon.Rounds, Is.LessThan(5));
            first.RefreshVisuals(false);
            SoldierActor second = world.Actors[4];
            second.gameObject.SetActive(true);
            Assert.That(second.GetComponent<NavMeshAgent>().Warp(new Vector3(5, 0, 200)), Is.True);
            Physics.SyncTransforms();
            int subsequentShots = 0;
            for (int i = 0; second.State.IsAlive && i < 1500; i++)
            {
                int rounds = shooter.State.Weapon.Rounds;
                AdvanceAiAim(shooter, hold, 0.02f);
                if (shooter.State.Weapon.Rounds < rounds) subsequentShots++;
            }
            Assert.That(second.State.IsAlive, Is.False,
                "The first dead actor must not remain a target or intercept a shot at the live soldier behind it.");
            Assert.That(subsequentShots, Is.GreaterThan(0), "Keep normal physical misses, cycling and reload behavior.");
            second.RefreshVisuals(false);
            var destination = new Vector3(8, 0, 200);
            var order = new SquadMoveOrder(destination, Vector3.right, false, false);
            bool crossedFirst = false;
            bool crossedSecond = false;
            float deadline = Time.realtimeSinceStartup + 15;
            while (Vector3.Distance(shooter.transform.position, destination) > 0.55f &&
                Time.realtimeSinceStartup < deadline)
            {
                world.Simulation.Tick(Time.deltaTime);
                shooter.StepAi(world, order, Time.deltaTime);
                crossedFirst |= Mathf.Abs(shooter.transform.position.x - first.transform.position.x) < 0.35f &&
                    Mathf.Abs(shooter.transform.position.z - first.transform.position.z) < 0.35f;
                crossedSecond |= Mathf.Abs(shooter.transform.position.x - second.transform.position.x) < 0.35f &&
                    Mathf.Abs(shooter.transform.position.z - second.transform.position.z) < 0.35f;
                yield return null;
            }
            Assert.That(Vector3.Distance(shooter.transform.position, destination), Is.LessThanOrEqualTo(0.55f));
            Assert.That(crossedFirst && crossedSecond, Is.True,
                "Actual navigation must cross the occupied corpse locations, not merely calculate a complete path.");
            Assert.That(first.HasFallenVisual && second.HasFallenVisual, Is.True);
            TestContext.WriteLine("CASUALTY ROUTE: two physical AI shot kills, subsequent shot clear, actual path crossed both corpse positions.");
        }
        finally
        {
            ReleaseAiRifleRangeLane(lane, data, floor);
        }
    }

    [UnityTest]
    public IEnumerator AiRiflePhysicalTrajectoriesFollowDistanceRatesAndPosedHitboxes()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        UnityEngine.Random.State previous = UnityEngine.Random.state;
        MethodInfo method = typeof(SoldierActor).GetMethod("PlanAiShotDirection",
            BindingFlags.Instance | BindingFlags.NonPublic);
        try
        {
            UnityEngine.Random.InitState(193145);
            (float Distance, Stance Pose)[] cases =
            {
                (2, Stance.Standing), (5, Stance.Crouching), (5, Stance.Prone),
                (10, Stance.Standing), (20, Stance.Standing), (40, Stance.Standing),
                (60, Stance.Standing), (75, Stance.Standing)
            };
            foreach (var sample in cases)
            {
                PlaceAiRifleRangeActors(sample.Distance, out SoldierActor shooter, out SoldierActor target);
                Assert.That(target.TrySetStance(sample.Pose), Is.True);
                yield return null;
                var plan = (Func<SoldierActor, Vector3>)Delegate.CreateDelegate(
                    typeof(Func<SoldierActor, Vector3>), shooter, method);
                int hits = 0;
                const int rounds = 4096;
                for (int i = 0; i < rounds; i++)
                {
                    Vector3 direction = plan(target);
                    if (Physics.Raycast(shooter.Muzzle, direction, out RaycastHit impact,
                        180, ~0, QueryTriggerInteraction.Ignore) &&
                        impact.collider.GetComponentInParent<SoldierActor>() == target)
                        hits++;
                }
                float probability = RifleAccuracy.HitProbability(Vector3.Distance(shooter.Eye, target.Eye));
                float margin = 5 * Mathf.Sqrt(probability * (1 - probability) / rounds) + 1f / rounds;
                Assert.That(hits / (float)rounds, Is.EqualTo(probability).Within(margin),
                    $"{sample.Distance} m {sample.Pose}: compare actual physical first hits, not a damage roll.");
                Assert.That(target.State.Health, Is.EqualTo(100), "Planning cannot apply damage.");
                Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Planning cannot spend ammunition.");
            }
        }
        finally
        {
            UnityEngine.Random.state = previous;
            ReleaseAiRifleRangeLane(lane, data, floor);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiRifleMissesArePhysicalShotsThatStillSpendAndCycleTheRound()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        UnityEngine.Random.State previous = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(1937);
            int misses = 0;
            for (int i = 0; i < 10; i++)
            {
                PlaceAiRifleRangeActors(40, out SoldierActor shooter, out SoldierActor target);
                yield return null;
                var hold = new SquadMoveOrder(shooter.transform.position, Vector3.right, false, false);
                bool capture = i < 3 &&
                    !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"));
                if (capture)
                {
                    Camera camera = Camera.main;
                    camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
                    camera.transform.position = target.transform.position + new Vector3(-3, 2, -4);
                    camera.transform.LookAt(target.transform.position + Vector3.up);
                    SaveRifleView($"ai-rifle-40m-{i}-before");
                }
                AdvanceAiAim(shooter, hold, 1.3f);
                Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                    "A physical miss is still an accepted shot, not a skipped trigger.");
                Assert.That(shooter.State.Weapon.IsCycling, Is.True);
                if (target.State.IsAlive) misses++;
                if (capture) SaveRifleView($"ai-rifle-40m-{i}-after");
            }
            Assert.That(misses, Is.GreaterThan(0),
                "The documented 40 m base accuracy must not remain a perfect target-centre ray.");
        }
        finally
        {
            UnityEngine.Random.state = previous;
            ReleaseAiRifleRangeLane(lane, data, floor);
        }
    }

    [UnityTest]
    public IEnumerator AiObservesOnlyClearTargetsWithinSeventyFiveMetres()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        try
        {
            PlaceAiRifleRangeActors(75.05f, out SoldierActor shooter, out SoldierActor target);
            var hold = new SquadMoveOrder(shooter.transform.position, Vector3.right, false, false);
            AdvanceAiAim(shooter, hold, 2);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Outside 75 m must remain unobserved.");
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.right * 75), Is.True);
            Physics.SyncTransforms();
            Assert.That(Vector3.Distance(shooter.Eye, target.Eye), Is.EqualTo(75).Within(0.001f));
            Assert.That(Physics.Raycast(shooter.Eye, Vector3.right, out RaycastHit visible, 76,
                ~0, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
            AdvanceAiRifleToTarget(shooter, target, hold);
            AdvanceAiAim(shooter, hold, 1.05f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "The distant first shot still needs continuous aim.");
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.right * 75.05f), Is.True);
            Physics.SyncTransforms();
            AdvanceAiAim(shooter, hold, 0.06f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5),
                "A cached target leaving range cannot authorize a shot between perception scans.");
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.right * 75), Is.True);
            Physics.SyncTransforms();
            AdvanceAiRifleToTarget(shooter, target, hold);
            AdvanceAiAim(shooter, hold, 1.05f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Re-entering range requires fresh continuous aim.");
            AdvanceAiAim(shooter, hold, 0.25f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                $"A clear target exactly 75 m away must be legally engageable. Status: {shooter.NavigationStatus}");
        }
        finally { ReleaseAiRifleRangeLane(lane, data, floor); }
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiLongRangeRifleFollowupsRequireDistanceScaledAimAfterChangingTarget()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        try
        {
            var cases = new[]
            {
                (Distance: 35f, Aim: 0.9f), (Distance: 35.1f, Aim: 6.01f),
                (Distance: 55f, Aim: 8f), (Distance: 75f, Aim: 10f)
            };
            foreach (var scenario in cases)
            {
                SoldierActor shooter = PrepareAiRifleFollowup(scenario.Distance, out SquadMoveOrder hold);
                AdvanceAiRifleToTarget(shooter, world.Actors[4], hold);
                if (scenario.Distance > 35)
                {
                    AdvanceAiAim(shooter, hold, scenario.Aim - 0.05f);
                    Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                        $"At {scenario.Distance} m a new target cannot bypass long follow-up aim.");
                    AdvanceAiAim(shooter, hold, 0.1f);
                }
                else AdvanceAiAim(shooter, hold, scenario.Aim);
                Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(3), $"Legal follow-up at {scenario.Distance} m.");
                Assert.That(world.Actors[4].State.IsAlive, Is.False);
            }
        }
        finally { ReleaseAiRifleRangeLane(lane, data, floor); }
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiDistantRifleAimFreezesDuringPauseAndRestartsAfterRealOcclusion()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        GameObject cover = null;
        try
        {
            SoldierActor shooter = PrepareAiRifleFollowup(55, out SquadMoveOrder hold);
            AdvanceAiAim(shooter, hold, 3.8f);
            world.SetPause(true);
            double elapsed = world.Simulation.Elapsed;
            world.StepSimulation(20);
            Assert.That(world.Simulation.Elapsed, Is.EqualTo(elapsed));
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
            world.SetPause(false);
            AdvanceAiAim(shooter, hold, 3.9f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                "Paused wall time cannot complete a distant aim.");
            cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.name = "Distant rifle sight blocker";
            cover.transform.position = shooter.transform.position + Vector3.right * 27.5f + Vector3.up * 1.5f;
            cover.transform.localScale = new Vector3(0.2f, 3, 6);
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(shooter.Eye, Vector3.right, out RaycastHit blocked, 56,
                ~0, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(blocked.collider.gameObject, Is.SameAs(cover));
            AdvanceAiAim(shooter, hold, 0.25f);
            cover.SetActive(false);
            Physics.SyncTransforms();
            AdvanceAiAim(shooter, hold, 7.8f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                "Real sight loss requires a fresh eight-second aim at 55 m.");
            AdvanceAiAim(shooter, hold, 0.4f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(3));
        }
        finally
        {
            if (cover != null) UnityEngine.Object.Destroy(cover);
            ReleaseAiRifleRangeLane(lane, data, floor);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator ReturningControlDoesNotTurnTheNextDistantAiShotIntoAFirstShot()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        try
        {
            SoldierActor shooter = PrepareAiRifleFollowup(55, out SquadMoveOrder hold);
            AdvanceAiAim(shooter, hold, 4);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
            Assert.That(world.TryCycleControl(), Is.True);
            Assert.That(world.Controlled, Is.SameAs(shooter));
            Assert.That(world.TryCycleControl(), Is.True);
            Assert.That(world.Controlled, Is.Not.SameAs(shooter));
            AdvanceAiAim(shooter, hold, 7.8f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                "Control changes reset continuous aim, not the actor's prior-shot history.");
            AdvanceAiAim(shooter, hold, 0.4f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(3));
        }
        finally { ReleaseAiRifleRangeLane(lane, data, floor); }
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiChecksTheFinalSpreadRayBeforeSpendingAmmunition()
    {
        BeginAiSimulation();
        UnityEngine.Random.State previous = UnityEngine.Random.state;
        try
        {
            foreach (bool shielded in new[] { false, true })
            {
                world.StartDefense();
                world.StepSimulation(12);
                SoldierActor shooter = world.Actors[3];
                SoldierActor ally = world.Actors[4];
                SoldierActor target = world.Controlled;
                Vector3 start = world.Actors[1].transform.position;
                Assert.That(shooter.GetComponent<NavMeshAgent>().Warp(start), Is.True);
                Assert.That(target.GetComponent<NavMeshAgent>().Warp(start + Vector3.forward * 8), Is.True);
                Assert.That(ally.GetComponent<NavMeshAgent>().Warp(start + Vector3.left * 3), Is.True);
                foreach (SoldierActor actor in world.Actors)
                {
                    if (actor == shooter || actor == ally || actor == target) continue;
                    actor.State.TakeDamage(100);
                    actor.RefreshVisuals(false);
                }
                shooter.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                var hold = new SquadMoveOrder(start, Vector3.forward, false, false);
                AdvanceAiAim(shooter, hold, 0.4f);
                Vector3 origin = shooter.Muzzle;
                Vector3 nominal = (target.Eye - origin).normalized;
                int seed = -1;
                Vector3 spread = Vector3.zero;
                Vector3 allyPoint = Vector3.zero;
                MethodInfo method = typeof(SoldierActor).GetMethod("PlanAiShotDirection",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                var plan = (Func<SoldierActor, Vector3>)Delegate.CreateDelegate(
                    typeof(Func<SoldierActor, Vector3>), shooter, method);
                for (int candidate = 0; candidate < 200; candidate++)
                {
                    UnityEngine.Random.InitState(candidate);
                    Vector3 direction = plan(target);
                    Vector3 point = origin + direction * 10;
                    if (Mathf.Abs(point.x - (origin + nominal * 10).x) < 0.38f ||
                        point.y - start.y < 0.5f || point.y - start.y > 1.6f) continue;
                    seed = candidate;
                    spread = direction;
                    allyPoint = point;
                    break;
                }
                Assert.That(seed, Is.GreaterThanOrEqualTo(0), "The deterministic fixture needs a genuine spread miss.");
                Assert.That(ally.GetComponent<NavMeshAgent>().Warp(
                    new Vector3(allyPoint.x, start.y, allyPoint.z)), Is.True);
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(origin, nominal, out RaycastHit nominalHit,
                    180, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(nominalHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
                Assert.That(Physics.Raycast(origin, spread, out RaycastHit spreadHit,
                    180, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(spreadHit.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(ally),
                    "Only the final spread trajectory must intersect the same-side actor.");
                GameObject wall = null;
                if (shielded)
                {
                    wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.SetParent(world.transform);
                    wall.transform.position = origin + spread * 6;
                    wall.transform.localScale = Vector3.one * 0.12f;
                    Physics.SyncTransforms();
                    Assert.That(Physics.Raycast(origin, spread, out RaycastHit wallHit,
                        180, ~0, QueryTriggerInteraction.Ignore), Is.True);
                    Assert.That(wallHit.collider.gameObject, Is.SameAs(wall));
                }
                UnityEngine.Random.InitState(seed);
                AdvanceAiAim(shooter, hold, 0.6f);
                Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(shielded ? 4 : 5),
                    "An actual friendly first hit must veto the shot, but a solid wall shields actors behind it.");
                Assert.That(ally.State.Health, Is.EqualTo(100));
                Assert.That(target.State.Health, Is.EqualTo(100));
                if (!shielded)
                {
                    Assert.That(shooter.State.Weapon.IsCycling, Is.False);
                    ally.gameObject.SetActive(false);
                    Physics.SyncTransforms();
                    UnityEngine.Random.InitState(seed);
                    AdvanceAiAim(shooter, hold, 0.6f);
                    Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                        "A rejected spread ray cannot permanently prevent a later legal shot.");
                }
                if (wall != null) UnityEngine.Object.DestroyImmediate(wall);
            }
        }
        finally
        {
            UnityEngine.Random.state = previous;
            world.SetPause(true);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiChecksTheLastActuallySeenPointForFiveSimulationSeconds()
    {
        HideObservedAiTarget(out SoldierActor shooter, out SoldierActor target, out Vector3 seenEye);
        var hold = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        AdvanceAiAim(shooter, hold, 1);
        Assert.That(Vector3.Angle(shooter.transform.forward, seenEye - shooter.Eye), Is.LessThan(0.1f),
            "Losing sight must retain the actually observed point rather than immediately forgetting it.");
        Assert.That(Vector3.Angle(shooter.transform.forward, target.Eye - shooter.Eye), Is.GreaterThan(15),
            "The hidden target's new position must not steer the observer through the wall.");
        Assert.That(shooter.NavigationStatus, Is.EqualTo("CHECKING LAST SEEN"));
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")))
        {
            Camera camera = Camera.main;
            camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
            camera.transform.position = shooter.transform.position + new Vector3(-3, 2.4f, -3);
            camera.transform.LookAt(shooter.transform.position + Vector3.up);
            SaveRifleView("ai-last-seen-check");
        }
        double beforePause = world.Simulation.Elapsed;
        world.SetPause(true);
        world.Simulation.Tick(30);
        Assert.That(world.Simulation.Elapsed, Is.EqualTo(beforePause));
        world.SetPause(false);
        shooter.transform.rotation = Quaternion.identity;
        AdvanceAiAim(shooter, hold, 3.9f);
        Assert.That(shooter.NavigationStatus, Is.EqualTo("CHECKING LAST SEEN"));
        Assert.That(Vector3.Angle(shooter.transform.forward, seenEye - shooter.Eye), Is.LessThan(0.1f));
        AdvanceAiAim(shooter, hold, 0.11f);
        Assert.That(shooter.NavigationStatus, Is.EqualTo("HOLDING"), "Memory expires after five simulation seconds.");
        AdvanceAiAim(shooter, hold, 0.5f);
        Assert.That(Vector3.Angle(shooter.transform.forward, hold.Facing), Is.LessThan(0.1f));
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Remembering a point never authorizes blind fire.");
        Assert.That(target.State.Health, Is.EqualTo(100));
        SaveRifleView("ai-last-seen-expired");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiReacquiringAMemorizedTargetStillNeedsFreshStableAim()
    {
        GameObject wall = HideObservedAiTarget(out SoldierActor shooter, out SoldierActor target, out _);
        SeedNextAiHit();
        var hold = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        AdvanceAiAim(shooter, hold, 1);
        wall.SetActive(false);
        Physics.SyncTransforms();
        AdvanceAiAim(shooter, hold, 0.4f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Remembering a target cannot bank stable aim through cover.");
        Assert.That(target.State.Health, Is.EqualTo(100));
        AdvanceAiAim(shooter, hold, 0.5f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(target.State.IsAlive, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiLastSeenChecksDoNotOverrideAnExplicitMovementOrder()
    {
        HideObservedAiTarget(out SoldierActor shooter, out _, out _);
        Vector3 start = shooter.transform.position;
        var order = new SquadMoveOrder(start + Vector3.forward * 5, Vector3.forward, false, false);
        var path = new NavMeshPath();
        Assert.That(shooter.GetComponent<NavMeshAgent>().CalculatePath(order.Destination, path), Is.True);
        Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        float deadline = Time.realtimeSinceStartup + 4;
        while (Vector3.Distance(start, shooter.transform.position) < 1 && Time.realtimeSinceStartup < deadline)
        {
            world.Simulation.Tick(Time.deltaTime);
            shooter.StepAi(world, order, Time.deltaTime);
            yield return null;
        }
        Assert.That(Vector3.Distance(start, shooter.transform.position), Is.GreaterThanOrEqualTo(1));
        Assert.That(shooter.NavigationStatus, Is.EqualTo("MOVING TO HOLD"));
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator TakingAndReturningControlDiscardsTheOldActorsVisualMemory()
    {
        HideObservedAiTarget(out SoldierActor shooter, out _, out _);
        var hold = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        AdvanceAiAim(shooter, hold, 1);
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.Controlled, Is.SameAs(shooter));
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.TryCycleControl(), Is.True);
        AdvanceAiAim(shooter, hold, 0.6f);
        Assert.That(shooter.NavigationStatus, Is.EqualTo("HOLDING"));
        Assert.That(Vector3.Angle(shooter.transform.forward, hold.Facing), Is.LessThan(0.1f));
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DisablingCombatReleasesVisualMemoryRatherThanRevivingItLater()
    {
        HideObservedAiTarget(out SoldierActor shooter, out _, out _);
        var hold = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        AdvanceAiAim(shooter, hold, 1);
        PropertyInfo combat = typeof(PrototypeBootstrap).GetProperty(nameof(PrototypeBootstrap.CombatEnabled));
        combat.SetValue(world, false);
        AdvanceAiAim(shooter, hold, 0.6f);
        Assert.That(shooter.NavigationStatus, Is.EqualTo("HOLDING"));
        Assert.That(Vector3.Angle(shooter.transform.forward, hold.Facing), Is.LessThan(0.1f));
        combat.SetValue(world, true);
        AdvanceAiAim(shooter, hold, 0.6f);
        Assert.That(shooter.NavigationStatus, Is.EqualTo("HOLDING"));
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiCanAimItsActualRifleAtClearUpperAndLowerFloorTargets()
    {
        BeginAiSimulation();
        foreach (bool shooterUpstairs in new[] { false, true })
        {
            world.StartDefense();
            world.StepSimulation(12);
            world.Simulation.Tick(0.21f);
            SoldierActor shooter = world.Actors[1];
            SoldierActor target = world.Actors[3];
            Assert.That(NavMesh.SamplePosition(new Vector3(-8, 3.05f, 13.3f),
                out NavMeshHit upper, 0.3f, NavMesh.AllAreas), Is.True);
            Vector3 lower = new Vector3(-8, 0, 3.8f);
            Assert.That(shooter.GetComponent<NavMeshAgent>().Warp(shooterUpstairs ? upper.position : lower), Is.True);
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooterUpstairs ? lower : upper.position), Is.True);
            foreach (SoldierActor actor in world.Actors)
                if (actor != shooter && actor != target) actor.gameObject.SetActive(false);
            Vector3 aim = target.Eye - shooter.Eye;
            shooter.transform.rotation = Quaternion.LookRotation(new Vector3(aim.x, 0, aim.z));
            Physics.SyncTransforms();
            Assert.That(Vector3.Angle(shooter.transform.forward, aim), Is.GreaterThan(12),
                "The fixture must exercise the old yaw-only elevation deadlock.");
            Assert.That(Physics.Raycast(shooter.Eye, aim.normalized, out RaycastHit visible, aim.magnitude + 0.2f,
                ~0, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target),
                "A floor or stair obscuring the target is not an aim-elevation reproduction.");
            var order = new SquadMoveOrder(shooter.transform.position, shooter.transform.forward, false, false);
            SeedNextAiHit();
            for (int i = 0; i < 100 && shooter.State.Weapon.Rounds == 5; i++)
                AdvanceAiAim(shooter, order, 0.02f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
                shooterUpstairs ? "The upper-floor rifleman must lower his rifle to fire." :
                    "The ground-floor rifleman must raise his rifle to fire.");
            Assert.That(target.State.IsAlive, Is.False, "The shot must resolve from the actual muzzle, not just change a pose.");
            Transform rifle = shooter.transform.Find("Detailed prototype rifle");
            Assert.That(Vector3.Angle(rifle.forward, target.Eye - rifle.position), Is.LessThan(1),
                "The visible combat-placeholder rifle must follow the actual elevation target.");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH")))
            {
                Camera camera = Camera.main;
                camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
                camera.transform.position = shooter.transform.position + shooter.transform.right * 2.7f +
                    Vector3.up * 2.1f - shooter.transform.forward * 2.1f;
                camera.transform.LookAt(Vector3.Lerp(shooter.Eye, target.Eye, 0.28f));
                SaveRifleView(shooterUpstairs ? "ai-aiming-downstairs" : "ai-aiming-upstairs");
            }
        }
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiReverseOrderBrakesBeforeTravellingAgainstItsBodyHeading()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        foreach (SoldierActor other in world.Actors)
            if (other != actor) other.gameObject.SetActive(false);
        actor.StopMoving();
        actor.transform.rotation = Quaternion.identity;
        Vector3 start = actor.transform.position;
        var outbound = new SquadMoveOrder(start + Vector3.forward * 5, Vector3.forward, false, false);
        float deadline = Time.realtimeSinceStartup + 4;
        while (Vector3.Distance(start, actor.transform.position) < 0.9f &&
            Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            actor.StepAi(world, outbound, seconds);
            yield return null;
        }
        Assert.That(Vector3.Distance(start, actor.transform.position), Is.GreaterThanOrEqualTo(0.9f));
        NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
        Assert.That(agent.velocity.magnitude, Is.GreaterThan(2));
        var reverse = new SquadMoveOrder(start + Vector3.back * 4, Vector3.back, false, false);
        float maximumMisalignedSpeed = 0;
        bool stoppedForTurn = false;
        bool capturedBrake = false;
        bool capturedTurn = false;
        float elapsed = 0;
        Vector3 previous = actor.transform.position;
        while (elapsed < 1.5f)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            actor.StepAi(world, reverse, seconds);
            if (!capturedBrake && actor.NavigationStatus == "BRAKING TO TURN")
            {
                SaveAiCarryView(actor, "ai-route-reversal-braking");
                capturedBrake = true;
            }
            if (!capturedTurn && actor.NavigationStatus == "TURNING TO ROUTE")
            {
                SaveAiCarryView(actor, "ai-route-reversal-turning");
                capturedTurn = true;
            }
            yield return null;
            Vector3 movement = actor.transform.position - previous;
            movement.y = 0;
            float speed = movement.magnitude / Time.deltaTime;
            float angle = movement.sqrMagnitude < 0.000001f ? 0 :
                Vector3.Angle(actor.transform.forward, movement);
            if (angle > 75) maximumMisalignedSpeed = Mathf.Max(maximumMisalignedSpeed, speed);
            if (Vector3.Angle(actor.transform.forward, Vector3.back) > 35 && speed < 0.15f)
                stoppedForTurn = true;
            previous = actor.transform.position;
            elapsed += seconds;
        }
        TestContext.WriteLine($"Reverse-order maximum speed at body mismatch>75deg={maximumMisalignedSpeed:F3}," +
            $" stoppedForTurn={stoppedForTurn}, final={actor.transform.position}");
        Assert.That(maximumMisalignedSpeed, Is.LessThanOrEqualTo(0.2f),
            "A large-angle replacement must not send the rifleman backwards at normal running speed.");
        Assert.That(stoppedForTurn, Is.True);
        Assert.That(Vector3.Angle(actor.transform.forward, Vector3.back), Is.LessThan(15));
        Assert.That(agent.velocity.magnitude, Is.GreaterThan(1), "After turning the valid order must resume.");
        SaveAiCarryView(actor, "ai-route-reversal-resumed");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator AiBrakingReplacementAndPauseResumeUseTheLatestActualRoute()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        foreach (SoldierActor other in world.Actors)
            if (other != actor) other.gameObject.SetActive(false);
        actor.StopMoving();
        actor.transform.rotation = Quaternion.identity;
        Vector3 start = actor.transform.position;
        var outbound = new SquadMoveOrder(start + Vector3.forward * 5, Vector3.forward, false, false);
        var reverse = new SquadMoveOrder(start + Vector3.back * 4, Vector3.back, false, false);
        NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
        float deadline = Time.realtimeSinceStartup + 4;
        while (agent.velocity.magnitude < 2 && Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            actor.StepAi(world, outbound, seconds);
            yield return null;
        }
        Assert.That(agent.velocity.magnitude, Is.GreaterThanOrEqualTo(2));
        actor.StepAi(world, reverse, 0.02f);
        Assert.That(actor.NavigationStatus, Is.EqualTo("BRAKING TO TURN"));
        yield return null;
        world.SetPause(true);
        Vector3 pausedPosition = actor.transform.position;
        Quaternion pausedRotation = actor.transform.rotation;
        double pausedTime = world.Simulation.Elapsed;
        yield return new WaitForSecondsRealtime(0.15f);
        Assert.That(Vector3.Distance(actor.transform.position, pausedPosition), Is.LessThan(0.002f));
        Assert.That(Quaternion.Angle(actor.transform.rotation, pausedRotation), Is.LessThan(0.01f));
        Assert.That(world.Simulation.Elapsed, Is.EqualTo(pausedTime));
        world.SetPause(false);
        actor.StepAi(world, outbound, 0.02f);
        Assert.That(agent.destination.z, Is.EqualTo(outbound.Destination.z).Within(0.05f),
            "Replacing the pending reverse order must restore the new forward route, not its cached reverse path.");
        yield return null;
        actor.StepAi(world, reverse, 0.02f);
        world.SetPause(true);
        world.SetPause(false);
        actor.StepAi(world, reverse, 0.02f);
        Assert.That(actor.NavigationStatus, Is.EqualTo("TURNING TO ROUTE"));
        Vector3 turningPosition = actor.transform.position;
        float elapsed = 0;
        bool resumed = false;
        while (elapsed < 2)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            actor.StepAi(world, reverse, seconds);
            if (actor.NavigationStatus == "TURNING TO ROUTE")
                Assert.That(Vector3.Distance(actor.transform.position, turningPosition), Is.LessThan(0.03f),
                    "Pause must discard forward momentum while the body turns to the latest reverse route.");
            yield return null;
            resumed |= agent.velocity.z < -1;
            elapsed += seconds;
        }
        TestContext.WriteLine($"Replacement/pause route: start={start}, paused={pausedPosition}," +
            $" final={actor.transform.position}, velocity={agent.velocity}, resumed={resumed}");
        Assert.That(resumed, Is.True);
        Assert.That(actor.transform.position.z, Is.LessThan(turningPosition.z - 0.5f));
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator TakingControlDuringAiBrakingDiscardsItsPendingRouteAndMomentum()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        foreach (SoldierActor other in world.Actors)
            if (!other.Friendly) other.gameObject.SetActive(false);
        actor.StopMoving();
        actor.transform.rotation = Quaternion.identity;
        Vector3 start = actor.transform.position;
        var outbound = new SquadMoveOrder(start + Vector3.forward * 5, Vector3.forward, false, false);
        var reverse = new SquadMoveOrder(start + Vector3.back * 4, Vector3.back, false, false);
        NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
        float deadline = Time.realtimeSinceStartup + 4;
        while (agent.velocity.magnitude < 2 && Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            actor.StepAi(world, outbound, seconds);
            yield return null;
        }
        Assert.That(agent.velocity.magnitude, Is.GreaterThanOrEqualTo(2));
        actor.StepAi(world, reverse, 0.02f);
        Assert.That(actor.NavigationStatus, Is.EqualTo("BRAKING TO TURN"));
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.Controlled, Is.SameAs(actor));
        Assert.That(agent.hasPath, Is.False);
        Vector3 controlledPosition = actor.transform.position;
        for (int i = 0; i < 6; i++)
        {
            actor.MovePlayer(Vector3.zero, 0, 0.02f);
            yield return null;
        }
        Assert.That(Vector3.Distance(actor.transform.position, controlledPosition), Is.LessThan(0.02f),
            "A neutral newly controlled actor cannot coast along the obsolete AI route.");
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.Controlled, Is.Not.SameAs(actor));
        actor.StepAi(world, outbound, 0.02f);
        Assert.That(actor.NavigationStatus, Is.EqualTo("MOVING TO HOLD"),
            "Returning to AI must not continue the previous reverse-turn intent.");
        float elapsed = 0;
        while (elapsed < 0.8f)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            actor.StepAi(world, outbound, seconds);
            yield return null;
            elapsed += seconds;
        }
        Assert.That(actor.transform.position.z, Is.GreaterThan(controlledPosition.z + 0.3f));
        TestContext.WriteLine($"Braking/control return: held={controlledPosition}, final={actor.transform.position}");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator CasualtySelectionStopsASurvivorAlreadyBrakingForAnotherRoute()
    {
        BeginAiSimulation();
        SoldierActor casualty = world.Controlled;
        SoldierActor survivor = world.Actors[1];
        world.Actors[2].State.TakeDamage(100);
        foreach (SoldierActor other in world.Actors)
            if (!other.Friendly) other.gameObject.SetActive(false);
        survivor.StopMoving();
        survivor.transform.rotation = Quaternion.identity;
        Vector3 start = survivor.transform.position;
        var outbound = new SquadMoveOrder(start + Vector3.forward * 5, Vector3.forward, false, false);
        var reverse = new SquadMoveOrder(start + Vector3.back * 4, Vector3.back, false, false);
        NavMeshAgent agent = survivor.GetComponent<NavMeshAgent>();
        float deadline = Time.realtimeSinceStartup + 4;
        while (agent.velocity.magnitude < 2 && Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            survivor.StepAi(world, outbound, seconds);
            yield return null;
        }
        Assert.That(agent.velocity.magnitude, Is.GreaterThanOrEqualTo(2));
        survivor.StepAi(world, reverse, 0.02f);
        Assert.That(survivor.NavigationStatus, Is.EqualTo("BRAKING TO TURN"));
        casualty.State.TakeDamage(100);
        world.StepSimulation(SoldierState.LastStandDuration + 0.61f);
        Assert.That(world.Controlled, Is.SameAs(survivor));
        Assert.That(world.Simulation.InputLocked, Is.True);
        Assert.That(agent.hasPath, Is.False);
        Vector3 selectedPosition = survivor.transform.position;
        for (int i = 0; i < 6; i++)
        {
            world.StepSimulation(0.02f);
            yield return null;
        }
        Assert.That(Vector3.Distance(survivor.transform.position, selectedPosition), Is.LessThan(0.02f),
            "The casualty camera transition must not carry its newly selected survivor along an old AI route.");
        TestContext.WriteLine($"Casualty selected braking survivor at={selectedPosition}," +
            $" after={survivor.transform.position}, handoff={world.Simulation.HandoffElapsed:F3}");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator AiResumingPastAPathCornerTurnsTowardTheRemainingRoute()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.name = "Corner interruption navigation barrier";
        cover.transform.position = new Vector3(0, 1, 200);
        cover.transform.localScale = new Vector3(6, 2, 4);
        NavMeshObstacle obstacle = cover.AddComponent<NavMeshObstacle>();
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
        try
        {
            SoldierActor actor = world.Actors[1];
            foreach (SoldierActor other in world.Actors)
                if (other != actor) other.gameObject.SetActive(false);
            NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
            Assert.That(agent.Warp(new Vector3(-5, 0, 200)), Is.True);
            actor.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            var order = new SquadMoveOrder(new Vector3(5, 0, 200), Vector3.right, false, false);
            var path = new NavMeshPath();
            Assert.That(agent.CalculatePath(order.Destination, path), Is.True);
            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
            Assert.That(path.corners.Length, Is.GreaterThanOrEqualTo(4));
            float elapsed = 0;
            while (actor.transform.position.x < 0 && elapsed < 6)
            {
                float seconds = Mathf.Min(Time.deltaTime, 0.05f);
                world.Simulation.Tick(seconds);
                actor.StepAi(world, order, seconds);
                yield return null;
                elapsed += seconds;
            }
            Assert.That(actor.transform.position.x, Is.GreaterThanOrEqualTo(0),
                "The actor must physically pass the original first corner before interruption.");
            Vector3 remaining = agent.steeringTarget - actor.transform.position;
            remaining.y = 0;
            Vector3 interruption = actor.transform.position;
            var guard = new SquadMoveOrder(interruption, -remaining, false, false);
            for (int i = 0; i < 40; i++)
            {
                world.Simulation.Tick(0.02f);
                actor.StepAi(world, guard, 0.02f);
                yield return null;
            }
            Assert.That(Vector3.Angle(actor.transform.forward, remaining), Is.GreaterThan(150));
            elapsed = 0;
            float closestToOldCorner = Vector3.Distance(actor.transform.position, path.corners[1]);
            while (elapsed < 1.1f)
            {
                float seconds = Mathf.Min(Time.deltaTime, 0.05f);
                world.Simulation.Tick(seconds);
                actor.StepAi(world, order, seconds);
                yield return null;
                closestToOldCorner = Mathf.Min(closestToOldCorner,
                    Vector3.Distance(actor.transform.position, path.corners[1]));
                elapsed += seconds;
            }
            TestContext.WriteLine($"Corner resume: original={path.corners[1]}, interrupted={interruption}," +
                $" final={actor.transform.position}, heading={actor.transform.forward}," +
                $" remaining={remaining}, status={actor.NavigationStatus}, speed={agent.velocity.magnitude:F3}");
            Assert.That(Vector3.Angle(actor.transform.forward, remaining), Is.LessThan(35),
                "Resumed braking must turn toward the remaining live route, not the cached first corner behind it.");
            Assert.That(agent.velocity.x, Is.GreaterThan(0.5f));
            Assert.That(closestToOldCorner,
                Is.GreaterThan(Vector3.Distance(interruption, path.corners[1]) - 0.2f));
            while (Vector3.Distance(actor.transform.position, order.Destination) >= 0.55f && elapsed < 5)
            {
                float seconds = Mathf.Min(Time.deltaTime, 0.05f);
                world.Simulation.Tick(seconds);
                actor.StepAi(world, order, seconds);
                yield return null;
                elapsed += seconds;
            }
            Assert.That(Vector3.Distance(actor.transform.position, order.Destination), Is.LessThan(0.55f),
                "The remaining real path must reach its original goal after the interruption.");
        }
        finally
        {
            world.SetPause(true);
            lane.Remove();
            UnityEngine.Object.Destroy(data);
            UnityEngine.Object.Destroy(cover);
            UnityEngine.Object.Destroy(floor);
        }
    }

    [UnityTest]
    public IEnumerator AiTurnLimitsUseActualDisplacementEvenWhenStoppingToFaceAnOrder()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        actor.StopMoving();
        actor.transform.rotation = Quaternion.identity;
        var hold = new SquadMoveOrder(actor.transform.position, Vector3.right, false, false);
        world.Simulation.Tick(0.1f);
        actor.StepAi(world, hold, 0.1f);
        Assert.That(Vector3.Angle(Vector3.forward, actor.transform.forward),
            Is.EqualTo(4.2f * Mathf.Rad2Deg * 0.1f).Within(0.02f));
        actor.transform.rotation = Quaternion.identity;
        Vector3 before = actor.transform.position;
        actor.MovePlayer(Vector3.forward, 2.7f, 0.1f);
        Assert.That(Vector3.Distance(before, actor.transform.position), Is.GreaterThan(0.03f));
        world.Simulation.Tick(0.1f);
        actor.StepAi(world, hold, 0.1f);
        Assert.That(actor.State.IsMoving, Is.False, "The order stops navigation during this same step.");
        Assert.That(Vector3.Angle(Vector3.forward, actor.transform.forward),
            Is.EqualTo(3.3f * Mathf.Rad2Deg * 0.1f).Within(0.02f),
            "Clearing IsMoving cannot grant the faster stationary turn to a frame that actually moved.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiCarriesItsRifleDownWhileIdleAndActuallyWalkingWithoutAThreat()
    {
        BeginAiSimulation();
        SoldierActor actor = world.Actors[1];
        Transform rifle = actor.transform.Find("Detailed prototype rifle");
        foreach (Stance stance in new[] { Stance.Standing, Stance.Crouching, Stance.Prone })
        {
            Assert.That(actor.TrySetStance(stance), Is.True);
            var hold = new SquadMoveOrder(actor.transform.position, actor.transform.forward, false, false);
            AdvanceAiAim(actor, hold, 0.3f);
            Assert.That(rifle.forward.y, Is.LessThan(-0.3f), "Idle rifles must not remain level.");
            Assert.That(actor.Muzzle.y, Is.LessThan(rifle.position.y - 0.2f));
            Assert.That(actor.Muzzle.y, Is.GreaterThan(actor.transform.position.y + 0.05f),
                "Low carry must still keep the prone muzzle above the floor.");
            SaveAiCarryView(actor, "ai-low-carry-" + stance.ToString().ToLowerInvariant());
        }
        Assert.That(actor.TrySetStance(Stance.Standing), Is.True);
        Vector3 start = actor.transform.position;
        var move = new SquadMoveOrder(start + Vector3.forward * 5, Vector3.forward, false, false);
        float deadline = Time.realtimeSinceStartup + 3;
        while (Vector3.Distance(start, actor.transform.position) < 0.4f &&
            Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            actor.StepAi(world, move, seconds);
            Assert.That(rifle.forward.y, Is.LessThan(-0.3f));
            Assert.That(actor.State.Weapon.Rounds, Is.EqualTo(5));
            yield return null;
        }
        Assert.That(Vector3.Distance(start, actor.transform.position), Is.GreaterThanOrEqualTo(0.4f));
        SaveAiCarryView(actor, "ai-low-carry-walking");
        world.SetPause(true);
    }

    private void SaveAiCarryView(SoldierActor actor, string suffix)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"))) return;
        Camera camera = Camera.main;
        camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
        camera.transform.position = actor.transform.position + actor.transform.right * 2.5f +
            Vector3.up * 1.15f + actor.transform.forward;
        camera.transform.LookAt(actor.transform.position + Vector3.up * 0.9f);
        SaveRifleView(suffix);
    }

    [UnityTest]
    public IEnumerator AiCoarseFramesCannotCountRifleRaisingAsCompletedStableAim()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        world.Simulation.Tick(0.21f);
        SoldierActor shooter = world.Actors[1];
        SoldierActor target = world.Actors[3];
        foreach (SoldierActor actor in world.Actors)
            if (actor != shooter && actor != target) actor.gameObject.SetActive(false);
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(
            shooter.transform.position + Vector3.forward * 6), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        var hold = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        AdvanceAiAim(shooter, hold, 0.02f);
        foreach (float step in new[] { 0.25f, 0.25f, 0.02f })
        {
            world.Simulation.Tick(step);
            shooter.StepAi(world, hold, step);
        }
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5),
            "0.54 seconds since contact includes raising; it cannot contain the full 6m stable-aim interval.");
        AdvanceAiAim(shooter, hold, 0.12f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4),
            "Raising must delay, not permanently prevent, a legal physical shot.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiWaitsForContinuousStableAimBeforeSpendingItsFirstRound()
    {
        BeginAiSimulation();
        SeedNextAiHit();
        world.StartDefense();
        world.StepSimulation(12);
        world.Simulation.Tick(0.21f);
        SoldierActor shooter = world.Actors[1];
        SoldierActor target = world.Actors[3];
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.forward * 6), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        var order = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        Transform rifle = shooter.transform.Find("Detailed prototype rifle");
        Assert.That(rifle.forward.y, Is.LessThan(-0.3f), "The first shot must start from actual low carry.");
        SaveAiCarryView(shooter, "ai-low-carry-before-contact");
        Quaternion carry = rifle.rotation;
        AdvanceAiAim(shooter, order, 0.02f);
        Assert.That(Quaternion.Angle(carry, rifle.rotation), Is.GreaterThan(0.1f).And.LessThanOrEqualTo(4.81f));
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Beginning to raise is not firing readiness.");
        SaveAiCarryView(shooter, "ai-raising-after-contact");
        int raisingSteps = 0;
        while (Quaternion.Angle(rifle.rotation, Quaternion.LookRotation(target.Eye - rifle.position)) >= 0.1f &&
            raisingSteps++ < 30)
        {
            AdvanceAiAim(shooter, order, 0.02f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "No aim time can bypass physical raise readiness.");
        }
        Assert.That(raisingSteps, Is.LessThan(30));
        SaveAiCarryView(shooter, "ai-raised-before-stable-aim");
        SeedNextAiHit();
        for (int i = 0; i < 24; i++)
        {
            world.Simulation.Tick(0.02f);
            shooter.StepAi(world, order, 0.02f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5),
                "A clear ray and facing the target are not substitutes for continuous first-shot aim.");
        }
        for (int i = 0; i < 3; i++)
        {
            world.Simulation.Tick(0.02f);
            shooter.StepAi(world, order, 0.02f);
        }
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(target.State.IsAlive, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiMovementAndTargetChangeRestartContinuousAim()
    {
        BeginAiSimulation();
        SeedNextAiHit();
        world.StartDefense();
        world.StepSimulation(12);
        world.Simulation.Tick(0.21f);
        SoldierActor shooter = world.Actors[1];
        SoldierActor first = world.Actors[3];
        SoldierActor second = world.Actors[4];
        Assert.That(first.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.forward * 6), Is.True);
        Assert.That(second.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.forward * 7), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        var order = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        AdvanceAiAim(shooter, order, 0.3f);
        Vector3 before = shooter.transform.position;
        shooter.MovePlayer(Vector3.left, 2.7f, 0.1f);
        Assert.That(Vector3.Distance(before, shooter.transform.position), Is.GreaterThan(0.03f));
        AdvanceAiAim(shooter, order, 0.3f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Actual displacement must invalidate earlier aim.");
        first.gameObject.SetActive(false);
        Physics.SyncTransforms();
        AdvanceAiAim(shooter, order, 0.48f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "A new target cannot inherit the former target's aim.");
        AdvanceAiAim(shooter, order, 0.16f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(second.State.IsAlive, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiLosingItsFiringLaneRestartsAimWithoutSpendingAmmunition()
    {
        BeginAiSimulation();
        SeedNextAiHit();
        world.StartDefense();
        world.StepSimulation(12);
        world.Simulation.Tick(0.21f);
        SoldierActor shooter = world.Actors[1];
        SoldierActor target = world.Actors[3];
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.forward * 6), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        var order = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        AdvanceAiAim(shooter, order, 0.3f);
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.SetParent(world.transform);
        cover.transform.position = shooter.Eye + new Vector3(0, -0.29f, 0.7f);
        cover.transform.localScale = new Vector3(1, 0.5f, 0.1f);
        Physics.SyncTransforms();
        Assert.That(world.IsMuzzleObstructed(shooter), Is.True);
        AdvanceAiAim(shooter, order, 0.3f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        Assert.That(shooter.State.Weapon.IsCycling, Is.False);
        cover.SetActive(false);
        Physics.SyncTransforms();
        AdvanceAiAim(shooter, order, 0.48f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5), "Waiting behind cover cannot count as clear-lane aim.");
        AdvanceAiAim(shooter, order, 0.06f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(target.State.IsAlive, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiAlsoWaitsForItsBarrelToClearLowCover()
    {
        BeginAiSimulation();
        SeedNextAiHit();
        world.StartDefense();
        world.StepSimulation(12);
        SoldierActor shooter = world.Actors[1];
        SoldierActor target = world.Actors[3];
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.forward * 6), Is.True);
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.SetParent(world.transform);
        cover.transform.position = shooter.Eye + new Vector3(0, -0.29f, 0.7f);
        cover.transform.localScale = new Vector3(1, 0.5f, 0.1f);
        Physics.SyncTransforms();
        var order = new SquadMoveOrder(shooter.transform.position, Vector3.forward, false, false);
        shooter.StepAi(world, order, 0.02f);
        AdvanceAiAim(shooter, order, 0.4f);
        Assert.That(world.IsMuzzleObstructed(shooter), Is.True);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        Assert.That(target.State.Health, Is.EqualTo(100));
        cover.SetActive(false);
        Physics.SyncTransforms();
        AdvanceAiAim(shooter, order, 0.48f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        AdvanceAiAim(shooter, order, 0.06f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(target.State.IsAlive, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ContextXFocusesTheVisibleEnemyAndLongReleaseCancelsTheOrder()
    {
        BeginAiSimulation();
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        MethodInfo readInput = typeof(PrototypeBootstrap).GetMethod("ReadPlayerInput",
            BindingFlags.Instance | BindingFlags.NonPublic);
        IEnumerator PressX(float seconds)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.X));
            yield return null;
            Assert.That(keyboard.xKey.wasPressedThisFrame, Is.True);
            readInput.Invoke(world, new object[] { keyboard, mouse });
            if (seconds > 0) yield return new WaitForSecondsRealtime(seconds);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
        }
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
            SoldierActor target = world.Actors[3];
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(
                world.Controlled.transform.position + Vector3.forward * 6), Is.True);
            world.Controlled.transform.rotation = Quaternion.identity;
            Assert.That(world.TryOrderHold(new Vector3(5, 0, -3)), Is.True);
            Vector3 hold = world.Navigation.HoldPoint;
            Physics.SyncTransforms();
            yield return PressX(0);
            Assert.That(world.Order, Is.EqualTo("FOCUS"),
                "A visible enemy under the actual X ray must not be interpreted as distant ground.");
            Assert.That(world.Navigation.HoldPoint, Is.EqualTo(hold),
                "Fire priority must not silently replace the existing navigation destination.");
            StringAssert.Contains("集火", world.Notification);
            Font font = (Font)typeof(PrototypeHud).GetField("font", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(world.GetComponent<PrototypeHud>());
            var header = new GUIStyle { font = font, fontSize = 17, wordWrap = true };
            Assert.That(header.CalcHeight(
                new GUIContent($"命令：{world.OrderLabel} | 战斗：开启 | 9999.9秒"), 430),
                Is.LessThanOrEqualTo(38), "The actual focus label must fit the combat header.");
            yield return PressX(0.5f);
            Assert.That(world.Order, Is.EqualTo("FOLLOW"));
            Assert.That(world.Navigation.Holding, Is.False);
            yield return PressX(0);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.X));
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            world.SetPause(true);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            world.SetPause(false);
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.Order, Is.EqualTo("FOCUS"),
                "A press begun before pausing cannot become a release command after resuming.");
            Assert.That(world.TryCycleControl(), Is.True);
            Assert.That(world.FocusTarget, Is.SameAs(target), "The squad's priority survives control handoff.");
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
    public IEnumerator ContextOrdersUseTheActualFirstHitAndFortyFiveMetreGroundFallback()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        GameObject wall = null;
        try
        {
            SoldierActor leader = world.Controlled;
            Assert.That(leader.GetComponent<NavMeshAgent>().Warp(new Vector3(0, 0, 200)), Is.True);
            leader.transform.rotation = Quaternion.LookRotation(Vector3.right);
            world.AimRifle(false);
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(leader.Eye, Vector3.right, 65, ~0,
                QueryTriggerInteraction.Ignore), Is.False);
            Assert.That(world.TryIssueContextOrder(), Is.True);
            Assert.That(world.Navigation.HoldPoint.x, Is.EqualTo(45).Within(0.1f));
            Assert.That(NavMesh.SamplePosition(new Vector3(45, 0, 200), out NavMeshHit expectedGround,
                0.2f, NavMesh.AllAreas), Is.True);
            Assert.That(world.Navigation.HoldPoint.y, Is.EqualTo(expectedGround.position.y).Within(0.001f));
            SaveRifleView("context-x-fallback-ground");
            Vector3 hold = world.Navigation.HoldPoint;
            SoldierActor target = world.Actors[3];
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(new Vector3(65.2f, 0, 200)), Is.True);
            Physics.SyncTransforms();
            Assert.That(world.ContextOrderHint, Is.EqualTo("[X] 集火敌兵"));
            world.SetPause(true);
            Assert.That(world.ContextOrderHint, Is.Null);
            world.SetPause(false);
            world.StartShowcase();
            Assert.That(world.ContextOrderHint, Is.Null);
            world.EndShowcase();
            world.SetPause(false);
            world.AimRifle(false);
            Assert.That(world.TryIssueContextOrder(), Is.True,
                "The near surface of this hitbox is inside the 65 m command ray.");
            Assert.That(world.FocusTarget, Is.SameAs(target));
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(new Vector3(65.4f, 0, 200)), Is.True);
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(leader.Eye, Vector3.right, 65, ~0,
                QueryTriggerInteraction.Ignore), Is.False);
            Assert.That(world.ContextOrderHint, Is.Null, "The hint must use the same65m first-hit boundary as X.");
            Assert.That(world.TryIssueContextOrder(), Is.True);
            Assert.That(world.FocusTarget, Is.Null, "An enemy beyond the ray cannot replace the fallback order.");
            Assert.That(world.Navigation.HoldPoint, Is.EqualTo(hold));
            Assert.That(target.GetComponent<NavMeshAgent>().Warp(new Vector3(10, 0, 200)), Is.True);
            Physics.SyncTransforms();
            Assert.That(world.TryIssueContextOrder(), Is.True);
            SoldierActor friend = world.Actors[1];
            Assert.That(friend.GetComponent<NavMeshAgent>().Warp(new Vector3(3, 0, 200)), Is.True);
            Physics.SyncTransforms();
            Assert.That(world.ContextOrderHint, Is.Null, "A friendly first hit cannot advertise enemy focus.");
            Assert.That(world.TryIssueContextOrder(), Is.False);
            Assert.That(world.FocusTarget, Is.SameAs(target));
            Assert.That(friend.GetComponent<NavMeshAgent>().Warp(new Vector3(3, 0, 203)), Is.True);
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(4, 1.5f, 200);
            wall.transform.localScale = new Vector3(0.2f, 3, 4);
            Physics.SyncTransforms();
            Assert.That(world.ContextOrderHint, Is.Null, "No focus hint through a real wall.");
            Assert.That(world.TryIssueContextOrder(), Is.False,
                "A wall at eye height must not select the enemy behind it or snap to the floor below.");
            Assert.That(world.FocusTarget, Is.SameAs(target), "An invalid marker preserves the previous order.");
            Assert.That(world.Navigation.HoldPoint, Is.EqualTo(hold));
            StringAssert.Contains("标记位置无法通行", world.Notification);
            UnityEngine.Object.Destroy(wall);
            wall = null;
            yield return null;
            world.AimRifle(false);
            Assert.That(world.ContextOrderHint, Is.EqualTo("[X] 集火敌兵"));
            Assert.That(world.FocusTarget, Is.SameAs(target), "Reading a hint cannot change the active order.");
            leader.State.TakeDamage(100);
            Assert.That(world.ContextOrderHint, Is.Null, "Last stand cannot advertise squad commands.");
            world.StepSimulation(SoldierState.LastStandDuration + 0.1f);
            Assert.That(world.ContextOrderHint, Is.Null, "Casualty handoff cannot advertise squad commands.");
        }
        finally
        {
            if (wall != null) UnityEngine.Object.Destroy(wall);
            ReleaseAiRifleRangeLane(lane, data, floor);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator FocusOrdersPrioritizeActualVisibleTargetsWithoutSeeingThroughCover()
    {
        NavMeshDataInstance lane = CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor);
        GameObject wall = null;
        try
        {
            foreach (bool blocked in new[] { true, false })
            {
                PlaceAiRifleRangeActors(12, out SoldierActor shooter, out SoldierActor preferred);
                yield return null;
                SoldierActor nearer = world.Actors[4];
                nearer.gameObject.SetActive(true);
                Assert.That(nearer.GetComponent<NavMeshAgent>().Warp(new Vector3(6, 0, 203)), Is.True);
                if (blocked)
                {
                    wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.position = new Vector3(7, 1.5f, 200);
                    wall.transform.localScale = new Vector3(0.2f, 3, 1);
                }
                world.Controlled.transform.rotation = Quaternion.LookRotation(preferred.Eye - world.Controlled.Eye);
                world.AimRifle(false);
                Physics.SyncTransforms();
                Assert.That(world.TryIssueContextOrder(), Is.True);
                Assert.That(world.FocusTarget, Is.SameAs(preferred));
                SaveRifleView(blocked ? "context-x-personal-sight-blocked" : "context-x-visible-priority");
                var hold = new SquadMoveOrder(shooter.transform.position + Vector3.right * 20,
                    Vector3.right, false, false);
                SeedNextAiHit();
                AdvanceAiAim(shooter, hold, 0.9f);
                Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
                Assert.That(preferred.State.IsAlive, Is.EqualTo(blocked));
                Assert.That(nearer.State.IsAlive, Is.EqualTo(!blocked),
                    "Only a personally visible priority can override the ordinary nearer target.");
                preferred.RefreshVisuals(false);
                nearer.RefreshVisuals(false);
                SaveRifleView(blocked ? "context-x-ordinary-visible-impact" : "context-x-priority-impact");
                if (wall != null)
                {
                    wall.SetActive(false);
                    UnityEngine.Object.Destroy(wall);
                    wall = null;
                }
            }
        }
        finally
        {
            if (wall != null) UnityEngine.Object.Destroy(wall);
            ReleaseAiRifleRangeLane(lane, data, floor);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator LookingAroundDoesNotRotateFollowerSlots()
    {
        world.Navigation.Refresh(0);
        Vector3 first = world.Navigation.GetOrder(world.Actors[1]).Destination;
        Vector3 second = world.Navigation.GetOrder(world.Actors[2]).Destination;
        world.Controlled.transform.rotation = Quaternion.Euler(0, 170, 0);
        world.Navigation.Refresh(1);
        Assert.That(Vector3.Distance(first, world.Navigation.GetOrder(world.Actors[1]).Destination), Is.LessThan(0.01f));
        Assert.That(Vector3.Distance(second, world.Navigation.GetOrder(world.Actors[2]).Destination), Is.LessThan(0.01f));
        Assert.That(Vector3.Distance(first, second), Is.GreaterThanOrEqualTo(1.1f));
        yield return null;
    }

    [UnityTest]
    public IEnumerator HoldOrderAndRemainingMembersSlotSurviveControlHandoff()
    {
        Assert.That(world.TryOrderHold(new Vector3(5, 0, -3)), Is.True);
        world.Navigation.Refresh(0);
        Vector3 hold = world.Navigation.HoldPoint;
        Vector3 remainingMemberSlot = world.Navigation.GetOrder(world.Actors[2]).Destination;
        world.Simulation.SetPaused(false);
        Assert.That(world.TryCycleControl(), Is.True);
        world.Navigation.Refresh(1);
        Assert.That(world.Navigation.Holding, Is.True);
        Assert.That(world.Navigation.HoldPoint, Is.EqualTo(hold));
        Assert.That(world.Navigation.GetOrder(world.Actors[2]).Destination, Is.EqualTo(remainingMemberSlot));
        Assert.That(world.TryOrderHold(new Vector3(1000, 100, 1000)), Is.False);
        Assert.That(world.Navigation.HoldPoint, Is.EqualTo(hold));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FollowersActuallyClimbStairsAndStaySeparated()
    {
        BeginAiSimulation();
        Assert.That(NavMesh.SamplePosition(new Vector3(-8, 3.05f, 17), out NavMeshHit upper, 0.5f, NavMesh.AllAreas), Is.True);
        Assert.That(world.Controlled.GetComponent<NavMeshAgent>().Warp(upper.position), Is.True);
        yield return AdvanceUntil(() =>
            world.Actors[1].transform.position.y > 2.7f && world.Actors[2].transform.position.y > 2.7f &&
            Vector3.Distance(world.Actors[1].transform.position, upper.position) < 4.5f &&
            Vector3.Distance(world.Actors[2].transform.position, upper.position) < 4.5f, 40);
        Assert.That(Vector3.Distance(world.Actors[1].transform.position, world.Actors[2].transform.position),
            Is.GreaterThanOrEqualTo(0.65f));
    }

    [UnityTest]
    public IEnumerator HoldArrivesSettlesAndContinuesAnAiMembersReload()
    {
        BeginAiSimulation();
        SoldierActor old = world.Controlled;
        old.State.Weapon.Fire();
        old.State.Weapon.RequestReload();
        Assert.That(world.TryCycleControl(), Is.True);
        Assert.That(world.TryOrderHold(new Vector3(5, 0, -3)), Is.True);
        world.Navigation.Refresh(0);
        yield return AdvanceUntil(() => NearHoldSlots(), 25);
        Vector3 a = world.Actors[0].transform.position;
        Vector3 b = world.Actors[2].transform.position;
        double settleUntil = world.Simulation.Elapsed + 3;
        yield return AdvanceUntil(() => world.Simulation.Elapsed >= settleUntil &&
            !old.State.Weapon.IsReloading && !old.State.Weapon.ReloadQueued, 6);
        Assert.That(old.State.Weapon.Rounds, Is.EqualTo(5));
        Assert.That(Vector3.Distance(a, world.Actors[0].transform.position), Is.LessThan(0.15f));
        Assert.That(Vector3.Distance(b, world.Actors[2].transform.position), Is.LessThan(0.15f));
        Assert.That(Vector3.Distance(a, b), Is.GreaterThan(1.1f));
    }

    [UnityTest]
    public IEnumerator NearbyFollowersWaitThenRejoinWhenLeaderMovesAway()
    {
        BeginAiSimulation();
        Vector3 first = world.Actors[1].transform.position;
        Vector3 second = world.Actors[2].transform.position;
        double waitUntil = world.Simulation.Elapsed + 2;
        yield return AdvanceUntil(() => world.Simulation.Elapsed >= waitUntil, 3);
        Assert.That(Vector3.Distance(first, world.Actors[1].transform.position), Is.LessThan(0.15f));
        Assert.That(Vector3.Distance(second, world.Actors[2].transform.position), Is.LessThan(0.15f));
        Assert.That(world.Controlled.GetComponent<NavMeshAgent>().Warp(new Vector3(6, 0, -5)), Is.True);
        yield return AdvanceUntil(() =>
            Vector3.Distance(world.Actors[1].transform.position, world.Controlled.transform.position) < 4.5f &&
            Vector3.Distance(world.Actors[2].transform.position, world.Controlled.transform.position) < 4.5f, 15);
        Assert.That(Vector3.Distance(first, world.Actors[1].transform.position), Is.GreaterThan(1));
    }

    [UnityTest]
    public IEnumerator FollowersReachUpperFloorHoldWhileLeaderStaysDownstairs()
    {
        BeginAiSimulation();
        Assert.That(world.TryOrderHold(new Vector3(-8, 3.05f, 17)), Is.True);
        world.Navigation.Refresh(0);
        yield return AdvanceUntil(() => NearHoldSlots() &&
            world.Actors[1].transform.position.y > 2.7f && world.Actors[2].transform.position.y > 2.7f, 40);
        Assert.That(world.Controlled.transform.position.y, Is.LessThan(0.5f));
        Assert.That(Vector3.Distance(world.Actors[1].transform.position, world.Actors[2].transform.position),
            Is.GreaterThan(1.1f));
    }

    [UnityTest]
    public IEnumerator UpperFloorHoldSurvivesPhysicalLeaderCasualtyDuringStairAscent()
    {
        BeginAiSimulation();
        UnityEngine.Random.InitState(1937);
        SoldierActor leader = world.Controlled;
        Assert.That(world.TryOrderHold(new Vector3(-8, 3.05f, 17)), Is.True);
        yield return AdvanceUntil(() => world.Actors[1].transform.position.y > 0.5f ||
            world.Actors[2].transform.position.y > 0.5f, 25);
        Vector3 hold = world.Navigation.HoldPoint;
        SoldierActor shooter = world.Actors[3];
        Assert.That(shooter.GetComponent<NavMeshAgent>().Warp(
            leader.transform.position + Vector3.right * 3), Is.True);
        shooter.StopMoving();
        shooter.transform.rotation = Quaternion.LookRotation(leader.Eye - shooter.Eye);
        Physics.SyncTransforms();
        Vector3 sight = leader.Eye - shooter.Eye;
        Assert.That(Physics.Raycast(shooter.Eye, sight.normalized, out RaycastHit visible,
            sight.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(leader));
        PropertyInfo combat = typeof(PrototypeBootstrap).GetProperty(nameof(PrototypeBootstrap.CombatEnabled));
        combat.SetValue(world, true);
        try
        {
            var guard = new SquadMoveOrder(shooter.transform.position, shooter.transform.forward, false, false);
            for (int i = 0; leader.State.Health > 0 && i < 1500; i++)
                AdvanceAiAim(shooter, guard, 0.02f);
            Assert.That(leader.State.Health, Is.Zero, "A normal physical AI shot must cause the leader casualty.");
            Assert.That(shooter.State.Weapon.Rounds, Is.LessThan(5));
        }
        finally
        {
            combat.SetValue(world, false);
        }
        yield return AdvanceUntil(() => world.Controlled != leader && !world.Simulation.IsHandoffActive, 8);
        Assert.That(leader.HasFallenVisual, Is.True);
        Assert.That(world.Navigation.Holding, Is.True);
        Assert.That(world.Navigation.HoldPoint, Is.EqualTo(hold));
        SoldierActor remaining = world.Controlled == world.Actors[1] ? world.Actors[2] : world.Actors[1];
        SquadMoveOrder order = world.Navigation.GetOrder(remaining);
        Assert.That(order.Reachable, Is.True);
        yield return AdvanceUntil(() => remaining.transform.position.y > 2.7f &&
            Vector3.Distance(remaining.transform.position, order.Destination) <= 0.6f &&
            remaining.NavigationStatus == "HOLDING", 35);
        Assert.That(world.Navigation.GetOrder(remaining).Destination, Is.EqualTo(order.Destination));
        Assert.That(leader.HasFallenVisual, Is.True);
        TestContext.WriteLine("STAIR CASUALTY: physical AI leader kill, normal handoff, surviving follower actually reaches the retained upper hold.");
    }

    [UnityTest]
    public IEnumerator DistantFollowerUsesStaminaButDoesNotSprintWhileReloading()
    {
        BeginAiSimulation();
        SoldierActor follower = world.Actors[1];
        Assert.That(world.Controlled.GetComponent<NavMeshAgent>().Warp(new Vector3(8, 0, -12)), Is.True);
        yield return AdvanceUntil(() => follower.State.IsSprinting && follower.State.Stamina < 99.5f, 8);
        Assert.That(world.Navigation.GetOrder(follower).CatchUp, Is.True);
        follower.State.Weapon.Fire();
        follower.State.Weapon.RequestReload();
        world.StepSimulation(0.02f);
        Assert.That(follower.State.IsSprinting, Is.False);
        Assert.That(follower.State.IsMoving, Is.True);
    }

    [UnityTest]
    public IEnumerator DefenseDeploysRealAttackersThatAdvanceAndCaptureTheDepot()
    {
        BeginAiSimulation();
        world.StartDefense();
        Time.timeScale = 4;
        // Remove defenders from perception and occupancy without changing the living-roster fixture.
        for (int i = 0; i < 3; i++)
        {
            Assert.That(world.Actors[i].GetComponent<NavMeshAgent>().Warp(new Vector3(-12 + i, 0, -18)), Is.True);
            world.Actors[i].gameObject.SetActive(false);
        }
        yield return AdvanceUntil(() => world.Mission.CurrentWave == 1, 15);
        Assert.That(world.LivingEnemies, Is.EqualTo(3));
        Vector3 spawn = world.Actors[3].transform.position;
        yield return AdvanceUntil(() => Vector3.Distance(spawn, world.Actors[3].transform.position) > 3, 8);
        yield return AdvanceUntil(() => world.Mission.Finished, 65);
        Assert.That(world.Mission.Failure, Is.EqualTo(DefenseFailure.PositionOverrun));
        Assert.That(world.Simulation.Paused, Is.True);
        Assert.That(world.Mission.Capture, Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator DefenseCompletesAllWavesFreezesAndRestartsWithANewSquad()
    {
        BeginAiSimulation();
        world.StartDefense();
        SoldierActor old = world.Controlled;
        old.State.Weapon.Fire();
        world.StepSimulation(12);
        for (int wave = 1; wave <= 3; wave++)
        {
            Assert.That(world.Mission.CurrentWave, Is.EqualTo(wave));
            Assert.That(world.LivingEnemies, Is.EqualTo(wave + 2));
            foreach (SoldierActor actor in world.Actors)
                if (!actor.Friendly) actor.State.TakeDamage(100);
            world.StepSimulation(0.02f);
            if (wave < 3) world.StepSimulation(8);
        }
        Assert.That(world.Mission.Phase, Is.EqualTo(DefensePhase.Won));
        Assert.That(world.EnemyCasualties, Is.EqualTo(12));
        double elapsed = world.Mission.Elapsed;
        world.SetPause(false);
        world.StepSimulation(10);
        Assert.That(world.Simulation.Paused, Is.True);
        Assert.That(world.Mission.Elapsed, Is.EqualTo(elapsed));
        world.StartDefense();
        Assert.That(world.Controlled, Is.Not.SameAs(old));
        Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(5));
        Assert.That(world.LivingFriends, Is.EqualTo(3));
        Assert.That(world.LivingEnemies, Is.Zero);
        Assert.That(world.Mission.Phase, Is.EqualTo(DefensePhase.Preparing));
        Assert.That(world.Mission.Elapsed, Is.Zero);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DefensePauseFreezesCountdownAndPlayerHitsRemainLethal()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.SetPause(true);
        world.StepSimulation(30);
        Assert.That(world.Mission.PhaseRemaining, Is.EqualTo(12));
        Assert.That(world.Mission.Elapsed, Is.Zero);
        world.Simulation.SetPaused(false);
        world.StepSimulation(12);
        SoldierActor attacker = world.Actors[3];
        world.ResolveShot(world.Controlled, attacker.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(attacker.State.IsAlive, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DefenseCombatRunsToAResultWithActualAiCasualties()
    {
        BeginAiSimulation();
        world.StartDefense();
        Time.timeScale = 4;
        UnityEngine.Random.State previous = UnityEngine.Random.state;
        UnityEngine.Random.InitState(1937);
        try
        {
            bool capturedCombat = false;
            yield return AdvanceUntil(() =>
            {
                if (!capturedCombat && world.Mission.Elapsed >= 20)
                {
                    SaveRifleView("defense-actual-ai-combat");
                    capturedCombat = true;
                }
                return world.Mission.Finished && !world.Simulation.IsCasualtyActive;
            }, 185);
            Assert.That(world.EnemyCasualties, Is.GreaterThan(0));
            Assert.That(world.Mission.Elapsed, Is.LessThanOrEqualTo(180.5));
            Assert.That(world.Simulation.Paused, Is.True);
            TestContext.WriteLine($"Actual AI defense: {world.Mission.Phase}/{world.Mission.Failure}; " +
                $"{world.Mission.Elapsed:F2}s; wave {world.Mission.CurrentWave}; " +
                $"enemy casualties {world.EnemyCasualties}; friendly survivors {world.LivingFriends}.");
            foreach (SoldierActor actor in world.Actors)
                if (actor.State.IsAlive)
                    TestContext.WriteLine($"{actor.State.Name}: player={actor.State.IsPlayerControlled}, " +
                        $"position={actor.transform.position}, health={actor.State.Health}, " +
                        $"rounds={actor.State.Weapon.Rounds}, status={actor.NavigationStatus}.");
            SaveRifleView("defense-actual-ai-outcome");
        }
        finally { UnityEngine.Random.state = previous; }
    }

    [UnityTest]
    public IEnumerator ResultWaitsForDyingAndAllowsPauseToResumeItsClock()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        world.Mission.Tick(167.9f, world.LivingFriends, world.LivingEnemies, 0, 0);
        SoldierActor casualty = world.Controlled;
        casualty.State.TakeDamage(100);
        world.StepSimulation(0.2f);
        Assert.That(world.Mission.Failure, Is.EqualTo(DefenseFailure.TimeExpired));
        Assert.That(casualty.State.IsDying, Is.True);
        Assert.That(world.Simulation.Paused, Is.False,
            "A drill finishing during the last stand must not freeze the casualty sequence.");
        float remaining = casualty.State.DyingRemaining;
        world.SetPause(true);
        world.StepSimulation(20);
        Assert.That(casualty.State.DyingRemaining, Is.EqualTo(remaining));
        world.SetPause(false);
        Assert.That(world.Simulation.Paused, Is.False);
        world.StepSimulation(1.3f);
        Assert.That(world.Simulation.IsHandoffActive, Is.True);
        Assert.That(world.Simulation.Paused, Is.False);
        world.StepSimulation(2.91f);
        Assert.That(world.Simulation.IsCasualtyActive, Is.False);
        Assert.That(world.Simulation.Paused, Is.True);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DrillDamageHitFeedbackAndMuteSurviveTheEncounterFlow()
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        SoldierActor attacker = world.Actors[3];
        world.ResolveShot(attacker, world.Controlled.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(world.Controlled.State.Health, Is.EqualTo(65));
        Assert.That(world.Feedback.ShowingDamage, Is.True);
        world.ResolveShot(world.Controlled, attacker.Eye - Vector3.forward * 2, Vector3.forward);
        Assert.That(attacker.State.IsAlive, Is.False);
        Assert.That(world.Feedback.ShowingHit, Is.True);
        Assert.That(world.Feedback.Recoil, Is.EqualTo(1));
        world.Feedback.ToggleSound();
        Assert.That(world.Feedback.SoundEnabled, Is.False);
        world.StartDefense();
        Assert.That(world.Feedback.SoundEnabled, Is.False);
        Assert.That(world.Feedback.ShowingHit, Is.False);
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ArtRetainsNormalMappedSurfacesWithoutHundredsOfStaticDraws()
    {
        Transform geometry = world.transform.Find("Graybox - baked navigation geometry");
        int visible = 0;
        int normalMapped = 0;
        int photographic = 0;
        foreach (MeshRenderer renderer in geometry.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled) continue;
            visible++;
            Texture normal = renderer.sharedMaterial.HasProperty("_BumpMap") ?
                renderer.sharedMaterial.GetTexture("_BumpMap") : null;
            if (normal != null && normal.width > 1)
            {
                normalMapped++;
                Assert.That(renderer.sharedMaterial.IsKeywordEnabled("_NORMALMAP"), Is.True, renderer.sharedMaterial.name);
                Assert.That(renderer.sharedMaterial.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), Is.True, renderer.sharedMaterial.name);
                if (renderer.sharedMaterial.IsKeywordEnabled("_OCCLUSIONMAP") &&
                    renderer.sharedMaterial.GetTexture("_BaseMap").width >= 1024) photographic++;
            }
        }
        Assert.That(visible, Is.LessThanOrEqualTo(24));
        Assert.That(normalMapped, Is.GreaterThanOrEqualTo(5));
        Assert.That(photographic, Is.GreaterThanOrEqualTo(2));
        yield return null;
    }

    [UnityTest]
    public IEnumerator VisualShowcaseChangesViewWithoutResettingTheSquad()
    {
        world.Controlled.State.Weapon.Fire();
        world.StartShowcase();
        yield return null;
        Assert.That(world.ShowcaseView, Is.True);
        Assert.That(world.Simulation.Paused, Is.True);
        Vector3 first = Camera.main.transform.position;
        world.NextShowcase();
        yield return null;
        Assert.That(Vector3.Distance(first, Camera.main.transform.position), Is.GreaterThan(10));
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        bool open = door.OpenRequested;
        double elapsed = world.Simulation.Elapsed;
        for (int i = 0; i < 3; i++)
        {
            world.NextShowcase();
            yield return null;
        }
        Assert.That(world.ShowcaseCaption, Is.EqualTo("门口通行空间"));
        foreach (Collider part in door.GetComponentsInChildren<Collider>())
        {
            Vector3 viewport = Camera.main.WorldToViewportPoint(part.bounds.center);
            Assert.That(viewport.z, Is.GreaterThan(0));
            Assert.That(viewport.x, Is.InRange(0.05f, 0.95f), part.name);
            Assert.That(viewport.y, Is.InRange(0.1f, 0.95f), part.name);
            Vector3 direction = part.bounds.center - Camera.main.transform.position;
            Assert.That(Physics.Raycast(Camera.main.transform.position, direction.normalized,
                out RaycastHit visible, direction.magnitude + 0.1f, ~0,
                QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(visible.collider.GetComponentInParent<PrototypeDoor>(), Is.SameAs(door),
                $"{part.name} closeup blocked by {visible.collider.name}.");
        }
        Assert.That(door.OpenRequested, Is.EqualTo(open));
        Assert.That(world.Simulation.Elapsed, Is.EqualTo(elapsed));
        world.NextShowcase();
        yield return null;
        Assert.That(Camera.main.transform.position, Is.EqualTo(first));
        world.EndShowcase();
        yield return null;
        Assert.That(world.ShowcaseView, Is.False);
        Assert.That(world.Simulation.Paused, Is.True);
        Assert.That(Vector3.Distance(Camera.main.transform.position, world.Controlled.Eye), Is.LessThan(0.01f));
        Assert.That(world.Controlled.State.Weapon.Rounds, Is.EqualTo(4));
    }

    [UnityTest]
    public IEnumerator RestartingDrillsReusesGeneratedCharacterMeshes()
    {
        Transform body = world.Actors[1].transform.Find("Segmented placeholder uniform");
        Mesh mesh = null;
        foreach (MeshFilter filter in body.GetComponentsInChildren<MeshFilter>())
            if (filter.GetComponent<MeshRenderer>().enabled) { mesh = filter.sharedMesh; break; }
        Assert.That(mesh, Is.Not.Null);
        world.StartDefense();
        Transform nextBody = world.Actors[1].transform.Find("Segmented placeholder uniform");
        bool reused = false;
        foreach (MeshFilter filter in nextBody.GetComponentsInChildren<MeshFilter>())
            if (filter.GetComponent<MeshRenderer>().enabled && filter.sharedMesh == mesh) reused = true;
        Assert.That(reused, Is.True);
        world.SetPause(true);
        yield return null;
    }

    internal static void SaveRifleView(string name)
    {
        string output = Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH");
        if (string.IsNullOrEmpty(output)) return;
        Assert.That(SystemInfo.graphicsDeviceType,
            Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null), "Rifle captures require a real graphics device.");
        Camera camera = Camera.main;
        var target = new RenderTexture(1440, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { antiAliasing = 4 };
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        float aspect = camera.aspect;
        try
        {
            System.IO.Directory.CreateDirectory(output);
            Assert.That(target.Create(), Is.True);
            camera.aspect = target.width / (float)target.height;
            if (camera.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var data) &&
                data.renderType == UnityEngine.Rendering.Universal.CameraRenderType.Base && data.cameraStack.Count > 0)
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = target });
            else
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            ReviewImage.Save(System.IO.Path.Combine(output, name + ".ppm"),
                image.GetPixels32(), target.width, target.height);
        }
        finally
        {
            camera.aspect = aspect;
            RenderTexture.active = previous;
            target.Release();
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(image);
        }
    }

    private SoldierActor PreparePlayerShot()
    {
        world.enabled = false;
        world.Simulation.SetPaused(false);
        world.Simulation.Tick(0.36f);
        SoldierActor target = world.Actors[3];
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(world.Controlled.transform.position + Vector3.forward * 6), Is.True);
        world.Controlled.transform.rotation = Quaternion.identity;
        world.Controlled.Pitch = 0;
        Physics.SyncTransforms();
        world.AimRifle(false);
        return target;
    }

    private NavMeshDataInstance CreateAiRifleRangeLane(out NavMeshData data, out GameObject floor)
    {
        BeginAiSimulation();
        floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Physical rifle range test lane";
        floor.transform.position = new Vector3(0, -0.1f, 200);
        floor.transform.localScale = new Vector3(260, 0.2f, 12);
        var sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = Matrix4x4.TRS(floor.transform.position, Quaternion.identity, Vector3.one),
                size = floor.transform.localScale,
                area = 0
            }
        };
        data = NavMeshBuilder.BuildNavMeshData(
            NavMesh.GetSettingsByID(world.Controlled.GetComponent<NavMeshAgent>().agentTypeID),
            sources, new Bounds(new Vector3(0, 0, 200), new Vector3(260, 5, 12)),
            Vector3.zero, Quaternion.identity);
        Assert.That(data, Is.Not.Null);
        NavMeshDataInstance lane = NavMesh.AddNavMeshData(data);
        Assert.That(lane.valid, Is.True);
        return lane;
    }

    private void PlaceAiRifleRangeActors(float distance, out SoldierActor shooter, out SoldierActor target)
    {
        world.StartDefense();
        world.StepSimulation(12);
        world.Simulation.Tick(0.21f);
        shooter = world.Actors[1];
        target = world.Actors[3];
        for (int i = 0; i < world.Actors.Count; i++)
        {
            SoldierActor actor = world.Actors[i];
            if (actor == shooter || actor == target) continue;
            if (!actor.Friendly) actor.gameObject.SetActive(false);
            else
            {
                Assert.That(actor.GetComponent<NavMeshAgent>().Warp(new Vector3(-4 - i * 2, 0, 203)), Is.True);
                actor.StopMoving();
            }
        }
        Assert.That(shooter.GetComponent<NavMeshAgent>().Warp(new Vector3(0, 0, 200)), Is.True);
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(shooter.transform.position + Vector3.right * distance), Is.True);
        shooter.transform.rotation = Quaternion.LookRotation(Vector3.right);
        shooter.StopMoving();
        Physics.SyncTransforms();
        Vector3 sight = target.Eye - shooter.Eye;
        Assert.That(sight.magnitude, Is.EqualTo(distance).Within(0.001f));
        Assert.That(Physics.Raycast(shooter.Eye, sight.normalized, out RaycastHit visible,
            sight.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
        Assert.That(world.IsMuzzleObstructed(shooter), Is.False);
    }

    private void ReleaseAiRifleRangeLane(NavMeshDataInstance lane, NavMeshData data, GameObject floor)
    {
        world.Simulation.SetPaused(true);
        foreach (SoldierActor actor in world.Actors)
            actor.GetComponent<NavMeshAgent>().enabled = false;
        lane.Remove();
        UnityEngine.Object.Destroy(data);
        UnityEngine.Object.Destroy(floor);
    }

    private SoldierActor PrepareAiRifleFollowup(float distance, out SquadMoveOrder hold)
    {
        PlaceAiRifleRangeActors(20, out SoldierActor shooter, out SoldierActor firstTarget);
        hold = new SquadMoveOrder(shooter.transform.position, Vector3.right, false, false);
        SeedNextAiHit();
        AdvanceAiAim(shooter, hold, 0.8f);
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(4));
        Assert.That(firstTarget.State.IsAlive, Is.False);
        firstTarget.RefreshVisuals(false);
        world.Simulation.Tick(0.7f);
        Assert.That(shooter.State.Weapon.IsCycling, Is.False);
        SoldierActor nextTarget = world.Actors[4];
        nextTarget.gameObject.SetActive(true);
        Assert.That(nextTarget.GetComponent<NavMeshAgent>().Warp(
            shooter.transform.position + Vector3.right * distance), Is.True);
        Physics.SyncTransforms();
        Vector3 sight = nextTarget.Eye - shooter.Eye;
        Assert.That(Physics.Raycast(shooter.Eye, sight.normalized, out RaycastHit visible,
            sight.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(nextTarget));
        SeedNextAiHit();
        return shooter;
    }

    [UnityTest]
    public IEnumerator AiOpensAClosedDoorAndWalksThroughInsteadOfCrossingItsPanel()
    {
        BeginAiSimulation();
        PrototypeDoor door = PrepareDoorRoute(true, out SoldierActor walker, out Vector3 destination);
        Collider panel = door.GetComponentInChildren<Collider>();
        for (int i = 0; i < 5; i++) yield return null;
        Vector3 start = walker.transform.position;
        Assert.That(Physics.Raycast(start + Vector3.up, Vector3.forward, out RaycastHit shut,
            4, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(shut.collider, Is.SameAs(panel), "The reproduction must start with a physically shut door.");
        bool capture = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHANHE_RIFLE_REVIEW_PATH"));
        if (capture)
        {
            Camera camera = Camera.main;
            camera.transform.Find("Detailed prototype rifle").gameObject.SetActive(false);
            camera.transform.position = new Vector3(3.8f, 2.5f, 5.5f);
            camera.transform.LookAt(new Vector3(1.35f, 1, 10));
            SaveRifleView("door-closed-before");
        }
        var order = new SquadMoveOrder(destination, Vector3.forward, false, false);
        Vector3 previous = walker.transform.position;
        float deadline = Time.realtimeSinceStartup + 6;
        float greatestPanelOverlap = 0;
        bool capturedOpening = false;
        while (Vector3.Distance(walker.transform.position, destination) > 0.55f &&
            Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            walker.StepAi(world, order, seconds);
            door.Step(seconds);
            Physics.SyncTransforms();
            if (capture && !capturedOpening && Vector3.Angle(panel.transform.right, Vector3.right) > 25)
            {
                SaveRifleView("door-opening-while-waiting");
                capturedOpening = true;
            }
            if (Physics.ComputePenetration(walker.GetComponent<CapsuleCollider>(),
                walker.transform.position, walker.transform.rotation, panel,
                panel.transform.position, panel.transform.rotation, out _, out float depth))
                greatestPanelOverlap = Mathf.Max(greatestPanelOverlap, depth);
            Assert.That(Vector3.Distance(previous, walker.transform.position),
                Is.LessThanOrEqualTo(2.7f * Time.deltaTime + 0.06f),
                "Door passage must retain actual frame-time walking speed, not snap across a link.");
            previous = walker.transform.position;
            yield return null;
        }
        Assert.That(Vector3.Distance(walker.transform.position, destination), Is.LessThan(0.55f),
            $"A closed door must not strand a valid movement order. Status: {walker.NavigationStatus}");
        Assert.That(Mathf.Abs(Vector3.Dot(panel.transform.right, Vector3.forward)), Is.GreaterThan(0.98f),
            "The AI must actually open the physical leaf before passing.");
        Assert.That(greatestPanelOverlap, Is.LessThan(0.01f), "Walking must not cross the moving door panel.");
        if (capture) SaveRifleView("door-open-after-walk");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator PlayerCanOperateTheActualDoorFrameWithTheSameFInputAsItsLeaf()
    {
        BeginAiSimulation();
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        Collider panel = door.GetComponentInChildren<Collider>();
        SoldierActor player = world.Controlled;
        foreach (SoldierActor actor in world.Actors)
            if (actor != player) actor.gameObject.SetActive(false);
        Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(1.4f, 0, 7.8f)), Is.True);
        player.transform.rotation = Quaternion.identity;
        player.Pitch = -Mathf.Atan2(2.65f - player.Eye.y, 10 - player.Eye.z) * Mathf.Rad2Deg;
        Camera camera = Camera.main;
        camera.transform.SetPositionAndRotation(player.Eye, Quaternion.Euler(player.Pitch, 0, 0));
        Physics.SyncTransforms();
        Assert.That(Physics.Raycast(camera.transform.position, camera.transform.forward,
            out RaycastHit frame, 3, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(frame.collider.name, Is.EqualTo("Door lintel"));
        Transform frameParent = frame.collider.transform.parent;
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
            // Recreate the old ownership without changing the physical frame.
            frame.collider.transform.SetParent(world.transform, true);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            yield return null;
            Assert.That(keyboard.fKey.wasPressedThisFrame, Is.True);
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(Physics.Raycast(camera.transform.position, camera.transform.forward,
                out RaycastHit original, 3, ~0, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(original.collider, Is.SameAs(frame.collider));
            Assert.That(door.OpenRequested, Is.True, "An unregistered frame must not toggle the door.");
            frame.collider.transform.SetParent(frameParent, true);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(world.DoorInteractionHint, Is.EqualTo("[F] 关门"));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            yield return null;
            Assert.That(keyboard.fKey.wasPressedThisFrame, Is.True);
            readInput.Invoke(world, new object[] { keyboard, mouse });
            Assert.That(door.OpenRequested, Is.False,
                $"F must change the door request: {world.Notification}; player={player.transform.position}.");
            door.Step(0.1f);
            Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.LessThan(85),
                $"The requested close must move the leaf: {panel.name}; player={player.transform.position}.");
            Assert.That(world.DoorInteractionHint, Is.EqualTo("[F] 开门"),
                "The prompt must describe the same requested state that F changed.");
        }
        finally
        {
            frame.collider.transform.SetParent(frameParent, true);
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
    public IEnumerator PhysicalDoorFrameStaysClearOfTheLeafInBothOpeningDirections()
    {
        BeginAiSimulation();
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        foreach (SoldierActor actor in world.Actors) actor.gameObject.SetActive(false);
        Collider panel = door.GetComponentInChildren<Collider>();
        Collider[] colliders = door.GetComponentsInChildren<Collider>();
        foreach (float side in new[] { -1f, 1f })
        {
            door.Toggle();
            door.Step(2);
            door.Toggle(door.transform.position + Vector3.forward * side * 3);
            for (int step = 0; step < 46; step++)
            {
                door.Step(2f / 103);
                foreach (Collider frame in colliders)
                    if (frame != panel)
                        Assert.That(Physics.ComputePenetration(panel, panel.transform.position,
                            panel.transform.rotation, frame, frame.transform.position, frame.transform.rotation,
                            out _, out float depth), Is.False, $"{frame.name}: leaf penetration {depth}.");
            }
        }
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DoorHintUsesActualFrameOrLeafFirstHitsRangeAndPlayerAvailability()
    {
        BeginAiSimulation();
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        SoldierActor player = world.Controlled;
        foreach (SoldierActor actor in world.Actors)
            if (actor != player) actor.gameObject.SetActive(false);
        Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(1.4f, 0, 12.5f)), Is.True);
        Camera camera = Camera.main;
        foreach (string part in new[] { "Door lintel", "Door left jamb", "Door right jamb" })
        {
            Collider frame = door.transform.Find(part).GetComponent<Collider>();
            Physics.SyncTransforms();
            camera.transform.position = player.Eye;
            camera.transform.LookAt(frame.bounds.center + Vector3.forward * 0.2f);
            Assert.That(Physics.Raycast(camera.transform.position, camera.transform.forward,
                out RaycastHit hit, 3, ~0, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(hit.collider, Is.SameAs(frame), "The frame must be the actual first hit.");
            Assert.That(world.DoorInteractionHint, Is.EqualTo("[F] 关门"));
        }
        Collider panel = door.GetComponentInChildren<Collider>();
        Assert.That(player.GetComponent<NavMeshAgent>().Warp(new Vector3(1.35f, 0, 11.1f)), Is.True);
        Physics.SyncTransforms();
        camera.transform.position = player.Eye;
        camera.transform.LookAt(panel.bounds.center + Vector3.up * 0.4f);
        Assert.That(Physics.Raycast(camera.transform.position, camera.transform.forward,
            out RaycastHit leaf, 3, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(leaf.collider, Is.SameAs(panel));
        Assert.That(world.DoorInteractionHint, Is.EqualTo("[F] 关门"));

        camera.transform.SetPositionAndRotation(new Vector3(1.4f, 2.65f, 13.19f),
            Quaternion.LookRotation(Vector3.back));
        Assert.That(world.DoorInteractionHint, Is.Not.Null);
        camera.transform.position = new Vector3(1.4f, 2.65f, 13.21f);
        Assert.That(world.DoorInteractionHint, Is.Null, "The frame is now more than three meters away.");
        camera.transform.position = new Vector3(4, 1.6f, 12);
        Assert.That(world.DoorInteractionHint, Is.Null, "An unrelated wall is not an interactive door frame.");

        camera.transform.position = new Vector3(1.4f, 2.65f, 12.2f);
        var obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstruction.name = "Door interaction occluder";
        obstruction.transform.position = new Vector3(1.4f, 2.65f, 11.2f);
        obstruction.transform.localScale = new Vector3(0.5f, 0.5f, 0.1f);
        Physics.SyncTransforms();
        Assert.That(world.DoorInteractionHint, Is.Null, "A nearer physical blocker must hide the prompt.");
        UnityEngine.Object.Destroy(obstruction);
        yield return null;
        Assert.That(world.DoorInteractionHint, Is.Not.Null);
        world.SetPause(true);
        Assert.That(world.DoorInteractionHint, Is.Null);
        world.SetPause(false);
        Assert.That(world.DoorInteractionHint, Is.Not.Null);
        player.State.TakeDamage(100);
        Assert.That(player.State.IsDying, Is.True);
        Assert.That(world.DoorInteractionHint, Is.Null, "Last stand must not advertise door operation.");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator PlayerDoorCloseFinishesAndKeepsItsGraceWhileSimulationPauseFreezesIt()
    {
        BeginAiSimulation();
        PrototypeDoor door = PrepareDoorRoute(false, out SoldierActor walker, out Vector3 destination);
        Collider panel = door.GetComponentInChildren<Collider>();
        Assert.That(walker.GetComponent<NavMeshAgent>().Warp(new Vector3(1.35f, 0, 7)), Is.True);
        for (int i = 0; i < 5; i++) yield return null;
        door.Toggle(walker.transform.position);
        var order = new SquadMoveOrder(destination, Vector3.forward, false, false);
        float previousAngle = 90;
        for (int i = 0; i < 93; i++)
        {
            world.Simulation.Tick(0.02f);
            walker.StepAi(world, order, 0.02f);
            door.Step(0.02f);
            Physics.SyncTransforms();
            float angle = Vector3.Angle(panel.transform.right, Vector3.right);
            Assert.That(angle, Is.LessThanOrEqualTo(previousAngle + 0.001f),
                "AI must let the player's close finish and retain the full one-second closed grace.");
            previousAngle = angle;
            if (i == 9)
            {
                world.SetPause(true);
                Quaternion rotation = panel.transform.rotation;
                double elapsed = world.Simulation.Elapsed;
                world.StepSimulation(20);
                Assert.That(world.Simulation.Elapsed, Is.EqualTo(elapsed));
                Assert.That(Quaternion.Angle(rotation, panel.transform.rotation), Is.LessThan(0.001f));
                world.SetPause(false);
            }
        }
        Assert.That(previousAngle, Is.LessThan(0.01f));
        for (int i = 0; i < 3; i++)
        {
            world.Simulation.Tick(0.02f);
            walker.StepAi(world, order, 0.02f);
            door.Step(0.02f);
        }
        Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.GreaterThan(1),
            "After closing and grace the same actual route must be able to request opening.");
        Assert.That(walker.State.Weapon.Rounds, Is.EqualTo(5));
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DoorOpensAwayFromEachSideAndStopsInsteadOfSweepingThroughAnOccupant()
    {
        BeginAiSimulation();
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        Collider panel = door.GetComponentInChildren<Collider>();
        SoldierActor blocker = world.Actors[1];
        foreach (SoldierActor actor in world.Actors)
            if (actor != blocker) actor.gameObject.SetActive(false);
        foreach (float side in new[] { -1f, 1f })
        {
            Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(new Vector3(4, 0, 7)), Is.True);
            Physics.SyncTransforms();
            door.Toggle();
            door.Step(2);
            Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.LessThan(0.01f));
            Vector3 operatorPosition = door.transform.position + new Vector3(1.05f, 0, side * 3);
            Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(
                door.transform.position + new Vector3(1.05f, 0, -side * 0.7f)), Is.True);
            Physics.SyncTransforms();
            Vector3 before = blocker.transform.position;
            door.Toggle(operatorPosition);
            door.Step(2);
            float stoppedAngle = Vector3.Angle(panel.transform.right, Vector3.right);
            Assert.That(stoppedAngle, Is.GreaterThan(1).And.LessThan(85),
                "Even a long frame must stop at an occupied swept volume.");
            Assert.That(Vector3.Distance(before, blocker.transform.position), Is.LessThan(0.001f),
                "A moving leaf must not push or warp its occupant.");
            Assert.That(Physics.ComputePenetration(blocker.GetComponent<CapsuleCollider>(),
                blocker.transform.position, blocker.transform.rotation, panel,
                panel.transform.position, panel.transform.rotation, out _, out float depth), Is.False,
                $"Panel overlap {depth} at {blocker.transform.position}, angle " +
                $"{Vector3.Angle(panel.transform.right, Vector3.right)}, status {blocker.NavigationStatus}.");
            door.Step(0.3f);
            Assert.That(Vector3.Angle(panel.transform.right, Vector3.right),
                Is.EqualTo(stoppedAngle).Within(0.001f));
            Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(new Vector3(4, 0, 7)), Is.True);
            Physics.SyncTransforms();
            door.Step(2);
            Physics.SyncTransforms();
            Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.EqualTo(90).Within(0.01f));
            Assert.That((panel.bounds.center.z - door.transform.position.z) * side, Is.LessThan(-0.9f),
                "The physical leaf must open away from the actual operator's side.");
        }
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AiMakesABoundedPhysicalRetreatWhenItBlocksANearlyOpenDoor()
    {
        BeginAiSimulation();
        PrototypeDoor door = PrepareDoorRoute(true, out SoldierActor walker, out Vector3 destination);
        Collider panel = door.GetComponentInChildren<Collider>();
        SoldierActor blocker = world.Actors[2];
        blocker.gameObject.SetActive(true);
        Assert.That(blocker.GetComponent<NavMeshAgent>().Warp(new Vector3(0.75f, 0, 11.75f)), Is.True);
        Physics.SyncTransforms();
        for (int i = 0; i < 5; i++) yield return null;
        Vector3 before = blocker.transform.position;
        var forward = new SquadMoveOrder(destination, Vector3.forward, false, false);
        var backward = new SquadMoveOrder(new Vector3(1.35f, 0, 6.5f), Vector3.back, false, false);
        float retreat = 0;
        float deadline = Time.realtimeSinceStartup + 6;
        while (Mathf.Abs(Vector3.Dot(panel.transform.right, Vector3.forward)) < 0.999f &&
            Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            walker.StepAi(world, forward, seconds);
            blocker.StepAi(world, backward, seconds);
            door.Step(seconds);
            Physics.SyncTransforms();
            retreat = Mathf.Max(retreat, blocker.transform.position.z - before.z);
            Assert.That(retreat, Is.LessThanOrEqualTo(0.95f), "Door yielding is bounded, not an endless retreat.");
            Assert.That(Physics.ComputePenetration(blocker.GetComponent<CapsuleCollider>(),
                blocker.transform.position, blocker.transform.rotation, panel,
                panel.transform.position, panel.transform.rotation, out _, out float depth), Is.False,
                $"Panel overlap {depth} at {blocker.transform.position}, angle " +
                $"{Vector3.Angle(panel.transform.right, Vector3.right)}, status {blocker.NavigationStatus}.");
            yield return null;
        }
        Assert.That(retreat, Is.GreaterThan(0.15f), "The obstructing AI must actually step out of the swept leaf.");
        Assert.That(Mathf.Abs(Vector3.Dot(panel.transform.right, Vector3.forward)), Is.GreaterThan(0.999f),
            "A nearly open door must not deadlock two opposing movement orders.");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator FallenDoorOccupantDoesNotKeepTheLeafOrASurvivorsRouteBlocked()
    {
        BeginAiSimulation();
        PrototypeDoor door = PrepareDoorRoute(true, out SoldierActor walker, out Vector3 destination);
        Collider panel = door.GetComponentInChildren<Collider>();
        SoldierActor casualty = world.Actors[2];
        casualty.gameObject.SetActive(true);
        Assert.That(casualty.GetComponent<NavMeshAgent>().Warp(new Vector3(0.75f, 0, 11.75f)), Is.True);
        Physics.SyncTransforms();
        for (int i = 0; i < 5; i++) yield return null;
        var order = new SquadMoveOrder(destination, Vector3.forward, false, false);
        float deadline = Time.realtimeSinceStartup + 6;
        while (Vector3.Angle(panel.transform.right, Vector3.right) < 60 &&
            Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            walker.StepAi(world, order, seconds);
            door.Step(seconds);
            yield return null;
        }
        float blockedAngle = Vector3.Angle(panel.transform.right, Vector3.right);
        Assert.That(blockedAngle, Is.InRange(60, 85));
        door.Step(0.3f);
        Assert.That(Vector3.Angle(panel.transform.right, Vector3.right),
            Is.EqualTo(blockedAngle).Within(0.001f), "The live occupant must actually obstruct opening first.");
        casualty.State.TakeDamage(100);
        casualty.RefreshVisuals(false);
        Assert.That(casualty.HasFallenVisual, Is.True);
        Assert.That(casualty.GetComponent<CapsuleCollider>().enabled, Is.False);
        deadline = Time.realtimeSinceStartup + 8;
        while (Vector3.Distance(walker.transform.position, destination) > 0.55f &&
            Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            walker.StepAi(world, order, seconds);
            door.Step(seconds);
            Assert.That(Physics.ComputePenetration(walker.GetComponent<CapsuleCollider>(),
                walker.transform.position, walker.transform.rotation, panel,
                panel.transform.position, panel.transform.rotation, out _, out _), Is.False);
            yield return null;
        }
        Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.EqualTo(90).Within(0.01f));
        Assert.That(Vector3.Distance(walker.transform.position, destination), Is.LessThan(0.55f));
        Assert.That(casualty.HasFallenVisual, Is.True, "Unblocking the door cannot remove the body.");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator ClosedDoorKeepsARealGroundOrderReachableButDoesNotOpenForUnrelatedOrInvalidRoutes()
    {
        BeginAiSimulation();
        PrototypeDoor door = PrepareDoorRoute(true, out SoldierActor walker, out Vector3 destination);
        Collider panel = door.GetComponentInChildren<Collider>();
        door.Step(2);
        SoldierActor leader = world.Controlled;
        leader.gameObject.SetActive(true);
        Assert.That(leader.GetComponent<NavMeshAgent>().Warp(new Vector3(4, 0, 5)), Is.True);
        for (int i = 0; i < 5; i++) yield return null;
        Assert.That(world.TryOrderHold(destination), Is.True,
            "The closed door's real planning route must allow a ground order on its other side.");
        world.Navigation.Refresh((float)world.Simulation.Elapsed);
        Assert.That(world.Navigation.GetOrder(walker).Reachable, Is.True);
        var sameSide = new SquadMoveOrder(new Vector3(4, 0, 6.5f), Vector3.right, false, false);
        float deadline = Time.realtimeSinceStartup + 3;
        while (Vector3.Distance(walker.transform.position, sameSide.Destination) > 0.55f &&
            Time.realtimeSinceStartup < deadline)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            walker.StepAi(world, sameSide, seconds);
            door.Step(seconds);
            Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.LessThan(0.01f),
                "Proximity alone must not open a door when the actual route stays on this side.");
            yield return null;
        }
        Assert.That(Vector3.Distance(walker.transform.position, sameSide.Destination), Is.LessThan(0.55f));
        AdvanceAiAim(walker, new SquadMoveOrder(new Vector3(2000, 0, 2000),
            Vector3.forward, false, false), 0.6f);
        door.Step(0.6f);
        Assert.That(walker.NavigationStatus, Is.EqualTo("PATH BLOCKED").Or.EqualTo("WAITING FOR PATH"));
        Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.LessThan(0.01f),
            "A partial or invalid path cannot authorize opening an unrelated door.");
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator ChangingTheMovementOrderCannotOpenADoorFromAnObsoleteCachedRoute()
    {
        BeginAiSimulation();
        PrototypeDoor door = PrepareDoorRoute(true, out SoldierActor walker, out Vector3 destination);
        Collider panel = door.GetComponentInChildren<Collider>();
        door.Step(0.5f);
        Assert.That(walker.GetComponent<NavMeshAgent>().Warp(new Vector3(1.35f, 0, 7)), Is.True);
        for (int i = 0; i < 5; i++) yield return null;
        AdvanceAiAim(walker, new SquadMoveOrder(destination, Vector3.forward, false, false), 0.02f);
        door.Step(0.02f);
        var replacement = new SquadMoveOrder(new Vector3(4, 0, 7), Vector3.right, false, false);
        for (int i = 0; i < 14; i++)
        {
            AdvanceAiAim(walker, replacement, 0.02f);
            door.Step(0.02f);
        }
        Assert.That(Vector3.Angle(panel.transform.right, Vector3.right), Is.LessThan(0.01f),
            "The old through-door path must not open the door after a same-side replacement order.");
        world.SetPause(true);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DoorRouteReplacementPauseAndReturnCrossingKeepPhysicalClearance()
    {
        BeginAiSimulation();
        PrototypeDoor door = PrepareDoorRoute(true, out SoldierActor walker, out Vector3 destination);
        Collider panel = door.GetComponentsInChildren<Collider>()[0];
        NavMeshAgent agent = walker.GetComponent<NavMeshAgent>();
        int rejectedPaths = 0;
        navigationLog = (message, stack, type) =>
        {
            if (message.StartsWith("NavMeshAgent - A path with an agentTypeID")) rejectedPaths++;
        };
        Application.logMessageReceived += navigationLog;
        for (int i = 0; i < 5; i++) yield return null;
        var through = new SquadMoveOrder(destination, Vector3.forward, false, false);
        float elapsed = 0;
        while (!door.OpenRequested && elapsed < 3)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            walker.StepAi(world, through, seconds);
            door.Step(seconds);
            yield return null;
            elapsed += seconds;
        }
        Assert.That(door.OpenRequested, Is.True);
        world.SetPause(true);
        Vector3 pausedPosition = walker.transform.position;
        Quaternion pausedLeaf = panel.transform.rotation;
        double pausedTime = world.Simulation.Elapsed;
        yield return new WaitForSecondsRealtime(0.15f);
        Assert.That(Vector3.Distance(walker.transform.position, pausedPosition), Is.LessThan(0.002f));
        Assert.That(Quaternion.Angle(panel.transform.rotation, pausedLeaf), Is.LessThan(0.01f));
        Assert.That(world.Simulation.Elapsed, Is.EqualTo(pausedTime));
        world.SetPause(false);
        var retreat = new SquadMoveOrder(new Vector3(1.35f, 0, 5), Vector3.back, false, false);
        elapsed = 0;
        while (Vector3.Distance(walker.transform.position, retreat.Destination) >= 0.55f && elapsed < 4)
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            world.Simulation.Tick(seconds);
            walker.StepAi(world, retreat, seconds);
            door.Step(seconds);
            yield return null;
            elapsed += seconds;
            Assert.That(walker.transform.position.z, Is.LessThan(9),
                "A withdrawn pending through-door order must not cross the doorway.");
        }
        Assert.That(Vector3.Distance(walker.transform.position, retreat.Destination), Is.LessThan(0.55f));
        foreach (SquadMoveOrder order in new[] { through, retreat })
        {
            door.Toggle(walker.transform.position);
            Assert.That(door.OpenRequested, Is.False);
            elapsed = 0;
            while (Vector3.Distance(walker.transform.position, order.Destination) >= 0.55f && elapsed < 9)
            {
                float seconds = Mathf.Min(Time.deltaTime, 0.05f);
                world.Simulation.Tick(seconds);
                walker.StepAi(world, order, seconds);
                door.Step(seconds);
                yield return null;
                elapsed += seconds;
                Assert.That(Physics.ComputePenetration(walker.GetComponent<CapsuleCollider>(),
                    walker.transform.position, walker.transform.rotation, panel,
                    panel.transform.position, panel.transform.rotation, out _, out float depth), Is.False,
                    $"Door crossing overlap={depth:F4}, position={walker.transform.position}," +
                    $" status={walker.NavigationStatus}, speed={agent.velocity.magnitude:F3}");
            }
            Assert.That(Vector3.Distance(walker.transform.position, order.Destination), Is.LessThan(0.55f),
                $"The new real route must arrive after player close/grace: {walker.NavigationStatus}");
            TestContext.WriteLine($"Door interruption crossing goal={order.Destination}," +
                $" actual={walker.transform.position}, elapsed={elapsed:F3}, open={door.OpenRequested}");
        }
        Application.logMessageReceived -= navigationLog;
        navigationLog = null;
        Assert.That(rejectedPaths, Is.Zero, "Carving must not submit a cached native path invalidated during waiting.");
        LogAssert.NoUnexpectedReceived();
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator DoorMotionCuesWaitForPhysicalTravelAndSurvivePauseMuteAndRestart()
    {
        BeginAiSimulation();
        foreach (SoldierActor actor in world.Actors) actor.gameObject.SetActive(false);
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        AudioSource source = door.GetComponent<AudioSource>();
        Assert.That(source, Is.Not.Null);
        Assert.That(source.clip, Is.Null, "An initially open, stationary door must be silent.");
        Assert.That(source.spatialBlend, Is.EqualTo(1));
        int cues = 0;
        door.MotionStarted += (_, _) => cues++;
        GameObject blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.name = "Door cue occupancy fixture";
        blocker.transform.SetParent(world.transform);
        blocker.layer = 8;
        blocker.transform.localScale = Vector3.one * 0.3f;
        blocker.transform.position = door.transform.TransformPoint(
            Quaternion.Euler(0, 88, 0) * new Vector3(1.05f, 1.1f, 0));
        door.Toggle();
        door.Step(0.1f);
        Assert.That(cues, Is.Zero, "A request blocked before any movement must not play a hinge cue.");
        Assert.That(source.clip, Is.Null);
        blocker.SetActive(false);
        door.Step(0.02f);
        Assert.That(cues, Is.EqualTo(1));
        AudioClip closing = source.clip;
        Assert.That(closing, Is.Not.Null);
        Assert.That(closing.samples, Is.GreaterThan(0));
        world.SetPause(true);
        Quaternion stopped = door.transform.Find("Door hinge").localRotation;
        world.StepSimulation(1);
        Assert.That(door.transform.Find("Door hinge").localRotation, Is.EqualTo(stopped));
        Assert.That(cues, Is.EqualTo(1));
        world.SetPause(false);
        for (int i = 0; i < 50; i++) door.Step(0.02f);
        Assert.That(cues, Is.EqualTo(1), "Movement and pause/resume must not retrigger the same request.");
        door.Toggle(door.transform.position - Vector3.forward);
        door.Step(0.1f);
        Assert.That(cues, Is.EqualTo(2));
        Assert.That(source.clip, Is.Not.SameAs(closing), "Open and close use distinct hinge cues.");
        door.Step(2);
        Assert.That(cues, Is.EqualTo(2));
        world.Feedback.ToggleSound();
        Assert.That(source.mute, Is.True);
        for (int restart = 0; restart < 2; restart++)
        {
            world.StartDefense();
            world.Feedback.BindDoor(door);
            Assert.That(door.GetComponents<AudioSource>(), Has.Length.EqualTo(1),
                "The persistent door source must not be orphaned or duplicated on encounter reset.");
            Assert.That(door.GetComponent<AudioSource>(), Is.SameAs(source));
            Assert.That(source.mute, Is.True);
            door.Toggle();
            door.Step(1);
            yield return null;
        }
        Assert.That(cues, Is.EqualTo(4), "The same registered source must receive later encounter motion.");
        world.Feedback.ToggleSound();
        Assert.That(source.mute, Is.False);
        world.SetPause(true);
    }

    [UnityTest]
    public IEnumerator DoorPhysicsQueriesUseTheMovedLeafBeforeTheNextFixedUpdate()
    {
        BeginAiSimulation();
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        Collider panel = door.GetComponentInChildren<Collider>();
        Vector3 origin = door.transform.position + new Vector3(1.05f, 1, -1.5f);
        Physics.SyncTransforms();
        door.Toggle();
        door.Step(1);
        Assert.That(Physics.Raycast(origin, Vector3.forward, out RaycastHit shut,
            3, ~0, QueryTriggerInteraction.Ignore), Is.True,
            "The closed visual leaf must immediately block the production physics query.");
        Assert.That(shut.collider, Is.SameAs(panel));
        door.Toggle(origin);
        door.Step(1);
        Assert.That(Physics.Raycast(origin, Vector3.forward, 3, ~0, QueryTriggerInteraction.Ignore), Is.False,
            "The opened leaf must release its old closed collision volume without a test-only sync.");
        world.SetPause(true);
        yield return null;
    }

    private PrototypeDoor PrepareDoorRoute(bool closed, out SoldierActor walker, out Vector3 destination)
    {
        PrototypeDoor door = UnityEngine.Object.FindFirstObjectByType<PrototypeDoor>();
        Assert.That(door, Is.Not.Null);
        foreach (var barrier in new[]
        {
            (Position: new Vector3(-7.85f, 2, 9.75f), Size: new Vector3(16.3f, 4, 0.4f)),
            (Position: new Vector3(9.2f, 2, 9.75f), Size: new Vector3(13.6f, 4, 0.4f))
        })
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Door-only route test barrier";
            wall.transform.SetParent(world.transform);
            wall.transform.position = barrier.Position;
            wall.transform.localScale = barrier.Size;
            NavMeshObstacle obstacle = wall.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
        }
        if (closed)
        {
            door.Toggle();
            door.Step(1.2f);
        }
        destination = new Vector3(1.35f, 0, 13);
        walker = world.Actors[1];
        foreach (SoldierActor actor in world.Actors)
            if (actor != walker) actor.gameObject.SetActive(false);
        Assert.That(walker.GetComponent<NavMeshAgent>().Warp(new Vector3(1.35f, 0, 6.5f)), Is.True);
        walker.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        return door;
    }

    private static void SeedNextAiHit()
    {
        // Geometry/timing fixtures need a real hit; accuracy cases use independent unfiltered sequences.
        for (int seed = 0; seed < 10000; seed++)
        {
            UnityEngine.Random.InitState(seed);
            if (UnityEngine.Random.value >= 0.005f) continue;
            UnityEngine.Random.InitState(seed);
            return;
        }
        Assert.Fail("No deterministic physical-hit sample was found.");
    }

    private GameObject HideObservedAiTarget(out SoldierActor shooter, out SoldierActor target, out Vector3 seenEye)
    {
        BeginAiSimulation();
        world.StartDefense();
        world.StepSimulation(12);
        world.Simulation.Tick(0.21f);
        shooter = world.Actors[1];
        target = world.Actors[3];
        Vector3 start = shooter.transform.position;
        for (int i = 0; i < world.Actors.Count; i++)
        {
            SoldierActor actor = world.Actors[i];
            if (actor == shooter || actor == target) continue;
            if (actor.Friendly)
                Assert.That(actor.GetComponent<NavMeshAgent>().Warp(start + Vector3.back * 3 +
                    Vector3.left * (i + 1)), Is.True);
            else actor.gameObject.SetActive(false);
        }
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(start + Vector3.right * 6), Is.True);
        shooter.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        seenEye = target.Eye;
        Vector3 sight = seenEye - shooter.Eye;
        Assert.That(Physics.Raycast(shooter.Eye, sight.normalized, out RaycastHit visible,
            sight.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(visible.collider.GetComponentInParent<SoldierActor>(), Is.SameAs(target));
        shooter.StepAi(world, new SquadMoveOrder(start, Vector3.forward, false, false), 0.02f);
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetParent(world.transform);
        wall.transform.position = start + Vector3.right * 3 + Vector3.up * 1.5f;
        wall.transform.localScale = new Vector3(0.2f, 3, 12);
        Assert.That(target.GetComponent<NavMeshAgent>().Warp(start + new Vector3(6, 0, 4)), Is.True);
        Physics.SyncTransforms();
        sight = target.Eye - shooter.Eye;
        Assert.That(Physics.Raycast(shooter.Eye, sight.normalized, out RaycastHit blocked,
            sight.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(blocked.collider.gameObject, Is.SameAs(wall));
        Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(5));
        return wall;
    }

    private void AdvanceAiRifleToTarget(SoldierActor shooter, SoldierActor target, SquadMoveOrder order)
    {
        Transform rifle = shooter.transform.Find("Detailed prototype rifle");
        int rounds = shooter.State.Weapon.Rounds;
        int steps = 0;
        while (Quaternion.Angle(rifle.rotation, Quaternion.LookRotation(target.Eye - rifle.position)) >= 0.1f &&
            steps++ < 100)
        {
            AdvanceAiAim(shooter, order, 0.02f);
            Assert.That(shooter.State.Weapon.Rounds, Is.EqualTo(rounds),
                "The stable-aim boundary begins only after the actual barrel has reached the target.");
        }
        Assert.That(steps, Is.LessThan(100), "A visible legal target must allow the physical rifle to align.");
    }

    private void AdvanceAiAim(SoldierActor shooter, SquadMoveOrder order, float seconds)
    {
        while (seconds > 0.00001f)
        {
            float step = Mathf.Min(0.02f, seconds);
            world.Simulation.Tick(step);
            shooter.StepAi(world, order, step);
            seconds -= step;
        }
    }

    private void BeginAiSimulation()
    {
        world.enabled = false;
        world.Simulation.SetPaused(false);
        Time.timeScale = 4;
    }

    private bool NearHoldSlots()
    {
        for (int i = 0; i < 3; i++)
        {
            SoldierActor actor = world.Actors[i];
            if (actor == world.Controlled) continue;
            SquadMoveOrder order = world.Navigation.GetOrder(actor);
            if (!order.Reachable || actor.NavigationStatus != "HOLDING" ||
                Vector3.Distance(actor.transform.position, order.Destination) > 0.6f) return false;
        }
        return true;
    }

    private IEnumerator AdvanceUntil(Func<bool> done, float timeout)
    {
        double end = world.Simulation.Elapsed + timeout;
        float realDeadline = Time.realtimeSinceStartup + timeout + 5;
        while (!done() && world.Simulation.Elapsed < end && Time.realtimeSinceStartup < realDeadline)
        {
            world.StepSimulation(Time.deltaTime);
            yield return null;
        }
        Assert.That(done(), Is.True,
            $"AI timed out. A: {world.Actors[0].transform.position} {world.Actors[0].NavigationStatus}; " +
            $"B: {world.Actors[1].transform.position} {world.Actors[1].NavigationStatus}; " +
            $"C: {world.Actors[2].transform.position} {world.Actors[2].NavigationStatus}");
    }
}
