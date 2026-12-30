using System.IO;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using StealthRebalanced.Perception;

namespace StealthRebalanced.Tests;

public sealed class GuardPerceptionJournalTests
{
    [Fact]
    public void Observe_KeepsTheNewestSnapshotPerObserverTargetPair()
    {
        var journal = new GuardPerceptionJournal();
        var observer = new LastingId(101UL);
        var target = new LastingId(202UL);

        Assert.True(journal.Observe(CreateRecord(observer, target, 100, StealthExposure.Noticed)));
        Assert.False(journal.Observe(CreateRecord(observer, target, 99, StealthExposure.Noticed)));
        Assert.True(journal.Observe(CreateRecord(observer, target, 101, StealthExposure.Detected)));

        Assert.Equal(1, journal.Count);
        Assert.True(journal.TryGet(observer, target, out var latest));
        Assert.Equal(101L, latest.ObservationTick);
        Assert.Equal(StealthExposure.Detected, latest.Exposure);
    }

    [Fact]
    public void Expire_RemovesAWatcherWhenItsNativeWindowHasPassed()
    {
        var journal = new GuardPerceptionJournal();
        var observer = new LastingId(101UL);
        var target = new LastingId(202UL);
        journal.Observe(CreateRecord(observer, target, 100, StealthExposure.Noticed));

        journal.Expire(currentTick: 110, maxAgeTicks: 10);
        Assert.Equal(1, journal.Count);

        journal.Expire(currentTick: 111, maxAgeTicks: 10);
        Assert.Empty(journal.Records);
    }

    [Fact]
    public void IsWithinWindow_RejectsFutureAndExpiredObservations()
    {
        Assert.True(GuardPerceptionJournal.IsWithinWindow(105, 100, 5));
        Assert.False(GuardPerceptionJournal.IsWithinWindow(106, 100, 5));
        Assert.False(GuardPerceptionJournal.IsWithinWindow(99, 100, 5));
        Assert.False(GuardPerceptionJournal.IsWithinWindow(105, 100, -1));
    }

    [Fact]
    public void Observe_RejectsLevelsThatAreNotStoredInTheNativeWatcherList()
    {
        var journal = new GuardPerceptionJournal();
        var observer = new LastingId(101UL);
        var target = new LastingId(202UL);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            journal.Observe(CreateRecord(observer, target, 10, StealthExposure.Near)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            journal.Observe(CreateRecord(observer, target, 10, StealthExposure.Unobserved)));
        Assert.Empty(journal.Records);
    }

    [Fact]
    public void Observe_RejectsMissingStableIdsAndNegativeTicks()
    {
        var journal = new GuardPerceptionJournal();

        Assert.Throws<ArgumentException>(() =>
            journal.Observe(CreateRecord(LastingId.None, new LastingId(202UL), 10, StealthExposure.Noticed)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            journal.Observe(CreateRecord(new LastingId(101UL), new LastingId(202UL), -1, StealthExposure.Noticed)));
        Assert.Empty(journal.Records);
    }

    [Fact]
    public void SaveData_RoundTripsStablePairIdsAndNativeSenseFacts()
    {
        var expected = CreateRecord(
            new LastingId(0x123400000001),
            new LastingId(0x123400000002),
            1234,
            StealthExposure.Detected) with
        {
            ObserverFaction = 5,
            TargetFaction = 9,
            HasSenseEntry = true,
            SenseFaded = false,
            Seen = true,
            Heard = false,
            SpotMeterFull = true,
            SenseTick = 1234,
            SensePlace = new Vector3(12.5f, 3f, -8.25f)
        };

        var source = new GuardPerceptionJournal();
        source.Observe(expected);

        using var stream = new MemoryStream();
        source.Write(stream);
        stream.Position = 0;

        var restored = new GuardPerceptionJournal();
        restored.Read(stream);

        Assert.Equal(1, restored.Count);
        Assert.Equal(expected, restored[0]);
    }

    [Fact]
    public void Read_RejectsAnUnsupportedSaveFormat()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(0x53525047);
            writer.Write(99);
            writer.Write(0);
        }
        stream.Position = 0;

        Assert.Throws<InvalidDataException>(() => new GuardPerceptionJournal().Read(stream));
    }

    [Fact]
    public void Journal_KeepsOnlyTheNewestCapacityPairs()
    {
        var journal = new GuardPerceptionJournal();
        for (int i = 1; i <= GuardPerceptionJournal.Capacity + 5; i++)
        {
            journal.Observe(CreateRecord(
                new LastingId((ulong)i),
                new LastingId((ulong)(1000 + i)),
                i,
                StealthExposure.Noticed));
        }

        Assert.Equal(GuardPerceptionJournal.Capacity, journal.Count);
        Assert.False(journal.TryGet(new LastingId(1UL), new LastingId(1001UL), out _));
        Assert.True(journal.TryGet(
            new LastingId((ulong)(GuardPerceptionJournal.Capacity + 5)),
            new LastingId((ulong)(1000 + GuardPerceptionJournal.Capacity + 5)),
            out _));
    }

    private static GuardPerceptionRecord CreateRecord(
        LastingId observer,
        LastingId target,
        long tick,
        StealthExposure exposure) =>
        new(
            observer,
            target,
            tick,
            exposure,
            ObserverFaction: 2,
            TargetFaction: 1,
            HasSenseEntry: false,
            SenseFaded: false,
            Seen: false,
            Heard: false,
            SpotMeterFull: false,
            SenseTick: long.MinValue,
            SensePlace: Vector3.Zero);
}
