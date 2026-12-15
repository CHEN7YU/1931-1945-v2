using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Shanhe.Core;
using Shanhe.Prototype;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class NanjingRouteTests
{
    [UnityTearDown]
    public IEnumerator Unload()
    {
        if (ReviewLauncher.Instance != null) Object.Destroy(ReviewLauncher.Instance.gameObject);
        Scene current = SceneManager.GetActiveScene();
        Scene empty = SceneManager.CreateScene("Nanjing test cleanup " + Guid.NewGuid().ToString("N"));
        SceneManager.SetActiveScene(empty);
        yield return SceneManager.UnloadSceneAsync(current);
    }

    [UnityTest]
    public IEnumerator MovementKeysReachTheWalkerEvenWhenTheMouseIsHeldOrUnlocked()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        Keyboard previousKeyboard = Keyboard.current;
        Mouse previousMouse = Mouse.current;
        var background = InputSystem.settings.backgroundBehavior;
        var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        var cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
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
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
            yield return null;
            Assert.That(study.Firefight.PlayerRole, Is.EqualTo(NanjingRole.Assault));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;

            Vector3 start = study.Walker.transform.position;
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 1 });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return StepWithUnlockedCursor();
            Assert.That(keyboard.wKey.isPressed && mouse.leftButton.isPressed, Is.True,
                "Both input events must reach the devices before measuring the scene's Update.");
            Assert.That(start.z - study.Walker.transform.position.z, Is.GreaterThan(0.10f),
                "W must start and move the walker through Update even with the mouse held and unlocked.");
            Assert.That(study.Firefight.Loaded, Is.EqualTo(50),
                "The click used to start or recapture the mouse must not fire.");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape, Key.W));
            yield return null;
            Vector3 pausedAt = study.Walker.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return StepWithUnlockedCursor();
            Assert.That(study.Walker.transform.position, Is.EqualTo(pausedAt),
                "A movement key must not clear an explicit pause.");

            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter, Key.S));
            yield return StepWithUnlockedCursor();
            Assert.That(study.Walker.transform.position.z - pausedAt.z, Is.GreaterThan(0.10f),
                "Enter resumes, and S moves backward without requiring mouse capture.");

            foreach (var (key, direction) in new[] { (Key.A, -1), (Key.D, 1) })
            {
                Vector3 before = study.Walker.transform.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return StepWithUnlockedCursor();
                float movedSideways = Vector3.Dot(study.Walker.transform.position - before, study.Walker.transform.right);
                Assert.That(movedSideways * direction, Is.GreaterThan(0.10f), $"{key} must strafe in the correct direction.");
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
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
        }

        static IEnumerator StepWithUnlockedCursor()
        {
            for (float end = Time.realtimeSinceStartup + 0.25f; Time.realtimeSinceStartup < end;)
            {
                Cursor.lockState = CursorLockMode.None;
                yield return null;
            }
        }
    }

    [Test]
    public void GateAndDockHaveSeparateTimedDefensesAndExclusiveCaptureFailures()
    {
        var campaign = new NanjingCampaign();
        campaign.Advance(30, true, false, false, false);
        Assert.That(campaign.AssaultStarted, Is.True);
        Assert.That(campaign.Remaining, Is.EqualTo(180f));
        campaign.Advance(19, false, true, false, false);
        Assert.That(campaign.CaptureProgress, Is.EqualTo(19f));
        campaign.Advance(1, true, true, false, false);
        Assert.That(campaign.CaptureProgress, Is.Zero, "A contested point cannot fall.");
        campaign.Advance(161, true, false, false, false);
        Assert.That(campaign.Stage, Is.EqualTo(NanjingStage.Withdrawal));
        Assert.That(campaign.Board(), Is.False);
        Assert.That(campaign.ReachDock(), Is.True);
        Assert.That(campaign.ReachDock(), Is.False);
        campaign.Advance(180, false, false, true, false);
        Assert.That(campaign.Stage, Is.EqualTo(NanjingStage.Boarding));
        Assert.That(campaign.Board(), Is.True);
        Assert.That(campaign.Stage, Is.EqualTo(NanjingStage.Escaped));

        var gateLost = new NanjingCampaign();
        gateLost.Advance(30, false, false, false, false);
        gateLost.Advance(20, false, true, false, false);
        Assert.That(gateLost.Stage, Is.EqualTo(NanjingStage.GateOverrun));
        gateLost.Advance(180, true, false, false, false);
        Assert.That(gateLost.Stage, Is.EqualTo(NanjingStage.GateOverrun));

        var dockLost = new NanjingCampaign();
        dockLost.Advance(30, true, false, false, false);
        dockLost.Advance(180, true, false, false, false);
        dockLost.ReachDock();
        dockLost.Advance(20, false, false, false, true);
        Assert.That(dockLost.Stage, Is.EqualTo(NanjingStage.DockOverrun));
    }

    [Test]
    public void ClearingTheOpeningWaveReleasesTheAssaultWithoutConsumingDefenseTime()
    {
        var campaign = new NanjingCampaign();
        campaign.Advance(4f, true, false, false, false);
        Assert.That(campaign.OpeningWait, Is.EqualTo(26f));
        campaign.Advance(0.1f, true, false, false, false, openingCiviliansResolved: true);
        Assert.That(campaign.AssaultStarted, Is.True);
        Assert.That(campaign.Remaining, Is.EqualTo(180f));
        campaign.Advance(0.5f, true, false, false, false);
        Assert.That(campaign.Remaining, Is.EqualTo(179.5f));
    }

    [Test]
    public void DockOccupationDoesNotResetWhenTheEmbarkOrderIsIssued()
    {
        var campaign = new NanjingCampaign();
        campaign.Advance(30, true, false, false, false);
        campaign.Advance(180, true, false, false, false);
        Assert.That(campaign.ReachDock(), Is.True);
        campaign.Advance(175, false, false, true, false);
        campaign.Advance(5, false, false, false, true);
        Assert.That(campaign.Stage, Is.EqualTo(NanjingStage.Boarding));
        Assert.That(campaign.CaptureProgress, Is.EqualTo(5f));
        campaign.Advance(15, false, false, false, true);
        Assert.That(campaign.Stage, Is.EqualTo(NanjingStage.DockOverrun));
        Assert.That(campaign.Board(), Is.False);
    }

    [UnityTest]
    public IEnumerator OnlyTheGroundLevelOuterGateOrDockApproachStartsDockDefense()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        study.enabled = false;
        study.ResumeWalk();
        study.AdvanceCampaign(30f);
        study.AdvanceCampaign(180f);
        foreach (var sample in new[]
        {
            P(-143, -120), P(-147, -123.5f), P(-147, -120, 2.4f), P(-173.2f, -140, 2.4f), P(-152.9f, -140)
        })
        {
            Place(study, sample);
            study.AdvanceCampaign(0.1f);
            Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.Withdrawal), $"Approach must not trigger at {sample}.");
        }
        Place(study, P(-147, -123.2f, 1.8f));
        study.AdvanceCampaign(0.1f);
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.DockDefense));
    }

    [UnityTest]
    public IEnumerator OpeningCiviliansCrossTheBridgeUnderTheirOwnMovementAndStopWhenPaused()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        study.enabled = false;
        NanjingCivilian[] crowd = study.GetComponentsInChildren<NanjingCivilian>();
        Assert.That(crowd.Select(person => person.Id), Is.EquivalentTo(Enumerable.Range(0, 60)));
        Assert.That(crowd.All(person => person.transform.position.z >= 38f && person.Health == 100), Is.True);
        var first = crowd.OrderBy(person => person.transform.position.z).First();
        study.ResumeWalk();
        float initial = first.transform.position.z;
        for (float end = Time.realtimeSinceStartup + 6f;
            !first.CrossedRiver && Time.realtimeSinceStartup < end;)
        {
            study.AdvanceCombat(Time.deltaTime);
            yield return null;
        }
        Assert.That(first.CrossedRiver, Is.True, $"Civilian remained south of crossing: {first.transform.position} (started at z={initial}).");
        Assert.That(study.Firefight.CiviliansAcrossRiver, Is.GreaterThanOrEqualTo(1));
        Assert.That(study.Firefight.CiviliansInsideCity, Is.Zero, "A bridge crossing is not city entry or evacuation.");
        Camera camera = study.GetComponentInChildren<Camera>();
        camera.transform.SetPositionAndRotation(P(-27f, 35.8f, 2.8f),
            Quaternion.LookRotation(P(-24f, 51f, 0.9f) - P(-27f, 35.8f, 2.8f)));
        CaptureView(camera, "16-yuhua-opening-civilians");
        study.ShowOverview();
        Vector3 pausedAt = first.transform.position;
        float wait = study.Campaign.OpeningWait;
        study.AdvanceCombat(60f);
        yield return null;
        yield return null;
        Assert.That(first.transform.position, Is.EqualTo(pausedAt));
        Assert.That(study.Campaign.OpeningWait, Is.EqualTo(wait));

        study.ResumeWalk();
        float speed = Time.timeScale;
        try
        {
            Time.timeScale = 4;
            for (float end = Time.realtimeSinceStartup + 20f;
                !study.Campaign.AssaultStarted && Time.realtimeSinceStartup < end;)
            {
                study.AdvanceCombat(Time.deltaTime);
                yield return null;
            }
            Assert.That(study.Campaign.AssaultStarted, Is.True);
            Assert.That(study.Firefight.CiviliansAcrossRiver, Is.EqualTo(60),
                "The moving crowd should resolve the opening wave before the timeout.");
            Assert.That(study.Campaign.Remaining, Is.EqualTo(180f));
        }
        finally
        {
            Time.timeScale = speed;
        }
    }

    [UnityTest]
    public IEnumerator WalkFromTheSouthBankThroughThreeArchwaysAndDepartWithTheManifest()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.MenuScene);
        var launcher = ReviewLauncher.Instance;
        Assert.That(launcher.Open(ReviewMode.NanjingRoute), Is.True);
        yield return new WaitUntil(() => !launcher.IsLoading);
        Assert.That(launcher.Error, Is.Null);
        NanjingRouteStudy study = RequireStudy();
        Assert.That(Camera.allCamerasCount, Is.EqualTo(1));
        Assert.That(Array.FindAll(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None),
            listener => listener.isActiveAndEnabled), Has.Length.EqualTo(1));
        Assert.That(study.TryCollectManifest(), Is.False);
        Assert.That(study.TryDepart(), Is.False);
        study.ResumeWalk();
        study.AdvanceCampaign(30f);
        study.AdvanceCampaign(180f);
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.Withdrawal));

        Vector3[] waypoints =
        {
            P(-24, 31), P(-24, 27), P(0, 23.5f), P(0, 12.2f), P(0, 1.8f), P(-6.2f, 0),
            P(0, -8.4f), P(0, -28.9f), P(0, -58), P(-29, -63), P(-48, -60), P(-77, -60),
            P(-87, -72), P(-105, -72), P(-105, -96), P(-121, -96), P(-121, -120),
            P(-144, -120), P(-155, -122), P(-163, -132), P(-173.2f, -140),
            P(-179, -140, 0.36f), P(-194, -140, 0.36f)
        };
        Vector3 from = study.Walker.transform.position;
        foreach (Vector3 to in waypoints)
        {
            PathBetween(from, to);
            WalkTo(study, to);
            from = to;
            if (to == P(0, -58))
            {
                WalkTo(study, P(-1.75f, -56.45f));
                Assert.That(study.TryCollectManifest(), Is.True);
                Assert.That(study.TryCollectManifest(), Is.False, "Taking the manifest is a one-time interaction.");
                WalkTo(study, to);
            }
        }
        Assert.That(study.RouteComplete, Is.True, $"Reached only {study.StopsReached} survey stops.");
        Assert.That(study.Walker.transform.position.y, Is.EqualTo(0.36f).Within(0.08f));
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.DockDefense));
        Assert.That(study.TryDepart(), Is.False, "The player must cross the actual gangway, not depart from the pier.");
        study.AdvanceCampaign(180f);
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.Boarding));
        Vector3 ferryDeck = P(-199.7f, -140, 0.22f);
        PathBetween(from, ferryDeck);
        WalkTo(study, ferryDeck);
        Assert.That(study.Walker.transform.position.y, Is.EqualTo(ferryDeck.y).Within(0.09f));

        Capture(study);
        Vector3 atBerth = study.Walker.transform.position;
        Assert.That(study.TryDepart(), Is.True);
        Assert.That(study.TryDepart(), Is.False);
        study.SendMessage("OnApplicationFocus", false);
        study.AdvanceFerry(3f);
        Assert.That(study.Walker.transform.position, Is.EqualTo(atBerth), "Losing focus pauses physical departure.");
        study.ResumeWalk();
        study.AdvanceFerry(3f);
        Assert.That(study.Departing, Is.True);
        Assert.That(study.Evacuated, Is.False);
        Assert.That(study.Walker.transform.position.x, Is.GreaterThan(atBerth.x + 3f));
        study.AdvanceFerry(3f);
        Assert.That(study.Evacuated, Is.True);
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.Escaped));
        study.RestartWalk();
        Assert.That(study.Evacuated || study.Departing || study.HasManifest || study.RouteComplete, Is.False);
        Assert.That(study.StopsReached, Is.Zero);
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.GateDefense));
        Assert.That(study.Walker.enabled, Is.True);
        Assert.That(Physics.Raycast(ferryDeck + Vector3.up, Vector3.down, 2f, 1), Is.True,
            "Restart restores the physical ferry to the berth.");
        Assert.That(launcher.ReturnToMenu(), Is.True);
        yield return new WaitUntil(() => !launcher.IsLoading);
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(ReviewLauncher.MenuScene));
        Assert.That(Camera.allCamerasCount, Is.EqualTo(1));
        Assert.That(Array.FindAll(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None),
            listener => listener.isActiveAndEnabled), Has.Length.EqualTo(1));
        Assert.That(NavMesh.SamplePosition(P(-24, 82), out _, 1f, NavMesh.AllAreas), Is.False);
    }

    [UnityTest]
    public IEnumerator BothRampartsAndTheSeparateWestBreachHavePhysicalPaths()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        NanjingRouteStudy study = RequireStudy();
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 foot = P(side * 7, -8.4f), top = P(side * 33.25f, -8.4f, 8.58f);
            PathBetween(foot, top);
            Place(study, foot);
            WalkTo(study, top);
            Assert.That(study.Walker.transform.position.y, Is.EqualTo(top.y).Within(0.1f));
            WalkTo(study, top + Vector3.back * 8f);
            WalkTo(study, top);
            WalkTo(study, foot);
            Assert.That(study.Walker.transform.position.y, Is.EqualTo(0).Within(0.08f));
        }

        Vector3 east = P(-138, -149), west = P(-150, -149);
        PathBetween(east, west);
        Place(study, east);
        WalkTo(study, P(-144, -149, 0.85f));
        Assert.That(study.Walker.transform.position.y, Is.GreaterThan(0.72f));
        WalkTo(study, west);
        Assert.That(study.Walker.transform.position.y, Is.EqualTo(0).Within(0.08f));
        Assert.That(Physics.Raycast(P(-139, -139, 1.4f), Vector3.right, 10, 1), Is.True);
        Assert.That(Physics.Raycast(P(-139, -120, 1.4f), Vector3.right, 10, 1), Is.False);
    }

    [UnityTest]
    public IEnumerator LookingNorthShowsShuixiGateAndYangtzeOnTheWest()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        NanjingRouteStudy study = RequireStudy();
        Camera camera = study.GetComponentInChildren<Camera>();
        Assert.That(Vector3.Dot(camera.transform.forward, Vector3.back), Is.GreaterThan(0.99f));
        Assert.That(Vector3.Dot(camera.transform.right, Vector3.left), Is.GreaterThan(0.99f));
        study.ShowOverview();
        Assert.That(camera.orthographic, Is.True);

        Vector3 zhonghua = camera.WorldToViewportPoint(new Vector3(0, 0, 18.2f));
        Vector3 shuixi = camera.WorldToViewportPoint(new Vector3(144, 0, -120));
        Vector3 dock = camera.WorldToViewportPoint(new Vector3(190, 0, -140));
        Assert.That(shuixi.x, Is.LessThan(zhonghua.x));
        Assert.That(shuixi.y, Is.GreaterThan(zhonghua.y));
        Assert.That(dock.x, Is.LessThan(shuixi.x));
        Assert.That(Physics.Raycast(new Vector3(217, 2, -105), Vector3.down, 5f, 1), Is.False,
            "The west of the old city must be water in the physical scene, not just on the map.");
        Assert.That(Physics.Raycast(new Vector3(-217, 2, -105), Vector3.down, 5f, 1), Is.True,
            "The corresponding east side must still be land.");
        Capture(study, overview: true);
    }

    [UnityTest]
    public IEnumerator SourceDistrictsAndTheGateRecessesHaveRealGeometry()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        NanjingRouteStudy study = RequireStudy();
        foreach (Vector3 lot in new[]
        {
            P(166.803f, -143.894f), P(23.877f, -148.755f),
            P(24.303f, 110.647f), P(-153, -109), P(-132.348f, -161.44f),
            P(-64f, -110f), P(-52f, -108f), P(-42f, -108f),
            P(-31f, -110f), P(-74f, -17f), P(-74f, 8f)
        })
        {
            Assert.That(Physics.Raycast(lot + Vector3.up * 15, Vector3.down, out RaycastHit hit, 16, 1), Is.True);
            Assert.That(hit.point.y, Is.GreaterThan(2f), $"Missing a source-layout building at {lot}");
        }
        foreach (Vector3 oldFootprint in new[] { P(-124.348f, -153.44f), P(-135.037f, -131.046f) })
        {
            Assert.That(Physics.Raycast(oldFootprint + Vector3.up * 15, Vector3.down, out RaycastHit hit, 16, 1), Is.True);
            Assert.That(hit.point.y, Is.LessThan(2f), $"v1.46 clears the old house footprint at {oldFootprint}.");
        }
        Assert.That(NavMesh.SamplePosition(P(153, -60), out _, 1.5f, NavMesh.AllAreas), Is.True);
        Assert.That(NavMesh.SamplePosition(P(0, -134), out _, 1.5f, NavMesh.AllAreas), Is.True);
        Assert.That(NavMesh.SamplePosition(P(-23, 133), out _, 1.5f, NavMesh.AllAreas), Is.True);
        Assert.That(Physics.Raycast(P(-27.32f, 26, 1.2f), Vector3.back, out RaycastHit back, 5, 1), Is.True);
        Assert.That(back.point.z, Is.LessThan(24.6f), "The front arcade should have a real recess.");
        Assert.That(study.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("City block ")),
            Is.GreaterThan(30), "Districts must be individually culled, not combined into one map-wide mesh.");
        Assert.That(study.GetComponentsInChildren<Renderer>().Any(r => r.enabled &&
            r.sharedMaterial != null && r.sharedMaterial.shader.name == "Shanhe/Nanjing River"), Is.True);
    }

    [UnityTest]
    public IEnumerator XinjiekouHasRecessedFrontsAndTwoWalkableShops()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        NanjingRouteStudy study = RequireStudy();

        Assert.That(Physics.Raycast(P(7.7f, -57.7f, 1.6f), Vector3.forward, out RaycastHit arcade, 6f, 1), Is.True);
        Assert.That(arcade.point.z, Is.InRange(-53.5f, -53.1f), "The arcade must be recessed behind the building line.");
        Assert.That(Physics.Raycast(P(-9.45f, -56.0f, 1.6f), Vector3.forward, out RaycastHit teaPier, 3f, 1), Is.True);
        Assert.That(teaPier.point.z, Is.EqualTo(-54.13f).Within(0.08f));
        Assert.That(Physics.Raycast(P(3.44f, -58.8f, 4), Vector3.down, out RaycastHit square, 5f, 1), Is.True);
        Assert.That(square.point.y, Is.LessThan(0.3f), "A 1937 street should not contain the later elevated plinth.");

        WalkInside(P(-7.7f, -57.7f), P(-7.7f, -51.6f));
        WalkInside(P(7.7f, -59.9f), P(7.7f, -64.95f));

        void WalkInside(Vector3 outside, Vector3 inside)
        {
            PathBetween(outside, inside);
            Place(study, outside);
            WalkTo(study, inside);
        }
    }

    [UnityTest]
    public IEnumerator FiresVentFromDamagedStructuresWithoutBlockingEvacuation()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        var particles = study.GetComponentsInChildren<ParticleSystem>();
        var flames = particles.Where(p => p.name == "Flames venting from damaged structures").ToArray();
        Assert.That(flames.Any(p => Vector3.Distance(p.transform.position, P(5.4f, -62f, 4f)) < 1f), Is.True,
            "The shattered upper storey should visibly burn.");
        Assert.That(flames.Any(p => Vector3.Distance(p.transform.position, P(-180f, -146f, 1.8f)) < 2f), Is.True,
            "The dock fire should vent from the collapsed canopy, not the walkway.");
        Assert.That(flames.All(p => p.isPlaying && p.particleCount > 0 && p.transform.position.y > 0.8f), Is.True,
            "There should be no isolated ground fires.");
        Assert.That(Physics.Linecast(P(6.10f, -60.9f, 4.12f), P(6.10f, -63.6f, 4.12f), 1), Is.False);
        Assert.That(Physics.Linecast(P(7.10f, -60.9f, 4.12f), P(7.10f, -63.6f, 4.12f), 1), Is.True,
            "The open upper breach must be framed by solid masonry, not painted on a wall.");

        var smoke = particles.First(p => p.name == "Drifting fire smoke" &&
            (p.transform.position - P(5.4f, -62f, 4f)).sqrMagnitude < 1f);
        var plumes = new ParticleSystem.Particle[smoke.main.maxParticles];
        int count = smoke.GetParticles(plumes);
        Assert.That(plumes.Take(count).Any(p => p.position.y > 7f &&
            p.position.x < smoke.transform.position.x - 2f && p.position.z < smoke.transform.position.z - 1f),
            Is.True, "The smoke should be rising and drifting downwind, not stuck to the emitter.");
        PathBetween(P(0, -58), P(-1.75f, -56.45f));
        PathBetween(P(-179, -140, 0.36f), P(-199.7f, -140, 0.22f));
    }

    [UnityTest]
    public IEnumerator GateAndDockDeployTheOriginalAsymmetricSectionsOnlyInTheirPhase()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        var battle = study.Firefight;
        var friendly = new[] { NanjingRole.Mortarman, NanjingRole.Engineer, NanjingRole.Assault,
            NanjingRole.Rifleman, NanjingRole.Rifleman, NanjingRole.Rifleman, NanjingRole.Rifleman,
            NanjingRole.Rifleman, NanjingRole.Rifleman, NanjingRole.Marksman, NanjingRole.MachineGunner };
        var opposing = new[] { NanjingRole.Discharger, NanjingRole.Discharger, NanjingRole.Rifleman,
            NanjingRole.Engineer, NanjingRole.Rifleman, NanjingRole.Rifleman, NanjingRole.Rifleman,
            NanjingRole.Rifleman, NanjingRole.MachineGunner, NanjingRole.Marksman, NanjingRole.MachineGunner };
        Transform gate = study.transform.Find("Firefight: Zhonghua Gate");
        for (int i = 0; i < 3; i++)
        {
            var defenders = gate.Find($"friendly-{i}").GetComponentsInChildren<SoldierActor>();
            var roles = defenders.Select(battle.RoleOf);
            Assert.That(i == 0 ? roles.Append(battle.PlayerRole) : roles, Is.EquivalentTo(friendly));
            Assert.That(defenders.All(s => s.Friendly && s.NavigationReady &&
                s.transform.position.z >= 23f && s.transform.position.z <= 30f), Is.True);
        }
        var dock = study.transform.Find("Firefight: Shangxinhe Dock").GetComponentsInChildren<SoldierActor>();
        Assert.That(dock.Where(s => s.Friendly).Select(battle.RoleOf), Is.EqualTo(friendly));
        Assert.That(dock.Where(s => !s.Friendly).Select(battle.RoleOf), Is.EqualTo(opposing));

        study.ResumeWalk();
        study.enabled = false;
        // Keep the manual cadence checks independent of player damage as the gate guns open up.
        Place(study, P(-120f, -72f, 160f));
        study.AdvanceCombat(2f);
        Assert.That(ReleasedGateSections(gate), Is.Zero);
        Assert.That(battle.ActiveSupportShells, Is.Zero);
        study.AdvanceCampaign(28f);
        study.AdvanceCombat(0.01f);
        var first = gate.Find("enemy-0").GetComponentsInChildren<SoldierActor>();
        Assert.That(first.Select(battle.RoleOf), Is.EqualTo(opposing));
        Assert.That(first.All(s => s.NavigationReady && s.transform.position.z >= 70f && s.transform.position.z <= 96f), Is.True);
        Camera camera = study.GetComponentInChildren<Camera>();
        Vector3 eye = camera.transform.position, rally = first[0].transform.position;
        Quaternion heading = camera.transform.rotation;
        try
        {
            camera.transform.position = rally + new Vector3(6f, 4f, -7f);
            camera.transform.rotation = Quaternion.LookRotation(rally + Vector3.up - camera.transform.position);
            CaptureView(camera, "17-south-bank-first-formation");
        }
        finally
        {
            camera.transform.SetPositionAndRotation(eye, heading);
        }

        yield return null;
        study.AdvanceCombat(2.98f);
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(1));
        study.AdvanceCombat(0.03f);
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(2));
        study.AdvanceCombat(6f);
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(2), "A second attempt in the same frame is not allowed.");
        for (int i = 3; i <= 8; i++)
        {
            yield return null;
            study.AdvanceCombat(3.01f);
            Assert.That(ReleasedGateSections(gate), Is.EqualTo(i));
        }

        var attackers = gate.GetComponentsInChildren<SoldierActor>().Where(s => !s.Friendly && s.State.Health > 0).ToArray();
        study.AdvanceCampaign(180f);
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.Withdrawal));
        study.AdvanceCombat(0.01f);
        var agents = attackers.Select(s => s.GetComponent<NavMeshAgent>()).ToArray();
        for (int i = 0; i < 10 && agents.Any(a => a.pathPending); i++) yield return null;
        Assert.That(agents.Any(a => a.isOnNavMesh && !a.isStopped && a.hasPath && a.destination.z >= 22f &&
            a.destination.z < 32f), Is.True, () => "Surviving actors must have a physical route to the regroup area. " +
            $"Survivors: {agents.Length}; " + string.Join("; ", agents.Take(4).Select(a =>
                $"at {a.transform.position}, destination {a.destination}, path {a.pathStatus}, stopped {a.isStopped}")));
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(8), "Withdrawal does not despawn the ground formations.");
        Place(study, P(-179, -140, 0.36f));
        study.AdvanceCampaign(0.01f);
        Assert.That(study.Campaign.Stage, Is.EqualTo(NanjingStage.DockDefense));
        study.AdvanceCombat(2.2f);
        Assert.That(ReleasedGateSections(gate), Is.Zero);
        Assert.That(battle.ActiveSupportShells, Is.EqualTo(3), "Only the dock weapons should now be launching.");
    }

    [UnityTest]
    public IEnumerator WipedGateSectionRetriesBlockedRallyWithoutConsumingTheSharedReleaseInterval()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        study.enabled = false;
        study.ResumeWalk();
        study.AdvanceCampaign(30f);
        study.AdvanceCombat(0.01f);
        Transform gate = study.transform.Find("Firefight: Zhonghua Gate");
        Transform section = gate.Find("enemy-0");
        var first = section.GetComponentsInChildren<SoldierActor>();
        Assert.That(first, Has.Length.EqualTo(11));
        foreach (SoldierActor soldier in first)
        {
            Assert.That(soldier.TakeShotDamage(100, Vector3.forward), Is.True);
            soldier.RefreshVisuals(false);
        }
        study.AdvanceCombat(0.01f);
        study.AdvanceCombat(16.99f);
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(1));

        Place(study, P(-62f, 84f));
        yield return null;
        study.AdvanceCombat(0.02f);
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(1), "A blocked replacement consumes the frame's attempt.");
        Assert.That(section.GetComponentsInChildren<SoldierActor>(), Is.EqualTo(first));

        Place(study, P(-4f, 27f));
        yield return null;
        study.AdvanceCombat(0.1f);
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(2), "A failed attempt did not start a three-second wait.");
        Assert.That(section.GetComponentsInChildren<SoldierActor>(), Is.EqualTo(first));
        yield return null;
        study.AdvanceCombat(2.5f);
        Assert.That(section.GetComponentsInChildren<SoldierActor>(), Is.EqualTo(first),
            "The pending replacement shares the successful initial deployment's spacing.");
        yield return null;
        study.AdvanceCombat(0.51f);
        var replacement = section.GetComponentsInChildren<SoldierActor>();
        Assert.That(replacement, Has.Length.EqualTo(11));
        Assert.That(replacement.All(s => s.State.Health == 100 && !first.Contains(s)), Is.True);
        Assert.That(ReleasedGateSections(gate), Is.EqualTo(2), "The replacement used the same frame slot as initial releases.");
    }

    private static int ReleasedGateSections(Transform gate) =>
        Enumerable.Range(0, 8).Count(i => gate.Find($"enemy-{i}").GetComponentsInChildren<SoldierActor>().Length > 0);

    [UnityTest]
    public IEnumerator DeploymentChangesTheAutomaticWeaponAndItsReload()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        study.enabled = false;
        var battle = study.Firefight;
        Place(study, P(-24f, 123f));
        foreach (var (role, capacity, shotInterval, reloadTime) in new[]
        {
            (NanjingRole.Assault, 50, 0.11f, 3.2f), (NanjingRole.MachineGunner, 20, 0.13f, 3.8f)
        })
        {
            Assert.That(study.SelectDeployment(role), Is.True);
            Assert.That(battle.Loaded, Is.EqualTo(capacity));
            var squad = study.transform.Find("Firefight: Zhonghua Gate/friendly-0").GetComponentsInChildren<SoldierActor>();
            Assert.That(squad, Has.Length.EqualTo(10));
            Assert.That(squad.Select(battle.RoleOf), Has.None.EqualTo(role),
                "The player takes the specialty's slot instead of duplicating its equipment.");
            study.ResumeWalk();
            Assert.That(study.SelectDeployment(NanjingRole.Mortarman), Is.False);
            Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Accepted));
            Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Cycling));
            study.AdvanceCombat(shotInterval);
            Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Accepted));
            Assert.That(battle.Loaded, Is.EqualTo(capacity - 2));
            Assert.That(battle.TryReload(), Is.EqualTo(WeaponResult.Accepted));
            study.AdvanceCombat(reloadTime - 0.1f);
            Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Reloading));
            study.AdvanceCombat(0.11f);
            Assert.That(battle.Loaded, Is.EqualTo(capacity));
            Assert.That(battle.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity), "Automatic fire cannot consume rifle rounds.");
            CaptureView(study.GetComponentInChildren<Camera>(), "nanjing-" + role);
            study.RestartWalk();
            yield return null;
            Place(study, P(-24f, 123f));
        }
    }

    [UnityTest]
    public IEnumerator MortarConsumesRoundsAfterSetupAndSolidCoverBlocksTheImpact()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        study.enabled = false;
        var battle = study.Firefight;
        Assert.That(study.SelectDeployment(NanjingRole.Mortarman), Is.True);
        Vector3 landing = P(-24, 150, 35);
        Vector3 firingPosition = landing - Vector3.forward * 100f;
        AddCover(firingPosition - Vector3.up * 0.1f, new Vector3(8f, 0.2f, 7f));
        AddCover(landing - Vector3.up * 0.1f, new Vector3(24f, 0.2f, 26f));
        AddCover(landing + new Vector3(1f, 0.8f, 0), new Vector3(0.2f, 1.6f, 1.5f));
        var targets = study.GetComponentsInChildren<SoldierActor>().Where(s => !s.Friendly).Take(2).ToArray();
        for (int i = 0; i < targets.Length; i++)
        {
            targets[i].GetComponent<NavMeshAgent>().enabled = false;
            targets[i].transform.position = landing + Vector3.right * (i == 0 ? -2.35f : 2.35f);
        }
        Place(study, firingPosition);
        study.Walker.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        study.ResumeWalk();
        Assert.That(battle.SelectMortar(), Is.True);
        study.AdvanceCombat(1.6f);
        Assert.That(battle.TryFire(), Is.Null, "Waiting with the tool selected must not arm it; the first click only sets it up.");
        Assert.That(battle.ActiveSupportShells, Is.Zero);
        Assert.That(battle.Loaded, Is.EqualTo(12));
        Assert.That(battle.TryFire(), Is.Null, "Setup requires simulation time.");
        study.AdvanceCombat(1.6f);
        Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(battle.Loaded, Is.EqualTo(11));
        Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Reloading));
        Assert.That(battle.ActiveSupportShells, Is.EqualTo(1));
        study.AdvanceCombat(1f);
        Assert.That(targets.All(target => target.State.Health == 100), Is.True, "An airborne round does not deal instant damage.");
        study.AdvanceCombat(1.1f);
        Assert.That(battle.ActiveSupportShells, Is.Zero);
        Assert.That(targets[0].State.Health, Is.LessThan(100), "An exposed opponent is damaged.");
        Assert.That(targets[1].State.Health, Is.EqualTo(100), "The wall shields the other opponent from blast damage.");
        study.AdvanceCombat(1.2f);
        Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(battle.Loaded, Is.EqualTo(10));
        Assert.That(battle.SelectPrimaryWeapon(), Is.True);
        Assert.That(battle.Loaded, Is.EqualTo(WeaponState.Capacity), "The operator keeps a separate rifle.");
        Assert.That(battle.SelectMortar(), Is.True);
        Assert.That(battle.Loaded, Is.EqualTo(10), "Stowing the tube cannot refill it.");

        void AddCover(Vector3 position, Vector3 size)
        {
            var cover = new GameObject("Support test cover");
            cover.transform.SetParent(study.transform);
            cover.transform.position = position;
            cover.AddComponent<BoxCollider>().size = size;
        }
    }

    [UnityTest]
    public IEnumerator BraceAndMortarUseSeparateKeysAndSolidSupport()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        Assert.That(study.SelectDeployment(NanjingRole.Mortarman), Is.True);
        study.ResumeWalk();
        Keyboard previous = Keyboard.current;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        var background = InputSystem.settings.backgroundBehavior;
        var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            keyboard.MakeCurrent();
            yield return Tap(Key.B);
            Assert.That(study.Firefight.IsBraced, Is.False, "An empty lane cannot support a rifle.");
            Assert.That(study.Firefight.Capacity, Is.EqualTo(5), "B must not select the mortar.");
            var support = new GameObject("Test bracing ledge");
            support.transform.SetParent(study.transform);
            support.transform.position = study.Walker.transform.position + study.Walker.transform.forward +
                Vector3.up * 0.62f;
            support.AddComponent<BoxCollider>().size = new Vector3(1f, 1.2f, 0.85f);
            Physics.SyncTransforms();
            yield return Tap(Key.B);
            Assert.That(study.Firefight.IsBraced, Is.True, "B must require and find a physical top surface.");
            yield return Tap(Key.S);
            Assert.That(study.Firefight.IsBraced, Is.False, "Moving releases the support.");
            yield return Tap(Key.Digit2);
            Assert.That(study.Firefight.Capacity, Is.EqualTo(12));
            yield return Tap(Key.B);
            Assert.That(study.Firefight.Capacity, Is.EqualTo(12), "B must not stow the mortar.");
            yield return Tap(Key.Digit1);
            Assert.That(study.Firefight.Capacity, Is.EqualTo(5));
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            if (previous != null && previous.added) previous.MakeCurrent();
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
        }

        IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            for (float end = Time.realtimeSinceStartup + 0.12f; Time.realtimeSinceStartup < end;) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator BridgeTeamsExchangeFireAndThePlayerCanShootReloadAndRecover()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        NanjingFirefight battle = study.Firefight;
        SoldierActor[] soldiers = study.GetComponentsInChildren<SoldierActor>();
        Assert.That(soldiers.Count(s => s.Friendly), Is.GreaterThanOrEqualTo(4));
        Assert.That(soldiers.Count(s => !s.Friendly), Is.GreaterThanOrEqualTo(5));
        Assert.That(soldiers.All(s => s.NavigationReady && s.RefinedVisual != null), Is.True);
        SoldierActor[] bridge = soldiers.Where(s => s.transform.position.z > 30f &&
            s.transform.position.x > 18f).ToArray();
        Assert.That(bridge.Select(s => s.Friendly).Distinct().Count(), Is.EqualTo(2));
        Assert.That(battle.TryFire(), Is.Null, "The pause screen must not fire the rifle.");

        study.ResumeWalk();
        study.enabled = false;
        // This fixture isolates the rifle exchange from the separate opening crowd scenario.
        foreach (NanjingCivilian civilian in study.GetComponentsInChildren<NanjingCivilian>())
            civilian.GetComponent<Collider>().enabled = false;
        Place(study, P(-24f, 123f));
        Assert.That(Vector3.Distance(study.Walker.transform.position, P(-24f, 50f)), Is.GreaterThan(49f));
        study.AdvanceCampaign(30f);
        for (int i = 0; i < 30; i++) study.AdvanceCombat(0.1f);
        Assert.That(bridge.Any(s => s.Friendly && s.State.Weapon.Rounds < WeaponState.Capacity), Is.True);
        Assert.That(bridge.Any(s => !s.Friendly && s.State.Weapon.Rounds < WeaponState.Capacity), Is.True);
        Camera camera = study.GetComponentInChildren<Camera>();
        Place(study, P(-24f, 73f, 0.12f));
        camera.transform.rotation = Quaternion.LookRotation(P(-24f, 44f, 0.85f) - camera.transform.position);
        CaptureView(camera, "14-bridge-firefight");

        SoldierActor guard = bridge.Where(s => !s.Friendly).OrderBy(s => s.transform.position.x).First();
        Place(study, guard.transform.position + Vector3.forward * 6f);
        camera.transform.rotation = Quaternion.LookRotation(guard.Eye - Vector3.up * 0.15f - camera.transform.position);
        Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(guard.State.IsAlive, Is.False);
        Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Cycling));
        Assert.That(battle.TryReload(), Is.EqualTo(WeaponResult.Accepted));
        study.ShowOverview();
        study.AdvanceCombat(5f);
        Assert.That(battle.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity - 1));
        Place(study, P(-24f, 123f));
        study.ResumeWalk();
        study.AdvanceCombat(5f);
        Assert.That(battle.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));

        foreach (SoldierActor ally in bridge.Where(s => s.Friendly)) ally.gameObject.SetActive(false);
        SoldierActor opponent = bridge.Single(s => !s.Friendly && s.State.IsAlive);
        Place(study, opponent.transform.position + Vector3.forward * 4f);
        Assert.That(Physics.Linecast(opponent.Eye, study.Walker.bounds.center + Vector3.up * 0.28f,
            out RaycastHit sight, 1 | (1 << 8), QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(sight.collider, Is.EqualTo(study.Walker), "The test player must actually be visible from the surviving soldier.");
        for (int i = 0; i < 225 && battle.Health > 0; i++)
        {
            study.AdvanceCombat(0.25f);
            yield return null;
        }
        Assert.That(battle.Health, Is.Zero, "A nearby opposing rifleman can defeat the player in an open lane.");
        Assert.That(battle.TryFire(), Is.Null);
        Vector3 woundedAt = study.Walker.transform.position;
        study.MoveWalker(Vector3.forward, 0.1f);
        Assert.That(study.Walker.transform.position, Is.EqualTo(woundedAt));
        study.Recover();
        Assert.That(battle.Health, Is.EqualTo(100));
        Assert.That(battle.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
        Assert.That(study.GetComponentsInChildren<SoldierActor>().Count(s => s.State.IsAlive), Is.EqualTo(soldiers.Length));

        SoldierActor friendlyOnBridge = study.GetComponentsInChildren<SoldierActor>().First(s => s.Friendly && s.transform.position.z > 65);
        Place(study, friendlyOnBridge.transform.position + Vector3.forward * 3f);
        study.ResumeWalk();
        camera.transform.rotation = Quaternion.LookRotation(friendlyOnBridge.Eye - Vector3.up * 0.12f - camera.transform.position);
        var cover = new GameObject("Test muzzle obstruction");
        cover.transform.position = camera.transform.position + camera.transform.forward * 0.53f;
        cover.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.18f);
        Physics.SyncTransforms();
        Assert.That(battle.TryFire(), Is.Null, "The weapon cannot fire through nearby solid cover.");
        Assert.That(battle.Weapon.Rounds, Is.EqualTo(WeaponState.Capacity));
        cover.SetActive(false);
        Object.Destroy(cover);
        Assert.That(battle.TryFire(), Is.EqualTo(WeaponResult.Accepted));
        Assert.That(friendlyOnBridge.State.Health, Is.EqualTo(100), "Friendly soldiers are not damaged by player fire.");
    }

    [UnityTest]
    public IEnumerator TheBrokenParapetIsOpenButTheBridgeAndStreetRouteStillConnect()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        var study = RequireStudy();
        Assert.That(Physics.Linecast(P(-28f, 50f, 0.68f), P(-29.5f, 50f, 0.68f), 1), Is.False);
        Assert.That(Physics.Linecast(P(-28f, 56f, 0.68f), P(-29.5f, 56f, 0.68f), 1), Is.True);
        PathBetween(P(-24, 70, 0.12f), P(-24, 33, 0.12f));
        var drift = study.GetComponentsInChildren<ParticleSystem>().First(p => p.name == "Smoke sweeping across the street" &&
            p.transform.position.z < -65);
        var dust = new ParticleSystem.Particle[drift.main.maxParticles];
        int count = drift.GetParticles(dust);
        Assert.That(dust.Take(count).Any(p => p.position.y < 2.8f &&
            p.position.x < drift.transform.position.x - 3.5f), Is.True);

        Place(study, P(-1.1f, -51f));
        study.ResumeWalk();
        study.enabled = false;
        study.AdvanceCampaign(30f);
        for (int i = 0; i < 24; i++)
        {
            study.AdvanceCombat(0.1f);
            yield return null;
        }
        Camera camera = study.GetComponentInChildren<Camera>();
        camera.transform.rotation = Quaternion.LookRotation(P(0.9f, -60f, 2.15f) - camera.transform.position);
        CaptureView(camera, "15-xinjiekou-firefight");
    }

    [UnityTest]
    public IEnumerator TheRiverAndArchJambsDoNotProvideGhostRoutes()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        NanjingRouteStudy study = RequireStudy();
        Assert.That(Physics.Raycast(P(-24, 52, 4), Vector3.down, out RaycastHit deck, 5, 1), Is.True);
        Assert.That(deck.point.y, Is.EqualTo(0.12f).Within(0.02f));
        Assert.That(Physics.Raycast(P(-10, 52, 4), Vector3.down, 10, 1), Is.False);
        Assert.That(NavMesh.SamplePosition(P(-10, 52), out _, 2, NavMesh.AllAreas), Is.False);
        Place(study, P(-10, 68));
        for (int i = 0; i < 140; i++) study.MoveWalker(Vector3.back, 0.025f);
        Assert.That(study.LostFooting, Is.True);
        Assert.That(study.RouteComplete, Is.False);

        foreach (float z in new[] { 18.2f, 6.066667f, -23.4f })
        {
            Assert.That(Physics.Raycast(P(1.55f, z + 4, 1.7f), Vector3.back, 7.5f, 1), Is.False);
            Assert.That(Physics.Raycast(P(1.65f, z + 4, 1.7f), Vector3.back, 7.5f, 1), Is.True);
            Assert.That(Physics.Raycast(P(0, z, 2), Vector3.up, out RaycastHit arch, 3, 1), Is.True);
            Assert.That(arch.point.y, Is.EqualTo(3.8f).Within(0.035f));
        }
    }

    [UnityTest]
    public IEnumerator AClosedDwellingDoorBlocksWalkingUntilItSwingsOpen()
    {
        yield return SceneManager.LoadSceneAsync(ReviewLauncher.NanjingScene);
        yield return null;
        NanjingRouteStudy study = RequireStudy();
        PrototypeDoor door = Object.FindFirstObjectByType<PrototypeDoor>();
        Assert.That(door, Is.Not.Null);
        Vector3 threshold = door.transform.TransformPoint(Vector3.right * 1.05f);
        Vector3 entry = threshold - door.transform.forward * 2.45f;
        Vector3 interior = threshold + door.transform.forward * 1.25f;
        Place(study, entry);
        door.Toggle(entry);
        door.Step(1.5f);
        Assert.That(Physics.Linecast(entry + Vector3.up, interior + Vector3.up, out RaycastHit leaf, 1), Is.True);
        Assert.That(leaf.collider.GetComponentInParent<PrototypeDoor>(), Is.EqualTo(door));
        for (int i = 0; i < 54; i++) study.MoveWalker(door.transform.forward, 0.025f);
        Assert.That(Vector3.Dot(study.Walker.transform.position - threshold, door.transform.forward), Is.InRange(-0.5f, -0.2f));
        door.Toggle(entry);
        door.Step(1.5f);
        WalkTo(study, interior);
    }

    private static NanjingRouteStudy RequireStudy()
    {
        var study = Object.FindFirstObjectByType<NanjingRouteStudy>();
        Assert.That(study, Is.Not.Null);
        Assert.That(study.IsReady, Is.True);
        return study;
    }

    // Recorded route and street coordinates retain the handoff's sign convention.
    private static Vector3 P(float x, float z, float y = 0) => new Vector3(-x, y, z);

    private static void Place(NanjingRouteStudy study, Vector3 position)
    {
        CharacterController walker = study.Walker;
        walker.enabled = false;
        walker.transform.position = position + Vector3.up * 0.07f;
        walker.enabled = true;
        Physics.SyncTransforms();
    }

    private static void WalkTo(NanjingRouteStudy study, Vector3 target)
    {
        int steps = Mathf.CeilToInt(Vector3.Distance(study.Walker.transform.position, target) / (2.8f * 0.025f)) + 42;
        while (steps-- > 0)
        {
            Vector3 offset = target - study.Walker.transform.position;
            offset.y = 0;
            if (offset.sqrMagnitude < 0.09f * 0.09f) return;
            study.MoveWalker(offset.normalized, 0.025f);
        }
        Assert.Fail($"Walker stopped at {study.Walker.transform.position}, short of {target}.");
    }

    private static void PathBetween(Vector3 from, Vector3 to)
    {
        Assert.That(NavMesh.SamplePosition(from, out NavMeshHit a, 0.9f, NavMesh.AllAreas), Is.True, $"No start at {from}.");
        Assert.That(NavMesh.SamplePosition(to, out NavMeshHit b, 0.9f, NavMesh.AllAreas), Is.True, $"No destination at {to}.");
        var path = new NavMeshPath();
        Assert.That(NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path), Is.True);
        Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), $"{from} to {to}");
        float distance = 0;
        for (int i = 1; i < path.corners.Length; i++) distance += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        Assert.That(distance, Is.LessThan(Vector3.Distance(from, to) * 1.45f + 2f),
            $"A long detour does not verify the connection from {from} to {to}.");
    }

    private static void Capture(NanjingRouteStudy study, bool overview = false)
    {
        string directory = Environment.GetEnvironmentVariable("SHANHE_NANJING_REVIEW_PATH");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        Camera camera = study.GetComponentInChildren<Camera>();
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        var target = RenderTexture.GetTemporary(1440, 810, 24);
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        float density = RenderSettings.fogDensity;
        try
        {
            camera.targetTexture = target;
            if (overview)
            {
                Shot("08-north-up", position, position + camera.transform.forward, camera.transform.up);
                return;
            }
            Shot("01-yuhua-bridge", P(-33, 75.6f, 3.8f), P(-17, 33, 4.9f));
            Shot("02-zhonghua-gate", P(-13, 36, 2.9f), P(3, 21, 6.4f));
            Shot("03-city-lanes", P(-1.1f, -51.0f, 1.8f), P(0.9f, -60, 2.4f));
            Shot("04-shangxinhe", P(-169.8f, -150.2f, 6.4f), P(-193, -139, 0.83f));
            Shot("05-ferry-boarding", P(-193.6f, -140.8f, 2.14f), P(-204, -139.75f, 1.42f));
            Shot("07-teahouse", P(-7.7f, -55.55f, 1.63f), P(-7.7f, -51.3f, 1.19f));
            Shot("09-xinjiekou-fronts", P(-1.3f, -59.25f, 1.67f), P(-8.75f, -53.6f, 2.7f));
            Shot("10-tea-table", P(-7.8f, -53.52f, 1.62f), P(-6.48f, -50.0f, 1.15f));
            Shot("11-burning-street", P(0.8f, -56.8f, 1.67f), P(8.7f, -62.7f, 2.25f));
            Shot("12-dock-approach", P(-170.8f, -137.6f, 1.70f), P(-187.3f, -142.1f, 1.75f));
            Shot("13-city-from-the-wall", P(-12f, -25.8f, 10.1f), P(0, -89f, 12.5f));
            RenderSettings.fogDensity = 0.0015f;
            Shot("06-route-aerial", P(-85, 109, 172), P(-64, -35, 0));
        }
        finally
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            RenderSettings.fogDensity = density;
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }

        void Shot(string name, Vector3 eye, Vector3 focus, Vector3? up = null)
        {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye, up ?? Vector3.up));
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
        }
    }

    private static void CaptureView(Camera camera, string name)
    {
        string directory = Environment.GetEnvironmentVariable("SHANHE_NANJING_REVIEW_PATH");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        var target = RenderTexture.GetTemporary(1440, 810, 24);
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }
}
