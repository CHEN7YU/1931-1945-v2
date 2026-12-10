using System;
using Shanhe.Core;

internal static class Program
{
    private static int Main()
    {
        Action[] cases = {
            RifleAccuracyInterpolatesTheDocumentedDistances,
            RifleAccuracyRejectsInvalidDistances,
            LookSensitivityKeepsAimIndependent,
            LookSensitivityRejectsOffGridAndOutOfRangeValues,
            KillFeedKeepsTheFourLatestAttributions,
            KillFeedExpiresAtFiveSimulationSeconds,
            KillFeedClearsBetweenEncounters,
            KillFeedRejectsInvalidTime,
            SprintRecoveryBlocksFireForItsFullDuration,
            SprintRecoveryBelongsToTheSoldierAndFreezesOnPause,
            StationarySprintInputDoesNotStartRecovery,
            CrouchingRecoversStaminaAtItsDocumentedRate,
            SlowWalkRecoveryPreservesDelayPauseAndIndividualControlRates,
            ReloadSurvivesHandoff,
            QueuedReloadCompletesUnderAi,
            PauseFreezesAllSoldiers,
            StaminaAndStanceSurviveHandoff,
            DeadSoldiersAreSkipped,
            TotalLossClearsControl,
            RepeatedReloadDoesNotRestart,
            DeathDoesNotGrantAmmo,
            HandoffBlocksImmediateFire,
            AutomaticHandoffWeightsHeightButManualSwitchKeepsOrder,
            HandoffWaitsForFadeAndKeepsTheNewMembersState,
            HandoffUsesPositionsAtSelectionTime,
            PauseFreezesTheCasualtyTransition,
            ConsecutiveCasualtiesRestartTheLockWithoutRevealingTheWorld,
            HandoffTimingDoesNotDependOnTickPartition,
            HandoffRejectsInvalidPositions,
            FatalWoundAllowsOnlyOneLastShotBeforeTheMemorial,
            PauseFreezesTheLastStandAndItsWeapon,
            FatalWoundDoesNotSkipWeaponReadiness,
            FatalWoundCancelsAnEmptyReloadWithoutGrantingAmmunition,
            LastStandNeverStartsAQueuedReload,
            TickPartitionDoesNotChangeReload,
            InvalidTimeIsRejected,
            FatigueRequiresRecovery,
            RosterCannotBeMutated,
            SoloSquadDoesNotResetControl,
            ReloadStopsSprint,
            DefenseWaitsForPreparationAndDeployment,
            DefenseRequiresAllThreeWaves,
            DefenseContestsAndRecoversCapture,
            DefenseLosesOnOverrunOrSquadLoss,
            DefenseTimesOutAndFreezesResult,
            DefenseRejectsInvalidInputs,
            SkirmishResolvesEliminationAndFreezes,
            SkirmishWaitsForCasualtiesAndGrenades,
            SkirmishTimesOutAndRejectsInvalidInputs,
            GrenadesBelongToEachSoldierAndCannotBeUsedAfterDeath,
            GrenadeDamageFallsOffAndRejectsInvalidDistances,
            KillFeedIdentifiesFriendlyGrenadeCasualties
        };
        int failures = 0;
        foreach (Action test in cases)
        {
            try { test(); Console.WriteLine("PASS " + test.Method.Name); }
            catch (Exception error) { failures++; Console.Error.WriteLine("FAIL " + test.Method.Name + ": " + error.Message); }
        }
        Console.WriteLine($"{cases.Length - failures}/{cases.Length} core checks passed.");
        return failures == 0 ? 0 : 1;
    }

    private static SquadSimulation CreateSquad() => new SquadSimulation(
        new SoldierState("A"), new SoldierState("B"), new SoldierState("C"));

    private static void RifleAccuracyInterpolatesTheDocumentedDistances()
    {
        (float Distance, float Probability)[] cases =
        {
            (0, 0.55f), (5, 0.525f), (10, 0.5f),
            (15, 0.375f), (20, 0.25f), (30, 0.175f), (40, 0.1f),
            (50, 0.065f), (60, 0.03f), (67.5f, 0.02f), (75, 0.01f)
        };
        foreach (var sample in cases)
            Near(sample.Probability, RifleAccuracy.HitProbability(sample.Distance), 0.000001f);
    }

