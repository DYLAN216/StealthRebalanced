using System;
using System.IO;
using System.Numerics;
using Meitou.Modding;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Player;
using Meitou.Simulation.Movement;
using System.Collections.Generic;
using StealthRebalanced.Perception;

namespace StealthRebalanced;

/// <summary>
/// Reads Meitou's recent stealth-exposure records after all native systems have completed the tick.
/// It does not alter perception, AI, crimes, factions or character state.
/// </summary>
internal sealed class GuardPerceptionSystem : ITickSystem, IModSaveData, IStateHashed
{
    private readonly AggroSystem? _aggro;
    private readonly DialogueSystem? _dialogue;
    private readonly Action<string> _log;
    private readonly GuardPerceptionJournal _journal = new();
    private readonly LastKnownPositionJournal _lastKnownPositions = new();
    // Runtime-only state: remembers the guard's movement mode only while this system instance is
    // actively speeding up an investigation. Intentionally excluded from Write/Read/Hash.
    private readonly Dictionary<LastingId, byte> _investigationOriginalSpeedModes = new();
    // Diagnostic-only throttle: one eligibility sample per observer/target pair every 120 ticks.
    private readonly Dictionary<CharacterId, long> _eligibilityDiagnosticTicks = new();
    // Throttle pursuit destination refreshes per guard/player pair while the player remains visible in stealth.
    private readonly Dictionary<(LastingId Observer, LastingId Target), long> _warningApproachOrderTicks = new();
    // Throttle LKP diagnostics independently from LKP state updates; visual samples can change every tick.
    private readonly Dictionary<(LastingId Observer, LastingId Target), long> _lastLkpLogTicks = new();
    // Reassert dispatched investigation orders when a native guard job takes control again.
    private readonly Dictionary<(LastingId Observer, LastingId Target), long> _investigationOrderTicks = new();
    // Deduplicates native civilian intruder alarms by the timestamp written to squad memory.
    private readonly Dictionary<(LastingId Observer, LastingId Target), double> _civilianAlarmTimes = new();
    private readonly Dictionary<LastingId, int> _civilianSpeakerCounts = new();
    private readonly HashSet<LastingId> _civilianAlertedTargets = new();
    private long _nextSummaryTick;
    private bool _reportedMissingAggro;

    public GuardPerceptionSystem(AggroSystem? aggro, DialogueSystem? dialogue, Action<string> log)
    {
        _aggro = aggro;
        _dialogue = dialogue;
        _log = log;
        _log(aggro is null
            ? "[SR][Perception] Diagnostic adapter initialized, but AggroSystem was not found. Perception sampling is DISABLED."
            : "[SR][Perception] Guard response adapter initialized. Native perception is read-only; test orders and speech are enabled.");
    }

    internal GuardPerceptionJournal Journal => _journal;

    internal LastKnownPositionJournal LastKnownPositions => _lastKnownPositions;

