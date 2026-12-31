using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Trading;
using Meitou.Simulation.Dialogue;
using Meitou.Data.Gameplay.Ai;
using System.Numerics;
using StealthRebalanced.Incidents;

namespace StealthRebalanced;

/// <summary>
/// Observes native crime, goods-taken and trade notifications. Stable character IDs are assigned later in the serial Schedule phase;
/// observer callbacks only append their own event facts and never mutate game state.
/// </summary>
internal sealed class ShopIncidentSystem :
    ICrimeObserver,
    IGoodsTakenObserver,
    ITradeObserver,
    IModSaveData,
    IStateHashed
{
    private readonly ShopIncidentJournal _journal = new();
    private readonly StealthRebalancedSettings _settings;
    private readonly DialogueSystem? _dialogue;
    private readonly Queue<CrimeEvent> _pendingAlarms = new();
    // A theft may be reported on adjacent simulation ticks. Deduplicate by actors and crime
    // within a short incident window instead of treating every tick as a new shop incident.
    private readonly Dictionary<(CharacterId Culprit, CharacterId Witness, CrimeCode Code), long> _recentIncidents = new();
    private const long IncidentDeduplicationTicks = 120;
    private const float AlarmGuardRadius = 30f;
    private const int MaxPendingAlarms = 64;

    public ShopIncidentSystem(StealthRebalancedSettings settings, DialogueSystem? dialogue)
    {
        _settings = settings;
        _dialogue = dialogue;
    }

    public void CrimeNoted(World world, in CrimeEvent crime)
    {
        _journal.RecordCrime(crime);
        if (crime.Code is not (CrimeCode.Theft or CrimeCode.Looting) || crime.Witness.IsNone)
            return;

        var key = (crime.Culprit, crime.Witness, crime.Code);
        if (_recentIncidents.TryGetValue(key, out long previousTick) &&
            crime.Tick >= previousTick &&
            crime.Tick - previousTick <= IncidentDeduplicationTicks)
            return;

        _recentIncidents[key] = crime.Tick;
        _pendingAlarms.Enqueue(crime);
        while (_pendingAlarms.Count > MaxPendingAlarms)
            _pendingAlarms.Dequeue();

        // Keep deduplication memory bounded and discard entries outside the incident window.
        if (_recentIncidents.Count > MaxPendingAlarms * 4)
        {
            foreach (var stale in _recentIncidents
                         .Where(pair => crime.Tick < pair.Value ||
                                        crime.Tick - pair.Value > IncidentDeduplicationTicks)
                         .Select(pair => pair.Key)
                         .ToArray())
                _recentIncidents.Remove(stale);
        }
    }

    public void GoodsTaken(World world, in GoodsTaken take) => _journal.RecordGoodsTaken(take);

    public void Traded(World world, in TradeSale sale) => _journal.RecordTrade(sale);

    /// <summary>Assign lasting IDs outside observer callbacks, where LastingIds.GetOrGive is allowed.</summary>
    public void Schedule(World world)
    {
        _journal.ResolveLastingIds(world);
        ProcessWitnessAlarms(world);
    }

    private void ProcessWitnessAlarms(World world)
    {
        while (_pendingAlarms.Count > 0)
        {
            var crime = _pendingAlarms.Dequeue();
            if (!world.Characters.TryResolveNext(crime.Witness, out int witnessSlot))
                continue;

            var table = world.Characters;
            var witness = table.Cold(witnessSlot);
            if (witness is null || witness.IsPlayer || IsExemptFaction(witness.Faction))
                continue;

            var witnessId = table.IdOf(witnessSlot);
            Vector3 incidentPosition = table.Next[witnessSlot].Position;
            bool isShopkeeper = TownGuardEligibility.IsShopkeeperJob(witness.Running?.Row);

            if (isShopkeeper)
                ProcessShopkeeperWitness(world, witnessId, crime);

            AlertNearbyGuards(world, witnessId, incidentPosition, crime.Culprit);
        }
    }

    private void ProcessShopkeeperWitness(World world, CharacterId witnessId, in CrimeEvent crime)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(witnessId, out int witnessSlot))
            return;

        var witness = table.Cold(witnessSlot);
        if (witness is null || witness.InCombat)
            return;

        var order = world.GiveOrder(
            witnessId,
            TaskType.UnprovokedFocusedMeleeAttack,
            crime.Culprit,
            queued: false);

        _log($"[SR][ShopIncident][SHOPKEEPER_RESPONSE] witness={witnessId} culprit={crime.Culprit} tick={crime.Tick} canRun={order.CanRun} verdict={order.Verdict} reason={order.Why ?? "none"}");

        _dialogue?.Say(
            world,
            witnessId,
            "Guards! Thief!",
            new SpeechOptions
            {
                Seconds = 3.5f,
                Interrupting = true,
                Logged = true,
                Facing = crime.Culprit,
                OnlyWhenFree = false
            });
    }

    private void AlertNearbyGuards(
        World world,
        CharacterId witnessId,
        Vector3 incidentPosition,
        CharacterId culprit)
    {
        var table = world.Characters;
        float radiusSquared = AlarmGuardRadius * AlarmGuardRadius;
        int scanned = 0;
        int eligible = 0;
        int dispatched = 0;
        int rejectedCombat = 0;
        int rejectedRole = 0;

        for (int guardSlot = 0; guardSlot < table.HighWater; guardSlot++)
        {
            var guard = table.Cold(guardSlot);
            if (guard is null || guard.IsPlayer)
                continue;

            scanned++;
            if (guard.InCombat)
            {
                rejectedCombat++;
                continue;
            }

            if (!TownGuardEligibility.IsEligibleLocalGuard(guard.Running?.Row, guard.InCombat, out _))
            {
                rejectedRole++;
                continue;
            }

            Vector3 guardPosition = table.Next[guardSlot].Position;
            if (Vector3.DistanceSquared(guardPosition, incidentPosition) > radiusSquared)
                continue;

            eligible++;
            var guardId = table.IdOf(guardSlot);
            var order = world.GiveOrder(
                guardId,
                TaskType.MoveCusOrdered,
                point: incidentPosition,
                queued: true);

            if (order.CanRun)
                dispatched++;

            _log($"[SR][ShopIncident][GUARD_RESPONSE] witness={witnessId} guard={guardId} culprit={culprit} canRun={order.CanRun} verdict={order.Verdict} queued=true");
        }

        _log($"[SR][ShopIncident][GUARD_SCAN] witness={witnessId} culprit={culprit} radius={AlarmGuardRadius:F1} scanned={scanned} eligible={eligible} dispatched={dispatched} rejectedCombat={rejectedCombat} rejectedRole={rejectedRole}");
    }

    private bool IsExemptFaction(int faction)
    {
        if (faction < 0 || string.IsNullOrWhiteSpace(_settings.ExemptAlarmFactionIds))
            return false;

        foreach (var token in _settings.ExemptAlarmFactionIds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(token, out int exempt) && exempt == faction)
                return true;

        return false;
    }

    public void Write(Stream stream) => _journal.Write(stream);

    public void Read(Stream stream) => _journal.Read(stream);

    public void Hash(ref StateHasher hasher)
    {
        _journal.Hash(ref hasher);
        hasher.Add(_pendingAlarms.Count);
        hasher.Add(_recentIncidents.Count);
        foreach (var incident in _recentIncidents)
        {
            hasher.Add(incident.Key.Culprit);
            hasher.Add(incident.Key.Witness);
            hasher.Add((int)incident.Key.Code);
            hasher.Add(incident.Value);
        }
        foreach (var crime in _pendingAlarms)
        {
            hasher.Add(crime.Tick);
            hasher.Add(crime.Culprit);
            hasher.Add(crime.Witness);
            hasher.Add((int)crime.Code);
        }
    }
}