    private static void RifleAccuracyRejectsInvalidDistances()
    {
        foreach (float invalid in new[] { -1, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Throws(() => RifleAccuracy.HitProbability(invalid));
    }

    private static void LookSensitivityKeepsAimIndependent()
    {
        var fastLook = new LookPreferences(300, 25);
        Near(37.81521f, fastLook.DegreesPerPixel(false) * 100);
        Near(1.8907607f, fastLook.DegreesPerPixel(true) * 100);
        var fastAim = new LookPreferences(25, 300);
        Near(3.1512679f, fastAim.DegreesPerPixel(false) * 100);
        Near(22.689126f, fastAim.DegreesPerPixel(true) * 100);
    }

    private static void LookSensitivityRejectsOffGridAndOutOfRangeValues()
    {
        foreach (int invalid in new[] { int.MinValue, 0, 20, 26, 99, 301, 305, int.MaxValue })
        {
            Throws(() => new LookPreferences(invalid, 100));
            Throws(() => new LookPreferences(100, invalid));
        }
    }

    private static void KillFeedKeepsTheFourLatestAttributions()
    {
        var feed = new KillFeed();
        for (int i = 0; i < 6; i++)
            feed.Record("Shooter " + i, "Victim " + i, i % 2 == 0, i * 0.5);
        Equal(4, feed.Entries.Count);
        Equal("Shooter 2", feed.Entries[0].Attacker);
        Equal("Victim 2", feed.Entries[0].Victim);
        True(feed.Entries[0].AttackerFriendly);
        Equal("Shooter 5", feed.Entries[3].Attacker);
        Equal("Victim 5", feed.Entries[3].Victim);
        True(!feed.Entries[3].AttackerFriendly);
        Equal(2.5, feed.Entries[3].OccurredAt);
    }

    private static void KillFeedExpiresAtFiveSimulationSeconds()
    {
        var feed = new KillFeed();
        feed.Record("A", "B", true, 10);
        feed.Record("C", "D", false, 11);
        feed.Advance(14.999);
        feed.Advance(14.999);
        Equal(2, feed.Entries.Count);
        feed.Advance(15);
        Equal(1, feed.Entries.Count);
        Equal("C", feed.Entries[0].Attacker);
        feed.Advance(16);
        Equal(0, feed.Entries.Count);
    }

    private static void KillFeedClearsBetweenEncounters()
    {
        var feed = new KillFeed();
        feed.Record("Old", "Target", true, 42);
        feed.Clear();
        Equal(0, feed.Entries.Count);
        feed.Record("New", "Target", false, 0);
        Equal(1, feed.Entries.Count);
        Equal("New", feed.Entries[0].Attacker);
        Equal(0d, feed.Entries[0].OccurredAt);
    }

    private static void KillFeedRejectsInvalidTime()
    {
        var feed = new KillFeed();
        foreach (double invalid in new[] { -1d, double.NaN, double.NegativeInfinity, double.PositiveInfinity })
        {
            Throws(() => feed.Advance(invalid));
            Throws(() => feed.Record("A", "B", true, invalid));
        }
        feed.Record("A", "B", true, 10);
        Throws(() => feed.Advance(9));
        Equal(1, feed.Entries.Count);
    }

    private static void CrouchingRecoversStaminaAtItsDocumentedRate()
    {
        var squad = CreateSquad();
        SoldierState soldier = squad.Controlled;
        soldier.IsMoving = soldier.IsSprinting = true;
        squad.Tick(3);
        float drained = soldier.Stamina;
        True(soldier.SetStance(Stance.Crouching));
        soldier.IsMoving = true;
        squad.Tick(1.4f);
        Near(drained, soldier.Stamina);
        squad.Tick(1);
        Near(drained + 14, soldier.Stamina);
    }

    private static void SlowWalkRecoveryPreservesDelayPauseAndIndividualControlRates()
    {
        var squad = CreateSquad();
        SoldierState soldier = squad.Controlled;
        soldier.IsMoving = soldier.IsSprinting = true;
        squad.Tick(4);
        float drained = soldier.Stamina;
        soldier.IsSprinting = false;
        soldier.IsSlowWalking = true;
        squad.Tick(1.4f);
        Near(drained, soldier.Stamina);
        squad.Tick(0.5f);
        Near(drained + 7, soldier.Stamina);
        squad.SetPaused(true);
        True(!soldier.IsSlowWalking);
        squad.Tick(20);
        Near(drained + 7, soldier.Stamina);
        squad.SetPaused(false);
        True(squad.SelectNext());
        squad.Tick(1);
        Near(drained + 17, soldier.Stamina);
        True(squad.SelectNext());
        True(squad.SelectNext());
        Near(drained + 17, soldier.Stamina);
        squad.Tick(1);
        Near(drained + 37, soldier.Stamina);
    }

    private static void SprintRecoveryBlocksFireForItsFullDuration()
    {
        var squad = CreateSquad();
        squad.Tick(0.5f);
        SoldierState soldier = squad.Controlled;
        soldier.IsMoving = soldier.IsSprinting = true;
        squad.Tick(0.1f);
        Near(0.45f, soldier.SprintRecoveryRemaining);
        soldier.IsMoving = soldier.IsSprinting = false;
        True(!squad.FireControlled().HasValue);
        Equal(5, soldier.Weapon.Rounds);
        squad.Tick(0.44f);
        True(!squad.FireControlled().HasValue);
        squad.Tick(0.011f);
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
        Equal(4, soldier.Weapon.Rounds);
    }

    private static void SprintRecoveryBelongsToTheSoldierAndFreezesOnPause()
    {
        var squad = CreateSquad();
        squad.Tick(0.5f);
        SoldierState first = squad.Controlled;
        first.IsMoving = first.IsSprinting = true;
        squad.Tick(0.1f);
        first.IsMoving = first.IsSprinting = false;
        True(squad.SelectNext());
        Near(0.45f, first.SprintRecoveryRemaining);
        Near(0, squad.Controlled.SprintRecoveryRemaining);
        squad.Tick(0.1f);
        Near(0.35f, first.SprintRecoveryRemaining);
        squad.SetPaused(true);
        squad.Tick(20);
        Near(0.35f, first.SprintRecoveryRemaining);
        squad.SetPaused(false);
        True(squad.SelectNext());
        True(squad.SelectNext());
        True(ReferenceEquals(first, squad.Controlled));
        Near(0.35f, first.SprintRecoveryRemaining);
        squad.Tick(0.36f);
        Near(0, first.SprintRecoveryRemaining);
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
    }

    private static void StationarySprintInputDoesNotStartRecovery()
    {
        var squad = CreateSquad();
        squad.Tick(0.5f);
        squad.Controlled.IsSprinting = true;
        squad.Controlled.IsMoving = false;
        squad.Tick(0.1f);
        Near(0, squad.Controlled.SprintRecoveryRemaining);
        squad.Controlled.IsSprinting = false;
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
    }

    private static void ReloadSurvivesHandoff()
    {
        var squad = CreateSquad();
        var a = squad.Controlled;
        a.TakeDamage(40);
        squad.Tick(0.35f);
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
        squad.Tick(0.65f);
        squad.ReloadControlled();
        squad.Tick(1);
        float remaining = a.Weapon.ReloadRemaining;
        True(squad.SelectNext());
        Near(remaining, a.Weapon.ReloadRemaining);
        Equal(4, a.Weapon.Rounds);
        squad.Tick(0.8f);
        Near(remaining - 0.8f, a.Weapon.ReloadRemaining);
        squad.SelectNext();
        squad.SelectNext();
        True(ReferenceEquals(a, squad.Controlled));
        Equal(60, a.Health);
        squad.Tick(a.Weapon.ReloadRemaining + 0.01f);
        Equal(5, a.Weapon.Rounds);
    }

    private static void QueuedReloadCompletesUnderAi()
    {
        var squad = CreateSquad();
        var a = squad.Controlled;
        for (int shot = 0; shot < 4; shot++) { a.Weapon.Fire(); a.Weapon.Tick(0.65f); }
        a.Weapon.Fire();
        True(a.Weapon.ReloadQueued);
        squad.SelectNext();
        squad.Tick(0.65f);
        Near(3.8f, a.Weapon.ReloadRemaining);
        squad.Tick(3.81f);
        Equal(5, a.Weapon.Rounds);
        True(!a.IsPlayerControlled);
    }

    private static void PauseFreezesAllSoldiers()
    {
        var squad = CreateSquad();
        var a = squad.Controlled;
        a.Weapon.Fire();
        a.Weapon.RequestReload();
        squad.SelectNext();
        float lockTime = squad.Controlled.FireLockRemaining;
        double elapsed = squad.Elapsed;
        squad.SetPaused(true);
        squad.Tick(100);
        Equal(elapsed, squad.Elapsed);
        Near(0.65f, a.Weapon.CycleRemaining);
        Near(lockTime, squad.Controlled.FireLockRemaining);
        True(!squad.SelectNext());
        True(!squad.FireControlled().HasValue);
        True(!squad.ReloadControlled().HasValue);
        squad.SetPaused(false);
        squad.Tick(0.65f);
        Near(3.2f, a.Weapon.ReloadRemaining);
    }

    private static void StaminaAndStanceSurviveHandoff()
    {
        var squad = CreateSquad();
        var a = squad.Controlled;
        a.IsSprinting = true;
        squad.Tick(2);
        float stamina = a.Stamina;
        a.SetStance(Stance.Prone);
        squad.SelectNext(); squad.SelectNext(); squad.SelectNext();
        Near(stamina, a.Stamina);
        Equal(Stance.Prone, a.Stance);
        True(!a.IsSprinting);
    }

    private static void DeadSoldiersAreSkipped()
    {
        var squad = CreateSquad();
        squad.Members[1].TakeDamage(100);
        squad.SelectNext();
        Equal(2, squad.ControlledIndex);
        squad.Controlled.TakeDamage(100);
        True(!squad.SelectNext());
        squad.Tick(SoldierState.LastStandDuration);
        squad.Tick(0.59f);
        Equal(2, squad.ControlledIndex);
        squad.Tick(0.02f);
        Equal(0, squad.ControlledIndex);
        True(squad.Controlled.IsPlayerControlled);
        True(!squad.Members[2].IsPlayerControlled);
    }

    private static void TotalLossClearsControl()
    {
        var squad = CreateSquad();
        foreach (var member in squad.Members) member.TakeDamage(100);
        squad.Tick(SoldierState.LastStandDuration + 1);
        True(squad.Controlled == null);
        True(!squad.SelectNext());
        True(!squad.FireControlled().HasValue);
        foreach (var member in squad.Members) True(!member.IsPlayerControlled);
    }

    private static void RepeatedReloadDoesNotRestart()
    {
        var weapon = new WeaponState();
        weapon.Fire();
        weapon.RequestReload();
        weapon.Tick(1.65f);
        Near(2.2f, weapon.ReloadRemaining);
        Equal(WeaponResult.Reloading, weapon.RequestReload());
        Near(2.2f, weapon.ReloadRemaining);
        weapon.Tick(2.21f);
        Equal(5, weapon.Rounds);
    }

    private static void DeathDoesNotGrantAmmo()
    {
        var soldier = new SoldierState("A");
        soldier.Weapon.Fire();
        soldier.Weapon.Tick(0.65f);
        soldier.Weapon.RequestReload();
        soldier.TakeDamage(100);
        soldier.Tick(10);
        Equal(4, soldier.Weapon.Rounds);
        True(!soldier.Weapon.IsReloading);
        True(!soldier.SetStance(Stance.Crouching));
    }

    private static void HandoffBlocksImmediateFire()
    {
        var squad = CreateSquad();
        squad.Tick(1);
        squad.SelectNext();
        True(!squad.FireControlled().HasValue);
        squad.Tick(0.36f);
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
    }

    private static void TickPartitionDoesNotChangeReload()
    {
        var a = new WeaponState();
        var b = new WeaponState();
        a.Fire(); b.Fire(); a.RequestReload(); b.RequestReload();
        a.Tick(3.9f);
        for (int i = 0; i < 390; i++) b.Tick(0.01f);
        Equal(a.Rounds, b.Rounds);
        Near(a.ReloadRemaining, b.ReloadRemaining);
    }

    private static void AutomaticHandoffWeightsHeightButManualSwitchKeepsOrder()
    {
        foreach (float height in new[] { 2f, 3f })
        {
            var squad = CreateSquad();
            squad.SetMemberPosition(0, 0, 0, 0);
            squad.SetMemberPosition(1, 0, height, 0);
            squad.SetMemberPosition(2, 8, 0, 0);
            squad.Controlled.TakeDamage(100);
            squad.Tick(SoldierState.LastStandDuration);
            squad.Tick(0.6f);
            Equal(height == 2 ? 1 : 2, squad.ControlledIndex);
        }
        var manual = CreateSquad();
        manual.SetMemberPosition(1, 0, 3, 0);
        manual.SetMemberPosition(2, 1, 0, 0);
        True(manual.SelectNext());
        Equal(1, manual.ControlledIndex);
    }

    private static void HandoffWaitsForFadeAndKeepsTheNewMembersState()
    {
        var squad = CreateSquad();
        squad.Controlled.TakeDamage(100);
        squad.Tick(SoldierState.LastStandDuration);
        SoldierState next = squad.Members[1];
        next.TakeDamage(40);
        next.IsSprinting = true;
        next.Tick(2);
        next.SetStance(Stance.Prone);
        next.Weapon.Fire();
        next.Weapon.RequestReload();
        float stamina = next.Stamina;
        True(!squad.SelectNext());
        squad.Tick(0.5f);
        Equal(0, squad.ControlledIndex);
        True(squad.IsHandoffActive);
        True(!squad.FireControlled().HasValue);
        True(!squad.ReloadControlled().HasValue);
        squad.Tick(0.1f);
        Equal(1, squad.ControlledIndex);
        Near(1, squad.HandoffOpacity);
        Equal(60, next.Health);
        Equal(4, next.Weapon.Rounds);
        Equal(Stance.Prone, next.Stance);
        Near(stamina, next.Stamina);
        Near(0.05f, next.Weapon.CycleRemaining);
        Near(0.35f, next.FireLockRemaining);
        True(!squad.SelectNext());
        True(!squad.FireControlled().HasValue);
        True(!squad.ReloadControlled().HasValue);
        squad.Tick(2);
        Near(1, squad.HandoffOpacity);
        True(squad.InputLocked);
        squad.Tick(0.15f);
        Near(0.5f, squad.HandoffOpacity);
        squad.Tick(0.151f);
        True(!squad.InputLocked);
        Near(0, squad.HandoffOpacity);
        Near(0.949f, next.Weapon.ReloadRemaining);
    }

    private static void HandoffUsesPositionsAtSelectionTime()
    {
        var squad = CreateSquad();
        squad.SetMemberPosition(1, 1, 0, 0);
        squad.SetMemberPosition(2, 8, 0, 0);
        squad.Controlled.TakeDamage(100);
        squad.Tick(SoldierState.LastStandDuration);
        squad.Tick(0.3f);
        squad.SetMemberPosition(1, 9, 0, 0);
        squad.SetMemberPosition(2, 2, 0, 0);
        squad.Tick(0.3f);
        Equal(2, squad.ControlledIndex);
    }

    private static void PauseFreezesTheCasualtyTransition()
    {
        var squad = CreateSquad();
        squad.Controlled.TakeDamage(100);
        squad.Tick(SoldierState.LastStandDuration);
        squad.Tick(0.2f);
        float opacity = squad.HandoffOpacity;
        squad.SetPaused(true);
        squad.Tick(20);
        Near(0.2f, squad.HandoffElapsed);
        Near(opacity, squad.HandoffOpacity);
        Equal(0, squad.ControlledIndex);
        squad.SetPaused(false);
        squad.Tick(0.4f);
        Equal(1, squad.ControlledIndex);
    }

    private static void ConsecutiveCasualtiesRestartTheLockWithoutRevealingTheWorld()
    {
        var squad = CreateSquad();
        squad.Controlled.TakeDamage(100);
        squad.Tick(SoldierState.LastStandDuration);
        squad.Tick(1);
        Equal(1, squad.ControlledIndex);
        squad.Controlled.TakeDamage(100);
        squad.Tick(0);
        True(squad.IsRepeatedCasualty);
        Near(1, squad.HandoffOpacity);
        Equal("B", squad.LastCasualty.Name);
        True(!squad.SelectNext());
        squad.Tick(0.6f);
        Equal(2, squad.ControlledIndex);
        squad.Tick(2.29f);
        True(squad.InputLocked);
        squad.Tick(0.02f);
        True(!squad.InputLocked);
        squad.Controlled.TakeDamage(100);
        True(squad.Controlled.IsDying);
        Near(SoldierState.LastStandDuration, squad.Controlled.DyingRemaining);
    }

    private static void HandoffTimingDoesNotDependOnTickPartition()
    {
        var whole = CreateSquad();
        var divided = CreateSquad();
        foreach (SquadSimulation squad in new[] { whole, divided })
        {
            squad.Members[1].Weapon.Fire();
            squad.Members[1].Weapon.RequestReload();
            squad.Controlled.TakeDamage(100);
        }
        whole.Tick(4.5f);
        for (int i = 0; i < 300; i++) divided.Tick(0.015f);
        Equal(whole.ControlledIndex, divided.ControlledIndex);
        True(!whole.InputLocked && !divided.InputLocked);
        Near(whole.Controlled.Weapon.ReloadRemaining, divided.Controlled.Weapon.ReloadRemaining);
        Equal(5, whole.Controlled.Weapon.Rounds);
        Equal(5, divided.Controlled.Weapon.Rounds);
        Near(whole.Controlled.FireLockRemaining, divided.Controlled.FireLockRemaining);
    }

    private static void HandoffRejectsInvalidPositions()
    {
        var squad = CreateSquad();
        Throws(() => squad.SetMemberPosition(-1, 0, 0, 0));
        Throws(() => squad.SetMemberPosition(3, 0, 0, 0));
        Throws(() => squad.SetMemberPosition(0, float.NaN, 0, 0));
        Throws(() => squad.SetMemberPosition(0, 0, float.PositiveInfinity, 0));
        Throws(() => squad.SetMemberPosition(0, 0, 0, float.NegativeInfinity));
        squad.SetMemberPosition(0, float.MaxValue, 0, 0);
        squad.SetMemberPosition(1, -float.MaxValue, 0, 0);
        squad.SetMemberPosition(2, 0, 0, 0);
        squad.Controlled.TakeDamage(100);
        squad.Tick(SoldierState.LastStandDuration);
        squad.Tick(0.6f);
        Equal(2, squad.ControlledIndex);
    }

    private static void InvalidTimeIsRejected()
    {
        foreach (float time in new[] { -1f, float.NaN, float.PositiveInfinity })
        {
            Throws(() => CreateSquad().Tick(time));
            Throws(() => new WeaponState().Tick(time));
            Throws(() => new SoldierState("A").Tick(time));
        }
    }

    private static void FatalWoundAllowsOnlyOneLastShotBeforeTheMemorial()
    {
        var squad = CreateSquad();
        squad.Tick(1);
        SoldierState old = squad.Controlled;
        old.TakeDamage(100);
        Equal(0, old.Health);
        True(old.IsAlive);
        True(!old.SetStance(Stance.Prone));
        True(!squad.SelectNext());
        True(!squad.ReloadControlled().HasValue);
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
        squad.Tick(0.66f);
        True(!squad.FireControlled().HasValue);
        Equal(4, old.Weapon.Rounds);
        squad.Tick(0.84f);
        True(!old.IsAlive);
        True(squad.IsHandoffActive);
        Near(0, squad.HandoffElapsed);
        True(squad.HandoffOpacity >= 0.65f);
        squad.Tick(0.6f);
        Equal(1, squad.ControlledIndex);
        True(squad.InputLocked);
        squad.Tick(2.31f);
        True(!squad.InputLocked);
    }

    private static void PauseFreezesTheLastStandAndItsWeapon()
    {
        var squad = CreateSquad();
        squad.Tick(1);
        SoldierState old = squad.Controlled;
        old.Weapon.Fire();
        old.TakeDamage(100);
        squad.Tick(0.2f);
        True(!old.TakeDamage(35));
        Near(1.3f, old.DyingRemaining);
        squad.SetPaused(true);
        double elapsed = squad.Elapsed;
        squad.Tick(100);
        Equal(elapsed, squad.Elapsed);
        True(old.IsAlive);
        Near(0.45f, old.Weapon.CycleRemaining);
        squad.SetPaused(false);
        squad.Tick(1.29f);
        True(old.IsAlive);
        True(!squad.IsHandoffActive);
        squad.Tick(0.02f);
        True(!old.IsAlive);
        Near(0.01f, squad.HandoffElapsed);
    }

    private static void FatalWoundDoesNotSkipWeaponReadiness()
    {
        var squad = CreateSquad();
        squad.Tick(1);
        SoldierState old = squad.Controlled;
        old.Weapon.Fire();
        old.TakeDamage(100);
        Equal(WeaponResult.Cycling, squad.FireControlled().Value);
        squad.Tick(0.66f);
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
        squad.Tick(0.66f);
        True(!squad.FireControlled().HasValue);

        var reloading = CreateSquad();
        reloading.Tick(1);
        SoldierState loader = reloading.Controlled;
        loader.Weapon.Fire();
        reloading.Tick(0.65f);
        loader.Weapon.RequestReload();
        loader.TakeDamage(100);
        True(!loader.Weapon.IsReloading);
        Equal(4, loader.Weapon.Rounds);
        Equal(WeaponResult.Accepted, reloading.FireControlled().Value);
        reloading.Tick(1.5f);
        Equal(3, loader.Weapon.Rounds);
        True(!loader.Weapon.IsReloading);
    }

    private static void FatalWoundCancelsAnEmptyReloadWithoutGrantingAmmunition()
    {
        var squad = CreateSquad();
        squad.Tick(1);
        SoldierState soldier = squad.Controlled;
        for (int i = 0; i < WeaponState.Capacity; i++)
        {
            Equal(WeaponResult.Accepted, squad.FireControlled().Value);
            squad.Tick(WeaponState.CycleDuration);
        }
        True(soldier.Weapon.IsReloading);
        squad.Tick(soldier.Weapon.ReloadRemaining - 0.1f);
        soldier.TakeDamage(100);
        True(!soldier.Weapon.IsReloading);
        Equal(WeaponResult.Empty, squad.FireControlled().Value);
        True(soldier.LastShotAvailable);
        squad.Tick(1);
        Equal(0, soldier.Weapon.Rounds);
        True(!soldier.Weapon.IsReloading);
    }

    private static void LastStandNeverStartsAQueuedReload()
    {
        var squad = CreateSquad();
        squad.Tick(1);
        SoldierState soldier = squad.Controlled;
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);
        Equal(WeaponResult.Accepted, squad.ReloadControlled().Value);
        soldier.TakeDamage(100);
        True(!soldier.Weapon.ReloadQueued);
        Near(WeaponState.CycleDuration, soldier.Weapon.CycleRemaining);
        Equal(WeaponResult.Cycling, squad.FireControlled().Value);
        squad.Tick(0.66f);
        True(!soldier.Weapon.IsReloading);
        Equal(WeaponResult.Accepted, squad.FireControlled().Value);

        var lastRound = CreateSquad();
        lastRound.Tick(1);
        SoldierState shooter = lastRound.Controlled;
        for (int i = 0; i < WeaponState.Capacity - 1; i++)
        {
            Equal(WeaponResult.Accepted, lastRound.FireControlled().Value);
            lastRound.Tick(WeaponState.CycleDuration);
        }
        shooter.TakeDamage(100);
        Equal(WeaponResult.Accepted, lastRound.FireControlled().Value);
        True(!shooter.Weapon.ReloadQueued);
        lastRound.Tick(0.66f);
        True(!shooter.Weapon.IsReloading);
        Equal(0, shooter.Weapon.Rounds);
        True(!lastRound.FireControlled().HasValue);
    }

    private static void FatigueRequiresRecovery()
    {
        var squad = CreateSquad();
        var a = squad.Controlled;
        a.IsSprinting = true;
        squad.Tick(12);
        True(a.IsFatigued);
        Near(0, a.Stamina);
        squad.Tick(1.4f);
        Near(0, a.Stamina);
        squad.Tick(1);
        True(a.IsFatigued);
        squad.Tick(0.76f);
        True(!a.IsFatigued);
    }

    private static void RosterCannotBeMutated()
    {
        var a = new SoldierState("A");
        var roster = new[] { a, new SoldierState("B") };
        var squad = new SquadSimulation(roster);
        roster[0] = new SoldierState("Replacement");
        True(ReferenceEquals(a, squad.Controlled));
        bool rejected = false;
        try { new SquadSimulation(a, a); }
        catch (ArgumentException) { rejected = true; }
        True(rejected);
    }

    private static void SoloSquadDoesNotResetControl()
    {
        var a = new SoldierState("A");
        var squad = new SquadSimulation(a);
        squad.Tick(1);
        True(!squad.SelectNext());
        Near(0, a.FireLockRemaining);
    }

    private static void ReloadStopsSprint()
    {
        var squad = CreateSquad();
        squad.Controlled.Weapon.Fire();
        squad.Controlled.IsSprinting = true;
        Equal(WeaponResult.Accepted, squad.ReloadControlled().Value);
        True(!squad.Controlled.IsSprinting);
        True(squad.Controlled.Weapon.ReloadQueued);
    }

    private static void DefenseWaitsForPreparationAndDeployment()
    {
        var mission = new DefenseMission();
        mission.Tick(11, 3, 0, 0, 0);
        Equal(DefensePhase.Preparing, mission.Phase);
        True(!mission.NeedsWave);
        mission.Tick(1, 3, 0, 0, 0);
        Equal(1, mission.CurrentWave);
        Equal(3, mission.WaveSize);
        True(mission.NeedsWave);
        mission.Tick(1, 3, 0, 0, 0);
        Equal(DefensePhase.Assault, mission.Phase);
        mission.ConfirmWaveSpawned();
        True(!mission.NeedsWave);
        mission.Tick(1, 3, 3, 0, 0);
        Equal(DefensePhase.Assault, mission.Phase);
    }

    private static void DefenseRequiresAllThreeWaves()
    {
        var mission = new DefenseMission();
        mission.Tick(12, 3, 0, 0, 0);
        for (int wave = 1; wave <= 3; wave++)
        {
            Equal(wave, mission.CurrentWave);
            Equal(wave + 2, mission.WaveSize);
            mission.ConfirmWaveSpawned();
            mission.Tick(1, 3, 0, 0, 0);
            if (wave == 3) break;
            Equal(DefensePhase.Regrouping, mission.Phase);
            mission.Tick(7, 3, 0, 0, 0);
            True(!mission.NeedsWave);
            mission.Tick(1, 3, 0, 0, 0);
        }
        Equal(DefensePhase.Won, mission.Phase);
        True(mission.Finished);
        Equal(DefenseFailure.None, mission.Failure);
    }

    private static void DefenseContestsAndRecoversCapture()
    {
        var mission = new DefenseMission();
        mission.Tick(12, 3, 0, 0, 0);
        mission.ConfirmWaveSpawned();
        mission.Tick(4, 3, 3, 0, 1);
        Near(40, mission.Capture);
        mission.Tick(3, 3, 3, 1, 2);
        Near(40, mission.Capture);
        mission.Tick(2, 3, 3, 0, 0);
        Near(30, mission.Capture);
        mission.Tick(20, 3, 3, 0, 0);
        Near(0, mission.Capture);
    }

    private static void DefenseLosesOnOverrunOrSquadLoss()
    {
        var mission = new DefenseMission();
        mission.Tick(12, 3, 0, 0, 0);
        mission.ConfirmWaveSpawned();
        mission.Tick(10, 3, 3, 0, 1);
        Equal(DefenseFailure.PositionOverrun, mission.Failure);
        Near(100, mission.Capture);
        True(mission.Finished);
        var lostSquad = new DefenseMission();
        lostSquad.Tick(0, 0, 0, 0, 0);
        Equal(DefenseFailure.SquadLost, lostSquad.Failure);
    }

    private static void DefenseTimesOutAndFreezesResult()
    {
        var mission = new DefenseMission();
        mission.Tick(12, 3, 0, 0, 0);
        mission.ConfirmWaveSpawned();
        mission.Tick(168, 3, 3, 0, 0);
        Equal(DefenseFailure.TimeExpired, mission.Failure);
        double elapsed = mission.Elapsed;
        mission.Tick(100, 0, 0, 0, 0);
        Equal(elapsed, mission.Elapsed);
        Equal(DefenseFailure.TimeExpired, mission.Failure);
    }

    private static void DefenseRejectsInvalidInputs()
    {
        foreach (float time in new[] { -1f, float.NaN, float.PositiveInfinity })
            Throws(() => new DefenseMission().Tick(time, 3, 0, 0, 0));
        Throws(() => new DefenseMission().Tick(0, 3, 0, 4, 0));
        Throws(() => new DefenseMission().Tick(0, 3, 1, 0, 2));
        bool rejected = false;
        try { new DefenseMission().ConfirmWaveSpawned(); }
        catch (InvalidOperationException) { rejected = true; }
        True(rejected);
    }

    private static void SkirmishResolvesEliminationAndFreezes()
    {
        foreach (var sample in new[]
        {
            (Friends: 2, Enemies: 0, Result: SkirmishResult.Victory),
            (Friends: 0, Enemies: 2, Result: SkirmishResult.Defeat),
            (Friends: 0, Enemies: 0, Result: SkirmishResult.Draw)
        })
        {
            var round = new SkirmishRound();
            round.Tick(2, 3, 3, false);
            round.Tick(1, sample.Friends, sample.Enemies, false);
            Equal(sample.Result, round.Result);
            True(round.Finished);
            round.Tick(10, 3, 3, false);
            Equal(3d, round.Elapsed);
        }
    }

    private static void SkirmishWaitsForCasualtiesAndGrenades()
    {
        var round = new SkirmishRound();
        round.Tick(2, 1, 0, true);
        Equal(SkirmishResult.InProgress, round.Result);
        round.Tick(1, 0, 0, false);
        Equal(SkirmishResult.Draw, round.Result);
        Equal(3d, round.Elapsed);
    }

    private static void SkirmishTimesOutAndRejectsInvalidInputs()
    {
        var round = new SkirmishRound();
        round.Tick(SkirmishRound.TimeLimit, 3, 2, true);
        Equal(SkirmishResult.InProgress, round.Result);
        round.Tick(0, 3, 2, false);
        Equal(SkirmishResult.Draw, round.Result);
        foreach (float time in new[] { -1f, float.NaN, float.PositiveInfinity })
            Throws(() => new SkirmishRound().Tick(time, 3, 3, false));
        Throws(() => new SkirmishRound().Tick(0, -1, 3, false));
        Throws(() => new SkirmishRound().Tick(0, 3, 4, false));
    }

    private static void GrenadesBelongToEachSoldierAndCannotBeUsedAfterDeath()
    {
        var squad = CreateSquad();
        SoldierState first = squad.Controlled;
        True(first.TryUseGrenade());
        True(first.TryUseGrenade());
        True(!first.TryUseGrenade());
        True(squad.SelectNext());
        SoldierState second = squad.Controlled;
        Equal(2, second.GrenadesRemaining);
        second.TakeDamage(100);
        True(second.IsDying);
        True(!second.TryUseGrenade());
        squad.Tick(SoldierState.LastStandDuration);
        True(!second.TryUseGrenade());
        Equal(2, second.GrenadesRemaining);
        Equal(0, first.GrenadesRemaining);
    }

    private static void GrenadeDamageFallsOffAndRejectsInvalidDistances()
    {
        Equal(120, GrenadeRules.DamageAtDistance(0));
        Equal(60, GrenadeRules.DamageAtDistance(2.5f));
        Equal(0, GrenadeRules.DamageAtDistance(5));
        Equal(0, GrenadeRules.DamageAtDistance(10));
        foreach (float distance in new[] { -1f, float.NaN, float.PositiveInfinity })
            Throws(() => GrenadeRules.DamageAtDistance(distance));
    }

    private static void KillFeedIdentifiesFriendlyGrenadeCasualties()
    {
        var feed = new KillFeed();
        feed.Record("A", "B", true, 1, true, true);
        True(feed.Entries[0].AttackerFriendly);
        True(feed.Entries[0].VictimFriendly);
        True(feed.Entries[0].Explosive);
        feed.Record("A", "C", true, 2);
        True(!feed.Entries[1].VictimFriendly);
        True(!feed.Entries[1].Explosive);
    }

    private static void True(bool value) { if (!value) throw new Exception("Assertion failed."); }
    private static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}.");
    }
    private static void Near(float expected, float actual, float tolerance = 0.001f)
    {
        if (Math.Abs(expected - actual) > tolerance) throw new Exception($"Expected {expected}, got {actual}.");
    }
    private static void Throws(Action action)
    {
        try { action(); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new Exception("Expected ArgumentOutOfRangeException.");
    }
}