    /// <summary>
    /// SlowWorld is serial and runs after commit, so native exposure effects and forced notices for this tick
    /// have already updated CharacterCold.Watchers. End anchoring also lets later standard systems call Notice.
    /// </summary>
    public void SlowWorld(World world)
    {
        var maxAgeTicks = NativeWatcherWindowTicks(world);
        int playerTargets = 0;
        int watcherEntries = 0;
        int acceptedSamples = 0;
        int newPairs = 0;
        int updatedPairs = 0;
        int unresolvedObservers = 0;
        int missingLastingIds = 0;

        if (_aggro is not null)
        {
            var table = world.Characters;
            for (int targetSlot = 0; targetSlot < table.HighWater; targetSlot++)
            {
                var target = table.Cold(targetSlot);
                if (target is null || !target.IsPlayer)
                    continue;

                playerTargets++;
                var watchers = target.Watchers;
                if (watchers is null || watchers.Count == 0)
                    continue;

                watcherEntries += watchers.Count;
                var targetId = table.IdOf(targetSlot);
                var targetLastingId = EnsureLastingId(world, targetId, target);
                if (targetLastingId.IsNone)
                {
                    missingLastingIds++;
                    continue;
                }

                bool targetSneaking = target.Crouched || (target.Orders & CharacterOrders.Sneak) != 0;
                foreach (var watcher in watchers)
                {
                    if (!targetSneaking)
                    {
                        if (table.TryResolveNext(watcher.Looker, out int pausedSlot) &&
                            !table.Cold(pausedSlot)!.IsPlayer)
                        {
                            var pausedObserver = table.Cold(pausedSlot)!;
                            var pausedObserverId = EnsureLastingId(world, watcher.Looker, pausedObserver);
                            if (!pausedObserverId.IsNone)
                            {
                                _lastKnownPositions.TryPause(pausedObserverId, targetLastingId, world.Tick);
                                RestoreInvestigationSpeed(pausedObserver, pausedObserverId);
                            }
                        }
                        continue;
                    }

                    if (watcher.Level is not (StealthExposure.Noticed or StealthExposure.Detected))
                        continue;

                    if (!GuardPerceptionJournal.IsWithinWindow(world.Tick, watcher.Tick, maxAgeTicks))
                        continue;

                    if (!table.TryResolveNext(watcher.Looker, out int observerSlot) || observerSlot == targetSlot)
                    {
                        unresolvedObservers++;
                        continue;
                    }

                    var observer = table.Cold(observerSlot);
                    if (observer is null || observer.IsPlayer)
                        continue;

                    // Only local guards may investigate or escalate. Visitors, civilians,
                    // traders and Shinobi remain witnesses only and never receive aggressive orders.
                    var observerPosition = table.Next[observerSlot].Position;
                    var runningRow = observer.Running?.Row;
                    var observerLastingId = EnsureLastingId(world, watcher.Looker, observer);
                    if (observerLastingId.IsNone)
                    {
                        missingLastingIds++;
                        continue;
                    }

                    bool eligibleLocalGuard = TownGuardEligibility.IsEligibleLocalGuard(
                        runningRow, observer.InCombat, out string eligibilityReason);
                    bool eligibleCivilian = TownGuardEligibility.IsLocalCivilianJob(runningRow) ||
                        TownGuardEligibility.IsShopkeeperJob(runningRow);

                    // MoveCusOrdered is not a guard job. Accept it only as a continuation of a
                    // recently observed, already-qualified guard/player response pair. This keeps
                    // the guard eligible while its own approach order replaces the native job row,
                    // without promoting civilians, visitors or unrelated movers.
                    bool hasActiveResponse = _lastKnownPositions.TryGet(
                        observerLastingId, targetLastingId, out var activeResponse);
                    if (!eligibleLocalGuard &&
                        eligibilityReason == "NotGuardJob" &&
                        TownGuardEligibility.IsActiveResponseContinuation(
                            runningRow, hasActiveResponse, activeResponse, world.Tick, maxAgeTicks))
                    {
                        eligibleLocalGuard = true;
                        eligibilityReason = "ActiveGuardResponse";
                    }

                    // Native event 17 (INTRUDER_FOUND) writes MemoryTag.Intruder to the
                    // witness's squad memory. Use that documented native signal—not generic
                    // Noticed/Detected exposure—to request a nearby guard response.
                    // The native dialogue event remains responsible for the civilian's own
                    // line, including any "sound the alarm" speech/action in its dialogue data.
                    if (!eligibleLocalGuard &&
                        TownGuardEligibility.IsLocalCivilianJob(runningRow) &&
                        observer.SquadId >= 0 &&
                        _dialogue?.Memory.Find(world, observer.SquadId, targetId) is { } civilianMemory &&
                        (civilianMemory.Long & (1u << MemoryTag.Intruder)) != 0)
                    {
                        double alarmAgeHours = world.GameHours - civilianMemory.Time;
                        var alarmPair = (observerLastingId, targetLastingId);
                        if (alarmAgeHours >= 0 && alarmAgeHours <= 4.0 / 3600.0 &&
                            (!_civilianAlarmTimes.TryGetValue(alarmPair, out double previousAlarmTime) ||
                             civilianMemory.Time > previousAlarmTime))
                        {
                            _civilianAlarmTimes[alarmPair] = civilianMemory.Time;
                            _log($"[SR][CivilianAlarm][INTRUDER_FOUND] witness={observerLastingId.Value} target={targetLastingId.Value} squad={observer.SquadId} ageSeconds={alarmAgeHours * 3600.0:F2} action=deferred-to-warning-sequence");
                        }
                    }

                    var diagnosticObserver = watcher.Looker;
                    if (!_eligibilityDiagnosticTicks.TryGetValue(diagnosticObserver, out long lastEligibilityLogTick) ||
                        world.Tick - lastEligibilityLogTick >= 120)
                    {
                        _eligibilityDiagnosticTicks[diagnosticObserver] = world.Tick;
                        _log($"[SR][GuardEligibility][SAMPLE] tick={world.Tick} observer={watcher.Looker} target={targetId} position=({observerPosition.X:F2},{observerPosition.Y:F2},{observerPosition.Z:F2}) characterFaction={observer.Faction} runningRow={runningRow?.ToString() ?? "None"} runningRowId={(runningRow.HasValue ? (int)runningRow.Value : -1)} inCombat={observer.InCombat} eligible={eligibleLocalGuard} reason={eligibilityReason}");
                    }

                    if (!eligibleLocalGuard && !eligibleCivilian)
                    {
                        RestoreInvestigationSpeed(observer, observerLastingId);
                        continue;
                    }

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

                    // Only native visual evidence may refresh the LKP. Hearing, forced notices and
                    // watcher expiry must never move a guard's remembered destination.
                    if (record.HasSenseEntry && record.Seen)
                    {
                        _lastKnownPositions.ObserveVisual(
                            record.Observer, record.Target, record.SenseTick, record.SensePlace, seen: true);

                        var lkpPair = (record.Observer, record.Target);
                        const long lkpLogIntervalTicks = 120;
                        if (!_lastLkpLogTicks.TryGetValue(lkpPair, out long lastLkpLogTick) ||
                            world.Tick - lastLkpLogTick >= lkpLogIntervalTicks)
                        {
                            _lastLkpLogTicks[lkpPair] = world.Tick;
                            _log($"[SR][Perception][LKP] observer={record.Observer.Value} target={record.Target.Value} seenTick={record.SenseTick} position=({record.SensePlace.X:F2},{record.SensePlace.Y:F2},{record.SensePlace.Z:F2})");
                        }
                    }

                    // A visible player who remains in stealth must not be able to keep stealing
                    // from a distance. Bring the guard close enough to issue the warning first.
                    // The movement destination is refreshed at a low frequency so a moving player
                    // cannot simply walk away while the guard keeps heading to a stale position.
                    int currentWarningCount = _lastKnownPositions.TryGetWarningCount(record.Observer, record.Target, out int warningCountForApproach)
                        ? warningCountForApproach
                        : 0;
                    bool waitingForWarning = currentWarningCount < 2 &&
                        (currentWarningCount == 0 ||
                         (_lastKnownPositions.TryGet(record.Observer, record.Target, out var approachState) &&
                          approachState.SightLostAfterWarning));
                    // Keep ownership of the approach order while visual contact is maintained.
                    // Native guard goals may reclaim Running.Row between samples, so refresh even
                    // when the current row still says MoveCusOrdered. Use the latest player position
                    // at a restrained cadence instead of alternating with the native static-guard goal.
                    if (eligibleLocalGuard && record.HasSenseEntry && record.Seen && waitingForWarning)
                    {
                        Vector3 playerPosition = table.Next[targetSlot].Position;
                        float distanceSquared = Vector3.DistanceSquared(observerPosition, playerPosition);
                        const float warningDistance = 4.0f;
                        if (distanceSquared > warningDistance * warningDistance)
                        {
                            long refreshInterval = Math.Max(1L, (long)Math.Ceiling(0.5 / Math.Max(0.001f, world.TickSeconds)));
                            var pair = (record.Observer, record.Target);
                            if (!_warningApproachOrderTicks.TryGetValue(pair, out long lastOrderTick) ||
                                world.Tick - lastOrderTick >= refreshInterval)
                            {
                                var approach = world.GiveOrder(
                                    watcher.Looker,
                                    TaskType.MoveCusOrdered,
                                    point: playerPosition,
                                    queued: false);
                                if (approach.CanRun)
                                {
                                    _warningApproachOrderTicks[pair] = world.Tick;
                                    _log($"[SR][GuardResponse][APPROACH_REFRESH] observer={record.Observer.Value} target={record.Target.Value} distance={Math.Sqrt(distanceSquared):F2} destination=({playerPosition.X:F2},{playerPosition.Y:F2},{playerPosition.Z:F2}) runningRow={runningRow?.ToString() ?? "None"} result={approach}");
                                }
                                else
                                {
                                    _log($"[SR][GuardResponse][APPROACH_BLOCKED] observer={record.Observer.Value} target={record.Target.Value} runningRow={runningRow?.ToString() ?? "None"} result={approach}");
                                }
                            }
                        }
                        else
                        {
                            _warningApproachOrderTicks.Remove((record.Observer, record.Target));
                        }
                    }

                    if (record.HasSenseEntry && !record.Seen)
                        _lastKnownPositions.TryMarkSightLost(record.Observer, record.Target);

                    // While a local guard follows a player who is still sneaking, let it run
                    // with a 1.5x walking-speed cap until it reaches warning distance. This is
                    // temporary and shares the same restore path as LKP investigation speed.
                    if (record.Seen)
                    {
                        Vector3 currentPlayerPosition = table.Next[targetSlot].Position;
                        float pursuitDistanceSquared = Vector3.DistanceSquared(
                            observerPosition, currentPlayerPosition);
                        bool activelyFollowingSneakingPlayer =
                            eligibleLocalGuard && waitingForWarning &&
                            pursuitDistanceSquared > 4.0f * 4.0f;

                        if (activelyFollowingSneakingPlayer)
                        {
                            if (!_investigationOriginalSpeedModes.ContainsKey(record.Observer))
                                _investigationOriginalSpeedModes.Add(record.Observer, observer.RunSpeed);
                            observer.RunSpeed = (byte)SpeedMode.Run;
                            observer.SpeedCaps.Set(
                                "stealth.rebalanced.investigation",
                                Math.Max(0.1f, table.Next[observerSlot].WalkSpeed * 1.5f));
                        }
                        else
                        {
                            RestoreInvestigationSpeed(observer, record.Observer);
                        }
                    }
                    else if (_lastKnownPositions.TryGet(record.Observer, record.Target, out var lastKnown))
                    {
                        var guardPosition = table.Next[observerSlot].Position;
                        float distanceSquared = Vector3.DistanceSquared(guardPosition, lastKnown.Position);
                        if (distanceSquared > 100f)
                        {
                            if (!_investigationOriginalSpeedModes.ContainsKey(record.Observer))
                                _investigationOriginalSpeedModes.Add(record.Observer, observer.RunSpeed);
                            observer.RunSpeed = (byte)SpeedMode.Run;
                            observer.SpeedCaps.Set("stealth.rebalanced.investigation", Math.Max(0.1f, table.Next[observerSlot].WalkSpeed * 1.5f));
                        }
                        else
                        {
                            RestoreInvestigationSpeed(observer, record.Observer);

                            // Once the guard reaches the last visually confirmed position, keep it
                            // there for four in-game seconds before ending this inspection phase.
                            // The destination remains the stored LKP; current player position is never read.
                            if (lastKnown.InvestigationIssued && !lastKnown.InspectionCompleted)
                            {
                                if (lastKnown.InspectionStartedTick < 0)
                                {
                                    _lastKnownPositions.TryStartInspection(record.Observer, record.Target, world.Tick);
                                    _log($"[SR][GuardResponse][INSPECT_START] observer={record.Observer.Value} target={record.Target.Value} tick={world.Tick} durationSeconds=4");
                                }
                                else
                                {
                                    long inspectionTicks = Math.Max(1L, (long)Math.Ceiling(4.0 / Math.Max(0.001f, world.TickSeconds)));
                                    if (world.Tick - lastKnown.InspectionStartedTick >= inspectionTicks &&
                                        _lastKnownPositions.TryCompleteInspection(record.Observer, record.Target))
                                    {
                                        _log($"[SR][GuardResponse][INSPECT_COMPLETE] observer={record.Observer.Value} target={record.Target.Value} tick={world.Tick}");
                                    }
                                }
                            }
                        }

                        if (!lastKnown.InvestigationIssued && !lastKnown.InspectionCompleted)
                        {
                            // This is an immediate investigation command, not a waypoint to append
                            // behind the guard's native patrol/static-duty queue. Meitou returns Run
                            // for an order that can start now; queued orders may also return Run while
                            // waiting, so do not queue this first response behind the native job.
                            var order = world.GiveOrder(
                                watcher.Looker,
                                TaskType.MoveCusOrdered,
                                point: lastKnown.Position,
                                queued: false);
                            if (order.CanRun)
                            {
                                _lastKnownPositions.TryMarkInvestigationIssued(record.Observer, record.Target);
                                _log($"[SR][GuardResponse][INVESTIGATE] observer={record.Observer.Value} target={record.Target.Value} lastKnown=({lastKnown.Position.X:F2},{lastKnown.Position.Y:F2},{lastKnown.Position.Z:F2}) queued=false runningRowAfter={observer.Running?.Row.ToString() ?? "None"} result={order}");
                            }
                            else
                            {
                                _log($"[SR][GuardResponse][ORDER_BLOCKED] observer={record.Observer.Value} target={record.Target.Value} result={order}");
                            }
                        }
                    }

                    bool existed = _journal.TryGet(record.Observer, record.Target, out var previous);
                    if (!_journal.Observe(record))
                        continue;

                    acceptedSamples++;
                    if (!existed)
                    {
                        newPairs++;
                        _log($"[SR][Perception][NEW] observer={record.Observer.Value} target={record.Target.Value} exposure={record.Exposure} tick={record.ObservationTick} observerFaction={record.ObserverFaction} targetFaction={record.TargetFaction} senseEntry={record.HasSenseEntry} seen={record.Seen} heard={record.Heard} faded={record.SenseFaded} spotMeterFull={record.SpotMeterFull}");
                    }
                    else if (record.ObservationTick > previous.ObservationTick)
                    {
                        updatedPairs++;
                        _log($"[SR][Perception][UPDATE] observer={record.Observer.Value} target={record.Target.Value} exposure={record.Exposure} tick={record.ObservationTick} seen={record.Seen} heard={record.Heard} spotMeterFull={record.SpotMeterFull}");
                    }
                }
            }
        }
        else if (!_reportedMissingAggro)
        {
            _reportedMissingAggro = true;
            _log("[SR][Perception][ERROR] AggroSystem unavailable. No perception samples can be collected.");
        }

        ProcessTimedResponses(world);

        // Continue the inspection timer even after Meitou expires the temporary watcher entry.
        // The journal is bounded (256 pairs), so this does not scan the world or query player position.
        var lkpRecords = _lastKnownPositions.Records;
        for (int i = 0; i < lkpRecords.Count; i++)
        {
            var lkp = lkpRecords[i];
            if (!lkp.InvestigationIssued || lkp.InspectionCompleted)
                continue;

            var guardId = world.LastingIds.Find(lkp.Observer);
            if (guardId.IsNone || !world.Characters.TryResolveNext(guardId, out int guardSlot))
                continue;

            var guard = world.Characters.Cold(guardSlot);
            if (guard is null || guard.IsPlayer || guard.InCombat)
            {
                if (guard is not null) RestoreInvestigationSpeed(guard, lkp.Observer);
                continue;
            }

            float distanceSquared = Vector3.DistanceSquared(world.Characters.Next[guardSlot].Position, lkp.Position);
            if (distanceSquared > 100f)
                continue;

            RestoreInvestigationSpeed(guard, lkp.Observer);
            if (lkp.InspectionStartedTick < 0)
            {
                _lastKnownPositions.TryStartInspection(lkp.Observer, lkp.Target, world.Tick);
                _log($"[SR][GuardResponse][INSPECT_START] observer={lkp.Observer.Value} target={lkp.Target.Value} tick={world.Tick} durationSeconds=4");
                continue;
            }

            long inspectionTicks = Math.Max(1L, (long)Math.Ceiling(4.0 / Math.Max(0.001f, world.TickSeconds)));
            if (world.Tick - lkp.InspectionStartedTick >= inspectionTicks &&
                _lastKnownPositions.TryCompleteInspection(lkp.Observer, lkp.Target))
            {
                _log($"[SR][GuardResponse][INSPECT_COMPLETE] observer={lkp.Observer.Value} target={lkp.Target.Value} tick={world.Tick}");
            }
        }

        int beforeExpire = _journal.Count;
        _journal.Expire(world.Tick, maxAgeTicks);
        int expired = beforeExpire - _journal.Count;
        if (expired > 0)
            _log($"[SR][Perception][EXPIRE] removed={expired} activePairs={_journal.Count} tick={world.Tick}");

        // A compact heartbeat helps distinguish a working adapter with no current exposure from a system
        // that is not ticking. At a typical tick rate this is approximately every ten in-game seconds.
        if (world.Tick >= _nextSummaryTick)
        {
            long summaryInterval = Math.Max(1L, (long)Math.Ceiling(10.0 / Math.Max(0.001f, world.TickSeconds)));
            _nextSummaryTick = world.Tick + summaryInterval;
            _log($"[SR][Perception][HEARTBEAT] tick={world.Tick} playerTargets={playerTargets} watcherEntries={watcherEntries} accepted={acceptedSamples} newPairs={newPairs} updatedPairs={updatedPairs} unresolvedObservers={unresolvedObservers} missingLastingIds={missingLastingIds} activePairs={_journal.Count} watcherWindowTicks={maxAgeTicks}");
        }
    }

