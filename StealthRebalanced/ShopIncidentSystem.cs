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
    private readonly HashSet<(long Tick, CharacterId Culprit, CharacterId Witness, CrimeCode Code)> _seenIncidents = new();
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

        var key = (crime.Tick, crime.Culprit, crime.Witness, crime.Code);
        if (!_seenIncidents.Add(key))
            return;

        _pendingAlarms.Enqueue(crime);
        while (_pendingAlarms.Count > MaxPendingAlarms)
            _pendingAlarms.Dequeue();

        // Bound deduplication state to the same short-lived incident window.
        if (_seenIncidents.Count > MaxPendingAlarms * 4)
            _seenIncidents.Clear();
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
            bool isShopkeeper = TownGuardEligibility.IsShopkeeperJob(witness.Running?.Row);
            if (isShopkeeper)
            {
                // A shopkeeper who witnesses theft must defend the shop, not merely enqueue a guard alert.
                if (!witness.InCombat)
                {
                    var attack = world.GiveOrder(
                        witnessId,
                        TaskType.UnprovokedFocusedMeleeAttack,
                        crime.Culprit,
                        queued: false);
                    _ = attack;
                }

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

            // The witness's position is the incident location. Never chase the culprit's current position.
            Vector3 incidentPosition = table.Next[witnessSlot].Position;
            float radiusSquared = AlarmGuardRadius * AlarmGuardRadius;

            for (int guardSlot = 0; guardSlot < table.HighWater; guardSlot++)
            {
                var guard = table.Cold(guardSlot);
                if (guard is null || guard.IsPlayer ||
                    !TownGuardEligibility.IsEligibleLocalGuard(guard.Running?.Row, guard.InCombat, out _))
                    continue;

                Vector3 guardPosition = table.Next[guardSlot].Position;
                if (Vector3.DistanceSquared(guardPosition, incidentPosition) > radiusSquared)
                    continue;

                var guardId = table.IdOf(guardSlot);
                // Preserve any current combat order; the response movement must not
                // replace a focused attack or other active player order.
                world.GiveOrder(guardId, TaskType.MoveCusOrdered, point: incidentPosition, queued: true);
            }
        }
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
        foreach (var crime in _pendingAlarms)
        {
            hasher.Add(crime.Tick);
            hasher.Add(crime.Culprit);
            hasher.Add(crime.Witness);
            hasher.Add((int)crime.Code);
        }
    }
}
