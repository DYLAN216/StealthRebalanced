using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Trading;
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

    public void CrimeNoted(World world, in CrimeEvent crime) => _journal.RecordCrime(crime);

    public void GoodsTaken(World world, in GoodsTaken take) => _journal.RecordGoodsTaken(take);

    public void Traded(World world, in TradeSale sale) => _journal.RecordTrade(sale);

    /// <summary>Assign lasting IDs outside observer callbacks, where LastingIds.GetOrGive is allowed.</summary>
    public void Schedule(World world) => _journal.ResolveLastingIds(world);

    public void Write(Stream stream) => _journal.Write(stream);

    public void Read(Stream stream) => _journal.Read(stream);

    public void Hash(ref StateHasher hasher) => _journal.Hash(ref hasher);
}