    private void ProcessTimedResponses(World world)
    {
        if (_aggro is null || _dialogue is null) return;
        var records = _lastKnownPositions.Records;
        for (int i = 0; i < records.Count; i++)
        {
            var response = records[i];
            if (response.AttackIssued) continue;
            var observerId = world.LastingIds.Find(response.Observer);
            var targetId = world.LastingIds.Find(response.Target);
            if (observerId.IsNone || targetId.IsNone ||
                !world.Characters.TryResolveNext(observerId, out int observerSlot) ||
                !world.Characters.TryResolveNext(targetId, out int targetSlot)) continue;

            var observer = world.Characters.Cold(observerSlot);
            var target = world.Characters.Cold(targetSlot);
            if (observer is null || target is null || observer.IsPlayer || !target.IsPlayer || observer.InCombat) continue;

            bool sneaking = target.Crouched || (target.Orders & CharacterOrders.Sneak) != 0;
            if (!sneaking)
            {
                _lastKnownPositions.TryPause(response.Observer, response.Target, world.Tick);
                continue;
            }

            if (response.StealthPaused)
                _lastKnownPositions.TryResume(response.Observer, response.Target, world.Tick);

            bool seen = false;
            if (_aggro.SensesOf(observerSlot) is { } senses &&
                senses.TryGet(targetId, out var sense))
                seen = sense.Seen;

            if (!seen)
            {
                if (response.SearchStartedTick < 0)
                {
                    long searchTicks = SecondsToTicks(world, 5 + (int)((response.Observer.Value ^ response.Target.Value ^ (ulong)world.Tick) % 6));
                    _lastKnownPositions.TrySetSearchWindow(response.Observer, response.Target, world.Tick, world.Tick + searchTicks);
                    response = response with { SearchStartedTick = world.Tick, SearchDeadlineTick = world.Tick + searchTicks };
                }

                // Native guard goals can reclaim control immediately after a one-shot MoveCusOrdered.
                // Keep the guard moving toward the same last-known incident position until it arrives,
                // but never overwrite combat and never chase the player's live position.
                float distanceSquared = Vector3.DistanceSquared(
                    world.Characters.Next[observerSlot].Position, response.Position);
                if (distanceSquared > 100f && world.Tick < response.SearchDeadlineTick)
                {
                    var pair = (response.Observer, response.Target);
                    long refreshTicks = SecondsToTicks(world, 1);
                    if (!_investigationOrderTicks.TryGetValue(pair, out long lastOrderTick) ||
                        world.Tick - lastOrderTick >= refreshTicks)
                    {
                        var investigate = world.GiveOrder(
                            observerId, TaskType.MoveCusOrdered, point: response.Position, queued: false);
                        if (investigate.CanRun)
                        {
                            _investigationOrderTicks[pair] = world.Tick;
                            if (!response.InvestigationIssued)
                                _lastKnownPositions.TryMarkInvestigationIssued(response.Observer, response.Target);
                            _log($"[SR][GuardResponse][INVESTIGATE_REFRESH] observer={response.Observer.Value} target={response.Target.Value} distance={Math.Sqrt(distanceSquared):F2} result={investigate}");
                        }
                        else
                        {
                            _log($"[SR][GuardResponse][INVESTIGATE_BLOCKED] observer={response.Observer.Value} target={response.Target.Value} result={investigate}");
                        }
                    }
                }
                else if (distanceSquared <= 100f)
                {
                    _investigationOrderTicks.Remove((response.Observer, response.Target));
                }

                if (world.Tick >= response.SearchDeadlineTick)
                {
                    _lastKnownPositions.TryAbandon(response.Observer, response.Target);
                    _investigationOrderTicks.Remove((response.Observer, response.Target));
                    _log($"[SR][GuardResponse][ABANDON] observer={response.Observer.Value} target={response.Target.Value} reason=search-timeout");
                }
                continue;
            }

            var currentRow = observer.Running?.Row;
            bool isGuard = TownGuardEligibility.IsGuardJob(currentRow) ||
                TownGuardEligibility.IsActiveResponseContinuation(currentRow, true, response, world.Tick, NativeWatcherWindowTicks(world));
            bool isCivilian = TownGuardEligibility.IsLocalCivilianJob(currentRow) || TownGuardEligibility.IsShopkeeperJob(currentRow);
            if (!isGuard && !isCivilian) continue;

            if (response.WarningCount < 3)
            {
                if (response.NextTransitionTick >= 0 && world.Tick < response.NextTransitionTick) continue;
                int speakers = 0;
                if (isCivilian && response.WarningCount == 0)
                {
                    _civilianSpeakerCounts.TryGetValue(response.Target, out speakers);
                    if (speakers >= 3) { _lastKnownPositions.TryAbandon(response.Observer, response.Target); continue; }
                }

                string line = response.WarningCount switch
                {
                    0 => isGuard ? "I'm watching you. That's your first warning." : "Hey! You're not supposed to be doing that!",
                    1 => isGuard ? "That's your second warning. Stop sneaking around." : "I can see you. Stop that!",
                    _ => isGuard ? "Final warning. Leave now." : "Guards! There's an intruder!"
                };
                if (_dialogue.Say(world, observerId, line, new SpeechOptions
                    { Seconds = 3.5f, Interrupting = true, Logged = true, Facing = targetId, OnlyWhenFree = false }))
                {
                    int nextCount = response.WarningCount + 1;
                    long nextTick = world.Tick + SecondsToTicks(world, 5 + (int)((response.Observer.Value + response.Target.Value + (ulong)nextCount) % 6));
                    _lastKnownPositions.TryMarkWarningIssued(response.Observer, response.Target, nextTick);
                    if (isCivilian && response.WarningCount == 0)
                        _civilianSpeakerCounts[response.Target] = speakers + 1;
                    _log($"[SR][Response][WARNING_{nextCount}] observer={response.Observer.Value} target={response.Target.Value} role={(isGuard ? "guard" : "civilian")}");
                }
                continue;
            }

            if (response.NextTransitionTick >= 0 && world.Tick < response.NextTransitionTick) continue;
            if (isGuard)
            {
                var attack = world.GiveOrder(observerId, TaskType.UnprovokedFocusedMeleeAttack, targetId);
                if (attack.CanRun && _lastKnownPositions.TryMarkAttackIssued(response.Observer, response.Target))
                {
                    world.Defer(new DialogueEvent(observerId, targetId, 66) { Tick = world.Tick + 1 });
                    _log($"[SR][GuardResponse][ATTACK] observer={response.Observer.Value} target={response.Target.Value} result={attack}");
                }
            }
            else if (_civilianAlertedTargets.Add(response.Target))
            {
                AlertNearbyGuards(world, response.Target, response.Position);
                _lastKnownPositions.TryMarkAttackIssued(response.Observer, response.Target);
                _log($"[SR][CivilianResponse][ALARM] witness={response.Observer.Value} target={response.Target.Value}");
            }
        }
    }

