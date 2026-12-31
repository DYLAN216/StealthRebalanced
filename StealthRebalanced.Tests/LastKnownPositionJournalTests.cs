using System.IO;
using System.Numerics;
using Meitou.Simulation;
using StealthRebalanced.Perception;

namespace StealthRebalanced.Tests;

public sealed class LastKnownPositionJournalTests
{
    [Fact]
    public void ObserveVisual_StoresOnlyConfirmedSight()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);

        Assert.False(journal.ObserveVisual(observer, target, 10, new Vector3(1, 2, 3), seen: false));
        Assert.Empty(journal.Records);
        Assert.True(journal.ObserveVisual(observer, target, 11, new Vector3(4, 5, 6), seen: true));
        Assert.True(journal.TryGet(observer, target, out var record));
        Assert.Equal(11L, record.SeenTick);
        Assert.Equal(new Vector3(4, 5, 6), record.Position);
    }

    [Fact]
    public void ObserveVisual_DoesNotMovePositionWhenSightIsLostOrOlderEvidenceArrives()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);

        Assert.False(journal.ObserveVisual(observer, target, 21, new Vector3(99, 0, 0), seen: false));
        Assert.False(journal.ObserveVisual(observer, target, 19, new Vector3(1, 0, 0), seen: true));
        Assert.True(journal.TryGet(observer, target, out var record));
        Assert.Equal(20L, record.SeenTick);
        Assert.Equal(new Vector3(8, 0, 2), record.Position);
    }


    [Fact]
    public void ResponseLatches_AreOneShotUntilFreshVisualContact()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);

        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.False(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryMarkInvestigationIssued(observer, target));
        Assert.False(journal.TryMarkInvestigationIssued(observer, target));

        journal.ObserveVisual(observer, target, 30, new Vector3(9, 0, 3), seen: true);
        Assert.True(journal.TryGet(observer, target, out var record));
        Assert.False(record.InvestigationIssued);
        Assert.True(record.WarningIssued);
    }

    [Fact]
    public void WarningEscalation_SecondWarningRequiresSightLossAndReacquisition()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);

        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.False(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryMarkSightLost(observer, target));
        Assert.False(journal.TryMarkSightLost(observer, target));

        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.False(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryGetWarningCount(observer, target, out int count));
        Assert.Equal(2, count);
    }

    [Fact]
    public void ThirdReacquisition_ArmsAttackOnlyAfterSecondWarningAndSightLoss()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);

        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryMarkSightLost(observer, target));
        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryMarkSightLost(observer, target));

        Assert.True(journal.TryMarkAttackIssued(observer, target));
        Assert.False(journal.TryMarkAttackIssued(observer, target));
        Assert.True(journal.TryGetWarningCount(observer, target, out int count));
        Assert.Equal(3, count);
        Assert.True(journal.TryGet(observer, target, out var record));
        Assert.True(record.AttackIssued);
    }

    [Fact]
    public void InspectionHold_StartsOnceAndCompletesAfterArrival()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);
        Assert.True(journal.TryMarkInvestigationIssued(observer, target));

        Assert.True(journal.TryStartInspection(observer, target, 100));
        Assert.False(journal.TryStartInspection(observer, target, 101));
        Assert.True(journal.TryGet(observer, target, out var started));
        Assert.Equal(100L, started.InspectionStartedTick);
        Assert.False(started.InspectionCompleted);

        Assert.True(journal.TryCompleteInspection(observer, target));
        Assert.False(journal.TryCompleteInspection(observer, target));
        Assert.True(journal.TryGet(observer, target, out var completed));
        Assert.True(completed.InspectionCompleted);
    }

    [Fact]
    public void SaveData_RoundTripsLastKnownVisualPosition()
    {
        var source = new LastKnownPositionJournal();
        source.ObserveVisual(new LastingId(11UL), new LastingId(22UL), 123, new Vector3(12.5f, 3, -8.25f), seen: true);

        using var stream = new MemoryStream();
        source.Write(stream);
        stream.Position = 0;
        var restored = new LastKnownPositionJournal();
        restored.Read(stream);

        Assert.True(restored.TryGet(new LastingId(11UL), new LastingId(22UL), out var record));
        Assert.Equal(123L, record.SeenTick);
        Assert.Equal(new Vector3(12.5f, 3, -8.25f), record.Position);
    }
}


public sealed class TownGuardEligibilityTests
{
    [Theory]
    [InlineData(38)]
    [InlineData(45)]
    [InlineData(49)]
    [InlineData(149)]
    [InlineData(157)]
    [InlineData(180)]
    [InlineData(222)]
    [InlineData(234)]
    [InlineData(268)]
    public void RecognizesNativeGuardJobRows(int row)
    {
        Assert.True(TownGuardEligibility.IsGuardJob((Meitou.Data.Gameplay.Ai.TaskType)row));
    }

    [Theory]
    [InlineData(22)]
    [InlineData(20)]
    [InlineData(43)]
    public void RejectsNonGuardJobRows(int row)
    {
        Assert.False(TownGuardEligibility.IsGuardJob((Meitou.Data.Gameplay.Ai.TaskType)row));
    }

    [Theory]
    [InlineData(38, false, 4, 4, 9, true)]
    [InlineData(157, false, 4, 4, 9, true)]
    [InlineData(180, false, 4, 4, 9, true)]
    [InlineData(268, false, 4, 4, 9, true)]
    [InlineData(22, false, 4, 4, 9, false)]
    [InlineData(38, true, 4, 4, 9, false)]
    [InlineData(38, false, 5, 4, 9, false)]
    [InlineData(38, false, 9, 4, 9, false)]
    [InlineData(38, false, -1, 4, 9, false)]
    [InlineData(38, false, 4, -1, 9, false)]
    [InlineData(-1, false, 4, 4, 9, false)]
    public void EligibilityUsesGuardJobAndFactionContext(
        int runningRow, bool inCombat, int characterFaction, int townFaction, int shinobiFaction, bool expected)
    {
        Meitou.Data.Gameplay.Ai.TaskType? row = runningRow < 0
            ? null
            : (Meitou.Data.Gameplay.Ai.TaskType)runningRow;

        Assert.Equal(expected, TownGuardEligibility.IsEligibleLocalGuard(
            characterFaction, row, inCombat, townFaction, shinobiFaction, out _));
    }
}
