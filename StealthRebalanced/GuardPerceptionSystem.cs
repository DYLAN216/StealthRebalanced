using System;
using System.IO;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Player;
using StealthRebalanced.Perception;

namespace StealthRebalanced;

/// <summary>
/// Reads Meitou's recent stealth-exposure records after all native systems have completed the tick.
/// It does not alter perception, AI, crimes, factions or character state.
/// </summary>
internal sealed class GuardPerceptionSystem : ITickSystem, IModSaveData, IStateHashed
{
    private readonly AggroSystem? _aggro;
    private readonly GuardPerceptionJournal _journal = new();

    public GuardPerceptionSystem(AggroSystem? aggro)
    {
        _aggro = aggro;
    }

    internal GuardPerceptionJournal Journal => _journal;

    /// <summary>
    /// SlowWorld is serial and runs after commit, so native exposure effects and forced notices for this tick
    /// have already updated CharacterCold.Watchers. End anchoring also lets later standard systems call Notice.
    /// </summary>
    public void SlowWorld(World world)
    {
        var maxAgeTicks = NativeWatcherWindowTicks(world);
        if (_aggro is not null)
        {
            var table = world.Characters;
            for (int targetSlot = 0; targetSlot < table.HighWater; targetSlot++)
            {
                var target = table.Cold(targetSlot);
                if (target is null || !target.IsPlayer)
                    continue;

                var watchers = target.Watchers;
                if (watchers is null || watchers.Count == 0)
                    continue;

                var targetId = table.IdOf(targetSlot);
                var targetLastingId = EnsureLastingId(world, targetId, target);
                if (targetLastingId.IsNone)
                    continue;

                foreach (var watcher in watchers)
                {
                    if (watcher.Level is not (StealthExposure.Noticed or StealthExposure.Detected))
                        continue;

                    if (!GuardPerceptionJournal.IsWithinWindow(world.Tick, watcher.Tick, maxAgeTicks))
                        continue;

                    if (!table.TryResolveNext(watcher.Looker, out int observerSlot) || observerSlot == targetSlot)
                        continue;

                    var observer = table.Cold(observerSlot);
                    if (observer is null || observer.IsPlayer)
                        continue;

                    bool hasSenseEntry = false;
                    bool senseFaded = false;
                    bool seen = false;
                    bool heard = false;
                    long senseTick = long.MinValue;
                    Vector3 sensePlace = default;

                    if (_aggro.SensesOf(observerSlot) is { } senses)
                    {
                        senseFaded = senses.Faded;
                        if (senses.TryGet(targetId, out var entry))
                        {
                            hasSenseEntry = true;
                            seen = entry.Seen;
                            heard = entry.Heard;
                            senseTick = entry.Tick;
                            sensePlace = entry.Place;
                        }
                    }

                    var observerLastingId = EnsureLastingId(world, watcher.Looker, observer);
                    if (observerLastingId.IsNone)
                        continue;

                    var record = new GuardPerceptionRecord(
                        Observer: observerLastingId,
                        Target: targetLastingId,
                        ObservationTick: watcher.Tick,
                        Exposure: watcher.Level,
                        ObserverFaction: observer.Faction,
                        TargetFaction: target.Faction,
                        HasSenseEntry: hasSenseEntry,
                        SenseFaded: senseFaded,
                        Seen: seen,
                        Heard: heard,
                        SpotMeterFull: _aggro.Spotted(observerSlot, targetId),
                        SenseTick: senseTick,
                        SensePlace: sensePlace);

                    _journal.Observe(record);
                }
            }
        }

        // The native watcher list is a short-lived presentation surface. Keep our matching snapshot only
        // for the same window; longer suspicion memory belongs to a separate domain policy.
        _journal.Expire(world.Tick, maxAgeTicks);
    }

    public void Write(Stream stream) => _journal.Write(stream);

    public void Read(Stream stream) => _journal.Read(stream);

    public void Hash(ref StateHasher hasher) => _journal.Hash(ref hasher);

    private static LastingId EnsureLastingId(World world, CharacterId character, CharacterCold cold)
    {
        if (!cold.LastingId.IsNone)
            return cold.LastingId;

        // Save capture can overlap a tick. The engine explicitly refuses new lasting IDs during that
        // window; skip this sample and try on the next serial tick instead of faulting the system.
        try
        {
            return world.LastingIds.GetOrGive(character);
        }
        catch (InvalidOperationException)
        {
            return LastingId.None;
        }
    }

    private static long NativeWatcherWindowTicks(World world)
    {
        var tickSeconds = world.TickSeconds;
        if (!float.IsFinite(tickSeconds) || tickSeconds <= 0)
            return 1;

        return Math.Max(1L, (long)Math.Ceiling(AggroSystem.WatcherSeconds / tickSeconds));
    }
}