    private static long SecondsToTicks(World world, int seconds) =>
        Math.Max(1L, (long)Math.Ceiling(seconds / Math.Max(0.001f, world.TickSeconds)));

    private void AlertNearbyGuards(World world, LastingId targetId, Vector3 incidentPosition)
    {
        var table = world.Characters;
        const float radius = 30f;
        float radiusSquared = radius * radius;
        int scanned = 0;
        int inRadius = 0;
        int eligible = 0;
        int dispatched = 0;
        int rejectedCombat = 0;
        int rejectedRole = 0;
        float nearestEligibleDistance = float.PositiveInfinity;

        for (int slot = 0; slot < table.HighWater; slot++)
        {
            var guard = table.Cold(slot);
            if (guard is null || guard.IsPlayer)
                continue;

            scanned++;
            if (guard.InCombat)
            {
                rejectedCombat++;
                continue;
            }

            Vector3 guardPosition = table.Next[slot].Position;
            float distanceSquared = Vector3.DistanceSquared(guardPosition, incidentPosition);
            if (!TownGuardEligibility.IsEligibleLocalGuard(
                    guard.Running?.Row, guard.InCombat, out _))
            {
                rejectedRole++;
                continue;
            }

            float distance = MathF.Sqrt(distanceSquared);
            if (distance < nearestEligibleDistance)
                nearestEligibleDistance = distance;
            if (distanceSquared > radiusSquared)
                continue;

            inRadius++;
            eligible++;
            var guardId = table.IdOf(slot);
            var guardLastingId = EnsureLastingId(world, guardId, guard);
            if (guardLastingId.IsNone)
                continue;

            // Create a response record for the dispatched guard so MoveCusOrdered remains
            // associated with this incident and can be refreshed if the native job reclaims control.
            _lastKnownPositions.ObserveVisual(
                guardLastingId, targetId, world.Tick, incidentPosition, seen: true);

            var order = world.GiveOrder(
                guardId, TaskType.MoveCusOrdered, point: incidentPosition, queued: false);

            if (order.CanRun)
            {
                dispatched++;
                _investigationOrderTicks[(guardLastingId, targetId)] = world.Tick;
                _lastKnownPositions.TryMarkInvestigationIssued(guardLastingId, targetId);
            }
            else
            {
                _lastKnownPositions.TryAbandon(guardLastingId, targetId);
                _log($"[SR][CivilianResponse][GUARD_ALERT_BLOCKED] guard={guardLastingId.Value} target={targetId.Value} result={order}");
            }
        }

        string nearest = float.IsPositiveInfinity(nearestEligibleDistance)
            ? "none"
            : nearestEligibleDistance.ToString("F2");
        _log($"[SR][CivilianResponse][GUARD_ALERT_SCAN] target={targetId.Value} radius={radius:F1} scanned={scanned} eligibleInRadius={inRadius} dispatched={dispatched} rejectedCombat={rejectedCombat} rejectedRole={rejectedRole} nearestEligibleDistance={nearest}");
    }

    // Persist perception history, but never persist _investigationOriginalSpeedModes. The original
    // movement mode is temporary runtime state tied to an active investigation in this system instance.
    public void Write(Stream stream)
    {
        _journal.Write(stream);
        _lastKnownPositions.Write(stream);
    }

    public void Read(Stream stream)
    {
        // A load starts with no active runtime speed overrides; only the journals are restored.
        _investigationOriginalSpeedModes.Clear();
        _journal.Read(stream);
        _lastKnownPositions.Read(stream);
        _log($"[SR][Perception][LOAD] restoredPairs={_journal.Count} restoredLkp={_lastKnownPositions.Count}");
    }

    public void Hash(ref StateHasher hasher)
    {
        _journal.Hash(ref hasher);
        _lastKnownPositions.Hash(ref hasher);
    }

    private void RestoreInvestigationSpeed(CharacterCold character, LastingId id)
    {
        character.SpeedCaps.Remove("stealth.rebalanced.investigation");
        if (_investigationOriginalSpeedModes.Remove(id, out byte originalMode))
            character.RunSpeed = originalMode;
    }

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
