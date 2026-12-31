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
using Meitou.Simulation.Population;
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
    private readonly PopulationData _population;
    private readonly int _shinobiFaction;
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
    private long _nextSummaryTick;
    private bool _reportedMissingAggro;

    public GuardPerceptionSystem(AggroSystem? aggro, DialogueSystem? dialogue, PopulationData population, Action<string> log)
    {
        _aggro = aggro;
        _population = population;
        _shinobiFaction = population.FactionIndex("14491-rebirth.mod");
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

                foreach (var watcher in watchers)
                {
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
                    int observerTown = _population.TownAt(observerPosition);
                    int observerTownFaction = _population.FactionOfSite(observerTown);
                    var runningRow = observer.Running?.Row;
                    var observerLastingId = EnsureLastingId(world, watcher.Looker, observer);
                    if (observerLastingId.IsNone)
                    {
                        missingLastingIds++;
                        continue;
                    }

                    bool eligibleLocalGuard = TownGuardEligibility.IsEligibleLocalGuard(
                        observer.Faction, runningRow, observer.InCombat,
                        observerTownFaction, _shinobiFaction, out string eligibilityReason);

                    // MoveCusOrdered is not a guard job. Accept it only as a continuation of a
                    // recently observed, already-qualified guard/player response pair. This keeps
                    // the guard eligible while its own approach order replaces the native job row,
                    // without promoting civilians, visitors or unrelated movers.
                    if (!eligibleLocalGuard &&
                        eligibilityReason == "NotGuardJob" &&
                        runningRow == TaskType.MoveCusOrdered &&
                        _lastKnownPositions.TryGet(observerLastingId, targetLastingId, out var activeResponse) &&
                        world.Tick >= activeResponse.SeenTick &&
                        world.Tick - activeResponse.SeenTick <= maxAgeTicks &&
                        activeResponse.WarningCount < 3 &&
                        !activeResponse.AttackIssued)
                    {
                        eligibleLocalGuard = true;
                        eligibilityReason = "ActiveGuardResponse";
                    }

                    var diagnosticObserver = watcher.Looker;
                    if (!_eligibilityDiagnosticTicks.TryGetValue(diagnosticObserver, out long lastEligibilityLogTick) ||
                        world.Tick - lastEligibilityLogTick >= 120)
                    {
                        _eligibilityDiagnosticTicks[diagnosticObserver] = world.Tick;
                        _log($"[SR][GuardEligibility][SAMPLE] tick={world.Tick} observer={watcher.Looker} target={targetId} position=({observerPosition.X:F2},{observerPosition.Y:F2},{observerPosition.Z:F2}) characterFaction={observer.Faction} runningRow={runningRow?.ToString() ?? "None"} runningRowId={(runningRow.HasValue ? (int)runningRow.Value : -1)} inCombat={observer.InCombat} townId={observerTown} townFaction={observerTownFaction} shinobiFaction={_shinobiFaction} eligible={eligibleLocalGuard} reason={eligibilityReason}");
                    }

                    if (!eligibleLocalGuard)
                    {
                        bool localNonGuard = !observer.InCombat &&
                            observer.Faction >= 0 &&
                            observer.Faction == observerTownFaction &&
                            observer.Faction != _shinobiFaction &&
                            (TownGuardEligibility.IsShopkeeperJob(runningRow) ||
                             TownGuardEligibility.IsLocalCivilianJob(runningRow));

                        if (localNonGuard)
                        {
                            var localObserverId = EnsureLastingId(world, watcher.Looker, observer);
                            if (!localObserverId.IsNone)
                            {
                                if (watcher.Level is StealthExposure.Noticed or StealthExposure.Detected &&
                                    _aggro.SensesOf(observerSlot) is { } localSenses &&
                                    localSenses.TryGet(targetId, out var localSense))
                                {
                                    if (localSense.Seen && _aggro.Spotted(observerSlot, targetId))
                                    {
                                        _lastKnownPositions.ObserveVisual(
                                            localObserverId, targetLastingId, localSense.Tick, localSense.Place, seen: true);

                                        if (_lastKnownPositions.TryGetWarningCount(localObserverId, targetLastingId, out int localWarnings) &&
                                            localWarnings < 3 &&
                                            _lastKnownPositions.TryGet(localObserverId, targetLastingId, out var localState) &&
                                            (localWarnings == 0 || localState.SightLostAfterWarning))
                                        {
                                            if (localWarnings < 2)
                                            {
                                                string warningText = localWarnings == 0
                                                    ? "I'm watching you. That's your first warning."
                                                    : "Go ahead, make my day.";

                                                if (_dialogue is not null && _dialogue.Say(
                                                        world, watcher.Looker, warningText,
                                                        new SpeechOptions
                                                        {
                                                            Seconds = 3.5f,
                                                            Interrupting = true,
                                                            Logged = true,
                                                            Facing = targetId,
                                                            OnlyWhenFree = true
                                                        }) &&
                                                    _lastKnownPositions.TryMarkWarningIssued(localObserverId, targetLastingId))
                                                {
                                                    _log($"[SR][CivilianResponse][WARNING_{localWarnings + 1}] observer={localObserverId.Value} target={targetLastingId.Value} text={warningText}");
                                                }
                                            }
                                            else
                                            {
                                                bool isShopkeeper = TownGuardEligibility.IsShopkeeperJob(runningRow);
                                                string alarmText = isShopkeeper
                                                    ? "HELP! GUARDS! I'M BEING ROBBED!"
                                                    : "HELP! GUARDS! SOMEONE IS SNEAKING AROUND!";

                                                if (_dialogue is not null && _dialogue.Say(
                                                        world, watcher.Looker, alarmText,
                                                        new SpeechOptions
                                                        {
                                                            Seconds = 4.0f,
                                                            Interrupting = true,
                                                            Logged = true,
                                                            Facing = targetId,
                                                            OnlyWhenFree = true
                                                        }) &&
                                                    _lastKnownPositions.TryMarkAttackIssued(localObserverId, targetLastingId))
                                                {
                                                    AlertNearbyGuards(world, table.Next[observerSlot].Position);
                                                    _log($"[SR][CivilianResponse][ALARM] observer={localObserverId.Value} target={targetLastingId.Value} kind={(isShopkeeper ? "Shopkeeper" : "Civilian")} text={alarmText}");
                                                }
                                            }
                                        }
                                    }
                                    else if (!localSense.Seen)
                                    {
                                        _lastKnownPositions.TryMarkSightLost(localObserverId, targetLastingId);
                                    }
                                }
                            }
                        }

                        RestoreInvestigationSpeed(observer, EnsureLastingId(world, watcher.Looker, observer));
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
                    if (record.HasSenseEntry && record.Seen && _lastKnownPositions.ObserveVisual(
                            record.Observer, record.Target, record.SenseTick, record.SensePlace, seen: true))
                    {
                        _log($"[SR][Perception][LKP] observer={record.Observer.Value} target={record.Target.Value} seenTick={record.SenseTick} position=({record.SensePlace.X:F2},{record.SensePlace.Y:F2},{record.SensePlace.Z:F2})");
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
                    if (record.HasSenseEntry && record.Seen && waitingForWarning)
                    {
                        Vector3 playerPosition = table.Next[targetSlot].Position;
                        float distanceSquared = Vector3.DistanceSquared(observerPosition, playerPosition);
                        const float warningDistance = 4.0f;
                        if (distanceSquared > warningDistance * warningDistance)
                        {
                            long refreshInterval = Math.Max(1L, (long)Math.Ceiling(1.0 / Math.Max(0.001f, world.TickSeconds)));
                            var pair = (record.Observer, record.Target);
                            if (!_warningApproachOrderTicks.TryGetValue(pair, out long lastOrderTick) ||
                                world.Tick - lastOrderTick >= refreshInterval)
                            {
                                var approach = world.GiveOrder(
                                    watcher.Looker,
                                    TaskType.MoveCusOrdered,
                                    point: playerPosition);
                                if (approach.CanRun)
                                {
                                    _warningApproachOrderTicks[pair] = world.Tick;
                                    _log($"[SR][GuardResponse][APPROACH_FOR_WARNING] observer={record.Observer.Value} target={record.Target.Value} distance={Math.Sqrt(distanceSquared):F2} destination=({playerPosition.X:F2},{playerPosition.Y:F2},{playerPosition.Z:F2}) result={approach}");
                                }
                                else
                                {
                                    _log($"[SR][GuardResponse][APPROACH_BLOCKED] observer={record.Observer.Value} target={record.Target.Value} result={approach}");
                                }
                            }
                        }
                        else
                        {
                            _warningApproachOrderTicks.Remove((record.Observer, record.Target));
                        }
                    }

                    // Escalation is per guard/player pair: first sight warns, loss of sight arms
                    // the next step, and each genuine reacquisition advances exactly one step.
                    // Warnings are issued only once the guard has physically closed to warning distance.
                    if (record.HasSenseEntry && record.Seen && record.SpotMeterFull &&
                        Vector3.DistanceSquared(observerPosition, table.Next[targetSlot].Position) <= 16f &&
                        _lastKnownPositions.TryGetWarningCount(record.Observer, record.Target, out int warningCount) &&
                        warningCount < 3 &&
                        _lastKnownPositions.TryGet(record.Observer, record.Target, out var escalationState) &&
                        (warningCount == 0 || escalationState.SightLostAfterWarning))
                    {
                        if (warningCount < 2)
                        {
                            string warningText = warningCount == 0
                                ? "I'm watching you. That's your first warning."
                                : "Go ahead, make my day.";

                            if (_dialogue is not null && _dialogue.Say(
                                    world,
                                    watcher.Looker,
                                    warningText,
                                    new SpeechOptions
                                    {
                                        Seconds = 3.5f,
                                        Interrupting = true,
                                        Logged = true,
                                        Facing = targetId,
                                        OnlyWhenFree = true
                                    }) &&
                                _lastKnownPositions.TryMarkWarningIssued(record.Observer, record.Target))
                            {
                                _log($"[SR][GuardResponse][WARNING_{warningCount + 1}] observer={record.Observer.Value} target={record.Target.Value} text={warningText}");
                            }
                        }
                        else
                        {
                            // TaskType 61 is the native focused "Attack Unprovoked" order. Unlike
                            // the AI's generic MeleeAttack goal, it explicitly targets this player.
                            var attack = world.GiveOrder(
                                watcher.Looker,
                                TaskType.UnprovokedFocusedMeleeAttack,
                                targetId);
                            if (attack.CanRun && _lastKnownPositions.TryMarkAttackIssued(record.Observer, record.Target))
                            {
                                RestoreInvestigationSpeed(observer, record.Observer);

                                // Event 66 is the game's I_SEE_ENEMY_PLAYER dialogue event. Fire it on
                                // the next tick so the guard can use its own default dialogue package;
                                // no custom third-warning phrase is imposed.
                                world.Defer(new DialogueEvent(watcher.Looker, targetId, 66)
                                {
                                    Tick = world.Tick + 1
                                });
                                _log($"[SR][GuardResponse][ATTACK] observer={record.Observer.Value} target={record.Target.Value} task={TaskType.UnprovokedFocusedMeleeAttack} dialogueEvent=66 result={attack}");
                            }
                            else
                            {
                                _log($"[SR][GuardResponse][ATTACK_BLOCKED] observer={record.Observer.Value} target={record.Target.Value} result={attack}");
                            }
                        }
                    }
                    else if (record.HasSenseEntry && !record.Seen)
                    {
                        _lastKnownPositions.TryMarkSightLost(record.Observer, record.Target);
                    }

                    // Once visual contact is gone, send one standard move order to the last visual
                    // position. While the guard is still travelling, cap its walk at a brisk pursuit pace;
                    // the cap is removed as soon as it reaches the remembered area or regains sight.
                    if (record.Seen)
                    {
                        RestoreInvestigationSpeed(observer, record.Observer);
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
                            var order = world.GiveOrder(
                                watcher.Looker,
                                TaskType.MoveCusOrdered,
                                point: lastKnown.Position,
                                queued: true);
                            if (order.CanRun)
                            {
                                _lastKnownPositions.TryMarkInvestigationIssued(record.Observer, record.Target);
                                _log($"[SR][GuardResponse][INVESTIGATE] observer={record.Observer.Value} target={record.Target.Value} lastKnown=({lastKnown.Position.X:F2},{lastKnown.Position.Y:F2},{lastKnown.Position.Z:F2}) result={order}");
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

    private void AlertNearbyGuards(World world, Vector3 incidentPosition)
    {
        var table = world.Characters;
        float radiusSquared = 30f * 30f;

        for (int slot = 0; slot < table.HighWater; slot++)
        {
            var guard = table.Cold(slot);
            if (guard is null || guard.IsPlayer)
                continue;

            Vector3 guardPosition = table.Next[slot].Position;
            if (Vector3.DistanceSquared(guardPosition, incidentPosition) > radiusSquared)
                continue;

            int town = _population.TownAt(guardPosition);
            int townFaction = _population.FactionOfSite(town);
            if (!TownGuardEligibility.IsEligibleLocalGuard(
                    guard.Faction, guard.Running?.Row, guard.InCombat,
                    townFaction, _shinobiFaction, out _))
                continue;

            var guardId = table.IdOf(slot);
            // Queue the response behind an existing attack/work order instead of
            // replacing it. An unqueued move here can cancel a just-issued focused attack.
            var order = world.GiveOrder(guardId, TaskType.MoveCusOrdered, point: incidentPosition, queued: true);
            _log($"[SR][CivilianResponse][GUARD_ALERT] guard={guardId} incident=({incidentPosition.X:F2},{incidentPosition.Y:F2},{incidentPosition.Z:F2}) result={order}");
        }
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
