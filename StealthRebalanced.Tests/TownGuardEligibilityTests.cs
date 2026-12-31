using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using StealthRebalanced.Perception;

namespace StealthRebalanced.Tests;

public sealed class TownGuardEligibilityTests
{
    private const int TownFaction = 22;
    private const int ShinobiFaction = 7;

    [Theory]
    [InlineData(TaskType.Patrol)]
    [InlineData(TaskType.PatrolTown)]
    [InlineData(TaskType.StandAtGuardNodeHomebuilding)]
    [InlineData(TaskType.ManTheGate)]
    [InlineData(TaskType.Bodyguard)]
    public void RecognizesLocalGuardJobs(TaskType job)
    {
        Assert.True(TownGuardEligibility.IsEligibleLocalGuard(
            TownFaction, job, inCombat: false, TownFaction, ShinobiFaction, out var reason));
        Assert.Equal("GuardJobRole", reason);
    }

    [Theory]
    [InlineData(TaskType.StandAtShopkeeperNode)]
    [InlineData(TaskType.StayInHome)]
    [InlineData(TaskType.WanderTown)]
    [InlineData(TaskType.Shopping)]
    [InlineData(TaskType.RelaxInTownPackage)]
    public void RecognizesOnlyExplicitCivilianWitnessJobs(TaskType job)
    {
        Assert.True(TownGuardEligibility.IsLocalCivilianJob(job) ||
                    TownGuardEligibility.IsShopkeeperJob(job));
        Assert.False(TownGuardEligibility.IsGuardJob(job));
    }

    [Theory]
    [InlineData(TaskType.Idle)]
    [InlineData(TaskType.Wanderer)]
    [InlineData(TaskType.GoHomebuilding)]
    [InlineData(TaskType.Patrol)]
    [InlineData(null)]
    public void UnknownOrNonCivilianJobsDoNotBecomeCivilianWitnesses(TaskType? job)
    {
        Assert.False(TownGuardEligibility.IsLocalCivilianJob(job));
        Assert.False(TownGuardEligibility.IsShopkeeperJob(job));
    }

    [Fact]
    public void PatrolIsNotMisclassifiedAsCivilian()
    {
        Assert.True(TownGuardEligibility.IsGuardJob(TaskType.Patrol));
        Assert.False(TownGuardEligibility.IsLocalCivilianJob(TaskType.Patrol));
    }


    [Fact]
    public void MoveOrderContinuesOnlyARecentRecordedGuardResponse()
    {
        var response = new LastKnownPositionRecord(
            new LastingId(11UL), new LastingId(22UL), 100, default);

        Assert.True(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.MoveCusOrdered, hasResponseRecord: true, response, currentTick: 105, maxAgeTicks: 10));
        Assert.False(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.MoveCusOrdered, hasResponseRecord: false, response, currentTick: 105, maxAgeTicks: 10));
        Assert.False(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.MoveCusOrdered, hasResponseRecord: true, response, currentTick: 111, maxAgeTicks: 10));

        var dispatched = response with
        {
            InvestigationIssued = true,
            SearchStartedTick = 105,
            SearchDeadlineTick = 130
        };
        Assert.True(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.MoveCusOrdered, hasResponseRecord: true, dispatched, currentTick: 120, maxAgeTicks: 10));
        Assert.False(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.MoveCusOrdered, hasResponseRecord: true, dispatched, currentTick: 131, maxAgeTicks: 10));
        Assert.False(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.Patrol, hasResponseRecord: true, response, currentTick: 105, maxAgeTicks: 10));
    }

    [Fact]
    public void MoveOrderContinuesFinalPendingAttackButNotIssuedAttack()
    {
        var attacked = new LastKnownPositionRecord(
            new LastingId(11UL), new LastingId(22UL), 100, default,
            WarningCount: 3, AttackIssued: true);
        var completedWarnings = attacked with { WarningCount = 3, AttackIssued = false };

        Assert.False(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.MoveCusOrdered, true, attacked, 105, 10));
        Assert.True(TownGuardEligibility.IsActiveResponseContinuation(
            TaskType.MoveCusOrdered, true, completedWarnings, 105, 10));
    }

    [Theory]
    [InlineData(-1, -1)]
    [InlineData(999, 22)]
    [InlineData(22, 999)]
    public void GuardRoleDoesNotDependOnTownOrFaction(int characterFaction, int townFaction)
    {
        Assert.True(TownGuardEligibility.IsEligibleLocalGuard(
            characterFaction, TaskType.Patrol, inCombat: false, townFaction, ShinobiFaction, out var reason));
        Assert.Equal("GuardJobRole", reason);
    }

    [Fact]
    public void CombatantCannotBeSelectedAsLocalGuard()
    {
        Assert.False(TownGuardEligibility.IsEligibleLocalGuard(
            TownFaction, TaskType.Patrol, inCombat: true, TownFaction, ShinobiFaction, out var reason));
        Assert.Equal("InCombat", reason);
    }
}
