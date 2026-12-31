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
    public void ResponseLatches_AllowThreeWarningsAndResetInvestigationOnFreshVisualContact()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);

        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryMarkWarningIssued(observer, target));
        Assert.False(journal.TryMarkWarningIssued(observer, target));
        Assert.True(journal.TryMarkInvestigationIssued(observer, target));
        Assert.False(journal.TryMarkInvestigationIssued(observer, target));

        journal.ObserveVisual(observer, target, 30, new Vector3(9, 0, 3), seen: true);
        Assert.True(journal.TryGet(observer, target, out var record));
        Assert.False(record.InvestigationIssued);
        Assert.True(record.WarningIssued);
        Assert.Equal(3, record.WarningCount);
    }

    [Fact]
    public void WarningEscalation_AllThreeWarningsAdvanceWithoutSightLoss()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);

        Assert.True(journal.TryMarkWarningIssued(observer, target, 120));
        Assert.True(journal.TryMarkWarningIssued(observer, target, 220));
        Assert.True(journal.TryMarkWarningIssued(observer, target, 320));
        Assert.False(journal.TryMarkWarningIssued(observer, target, 420));
        Assert.True(journal.TryMarkAttackIssued(observer, target));
        Assert.False(journal.TryMarkAttackIssued(observer, target));
        Assert.True(journal.TryGet(observer, target, out var record));
        Assert.Equal(3, record.WarningCount);
        Assert.True(record.AttackIssued);
    }

    [Fact]
    public void WarningTimerAndSearchWindow_RoundTripThroughSave()
    {
        var source = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        source.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);
        Assert.True(source.TryMarkWarningIssued(observer, target, 180));
        Assert.True(source.TrySetSearchWindow(observer, target, 190, 340));

        using var stream = new MemoryStream();
        source.Write(stream);
        stream.Position = 0;
        var restored = new LastKnownPositionJournal();
        restored.Read(stream);

        Assert.True(restored.TryGet(observer, target, out var record));
        Assert.Equal(180L, record.NextTransitionTick);
        Assert.Equal(190L, record.SearchStartedTick);
        Assert.Equal(340L, record.SearchDeadlineTick);
    }

    [Fact]
    public void LeavingStealth_PreservesRemainingWarningDelay()
    {
        var journal = new LastKnownPositionJournal();
        var observer = new LastingId(11UL);
        var target = new LastingId(22UL);
        journal.ObserveVisual(observer, target, 20, new Vector3(8, 0, 2), seen: true);
        Assert.True(journal.TryMarkWarningIssued(observer, target, 120));
        Assert.True(journal.TryPause(observer, target, 80));
        Assert.True(journal.TryResume(observer, target, 200));
        Assert.True(journal.TryGet(observer, target, out var record));
        Assert.Equal(240L, record.NextTransitionTick);
        Assert.False(record.StealthPaused);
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
