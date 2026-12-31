using Meitou.Data.Gameplay.Ai;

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
        Assert.Equal("LocalGuardFactionMatch", reason);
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
    public void CombatantCannotBeSelectedAsLocalGuard()
    {
        Assert.False(TownGuardEligibility.IsEligibleLocalGuard(
            TownFaction, TaskType.Patrol, inCombat: true, TownFaction, ShinobiFaction, out var reason));
        Assert.Equal("InCombat", reason);
    }
}
