using System.Text;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Trading;

namespace StealthRebalanced.Incidents;

/// <summary>The native event stream being recorded by the shop-infiltration vertical slice.</summary>
public enum ShopIncidentKind : byte
{
    Crime,
    GoodsTaken,
    TradeSale
}

/// <summary>
/// A bounded snapshot of native event facts. CharacterId values are transient; lasting IDs are filled in by the system's next serial Schedule phase.
/// </summary>
public readonly record struct ShopIncidentRecord(
    long Tick,
    ShopIncidentKind Kind,
    CharacterId Actor,
    CharacterId Witness,
    CharacterId Other,
    int Faction,
    int OtherFaction,
    int ActorSquad,
    int OtherSquad,
    int ActionCode,
    int Stage,
    int ExtraCode,
    int Amount,
    int Units,
    long Price,
    bool Caught,
    bool Delivered,
    bool Buyback,
    string Record,
    string Site,
    string Detail,
    LastingId ActorLastingId = default,
    LastingId WitnessLastingId = default,
    LastingId OtherLastingId = default,
    bool ActorIdentityPending = false,
    bool WitnessIdentityPending = false,
    bool OtherIdentityPending = false);

/// <summary>
/// Keeps only the latest native crime, goods-taken and trade notifications for the integrated shop-infiltration flow.
/// The game remains authoritative for crimes, item provenance and fencing decisions.
/// </summary>
public sealed class ShopIncidentJournal
{
    public const int Capacity = 256;

    private const int SaveMagic = 0x5352494E; // "SRIN"
    private const int SaveVersion = 1;
    private const int MaxTextLength = 1024;

    private readonly List<ShopIncidentRecord> _records = new(Capacity);

    public int Count => _records.Count;

    public ShopIncidentRecord this[int index] => _records[index];

    public void Append(ShopIncidentRecord record)
    {
        if (_records.Count == Capacity)
            _records.RemoveAt(0);

        _records.Add(record with
        {
            Record = Limit(record.Record),
            Site = Limit(record.Site),
            Detail = Limit(record.Detail),
            ActorIdentityPending = !record.Actor.IsNone && record.ActorLastingId.IsNone,
            WitnessIdentityPending = !record.Witness.IsNone && record.WitnessLastingId.IsNone,
            OtherIdentityPending = !record.Other.IsNone && record.OtherLastingId.IsNone
        });
    }

    /// <summary>
    /// Gives stable IDs to referenced characters in a serial system phase, never from inside an observer callback.
    /// </summary>
    public void ResolveLastingIds(World world)
    {
        for (int i = 0; i < _records.Count; i++)
        {
            var record = _records[i];
            if (!record.ActorIdentityPending && !record.WitnessIdentityPending && !record.OtherIdentityPending)
                continue;

            _records[i] = record with
            {
                ActorLastingId = record.ActorIdentityPending ? world.LastingIds.GetOrGive(record.Actor) : record.ActorLastingId,
                WitnessLastingId = record.WitnessIdentityPending ? world.LastingIds.GetOrGive(record.Witness) : record.WitnessLastingId,
                OtherLastingId = record.OtherIdentityPending ? world.LastingIds.GetOrGive(record.Other) : record.OtherLastingId,
                ActorIdentityPending = false,
                WitnessIdentityPending = false,
                OtherIdentityPending = false
            };
        }
    }

    public void RecordCrime(in CrimeEvent crime) => Append(new ShopIncidentRecord(
        Tick: crime.Tick,
        Kind: ShopIncidentKind.Crime,
        Actor: crime.Culprit,
        Witness: crime.Witness,
        Other: crime.Victim,
        Faction: crime.Faction,
        OtherFaction: crime.VictimFaction,
        ActorSquad: -1,
        OtherSquad: -1,
        ActionCode: (int)crime.Code,
        Stage: (int)crime.Kind,
        ExtraCode: (int)crime.EndReason,
        Amount: crime.Amount,
        Units: 0,
        Price: 0,
        Caught: false,
        Delivered: false,
        Buyback: false,
        Record: "",
        Site: "",
        Detail: crime.VictimHolder ?? ""));

    public void RecordGoodsTaken(in GoodsTaken take) => Append(new ShopIncidentRecord(
        Tick: take.Tick,
        Kind: ShopIncidentKind.GoodsTaken,
        Actor: take.Taker,
        Witness: CharacterId.None,
        Other: take.Owner,
        Faction: take.OwnerFaction,
        OtherFaction: -1,
        ActorSquad: -1,
        OtherSquad: -1,
        ActionCode: 0,
        Stage: 0,
        ExtraCode: 0,
        Amount: 0,
        Units: take.Units,
        Price: 0,
        Caught: take.Caught,
        Delivered: false,
        Buyback: false,
        Record: take.Record,
        Site: take.Site,
        Detail: ""));

    public void RecordTrade(in TradeSale sale) => Append(new ShopIncidentRecord(
        Tick: sale.Tick,
        Kind: ShopIncidentKind.TradeSale,
        Actor: sale.Seller.Character,
        Witness: CharacterId.None,
        Other: sale.Buyer.Character,
        Faction: sale.Seller.Faction,
        OtherFaction: sale.Buyer.Faction,
        ActorSquad: sale.Seller.Squad,
        OtherSquad: sale.Buyer.Squad,
        ActionCode: 0,
        Stage: (int)sale.Kind,
        ExtraCode: 0,
        Amount: 0,
        Units: sale.Units,
        Price: sale.Price,
        Caught: false,
        Delivered: sale.Delivered,
        Buyback: sale.Buyback,
        Record: sale.Record,
        Site: sale.Site,
        Detail: ""));

    public void Write(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(SaveMagic);
        writer.Write(SaveVersion);
        writer.Write(_records.Count);

        foreach (var record in _records)
            WriteRecord(writer, record);
    }

    public void Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        int magic = reader.ReadInt32();
        if (magic != SaveMagic)
            throw new InvalidDataException("Stealth Rebalanced incident data has an invalid header.");

        int version = reader.ReadInt32();
        if (version != SaveVersion)
            throw new InvalidDataException($"Stealth Rebalanced incident data format {version} is not supported.");

        int count = reader.ReadInt32();
        if (count is < 0 or > Capacity)
            throw new InvalidDataException($"Stealth Rebalanced incident count {count} is outside the supported range.");

        _records.Clear();
        for (int i = 0; i < count; i++)
            _records.Add(ReadRecord(reader));
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_records.Count);

        foreach (var record in _records)
        {
            AddLong(ref hasher, record.Tick);
            hasher.Add((int)record.Kind);
            hasher.Add(record.ActorLastingId.Value);
            hasher.Add(record.WitnessLastingId.Value);
            hasher.Add(record.OtherLastingId.Value);
            hasher.Add(record.Faction);
            hasher.Add(record.OtherFaction);
            hasher.Add(record.ActorSquad);
            hasher.Add(record.OtherSquad);
            hasher.Add(record.ActionCode);
            hasher.Add(record.Stage);
            hasher.Add(record.ExtraCode);
            hasher.Add(record.Amount);
            hasher.Add(record.Units);
            AddLong(ref hasher, record.Price);
            hasher.Add(record.Caught);
            hasher.Add(record.Delivered);
            hasher.Add(record.Buyback);
            hasher.Add(Rng.StableHash(record.Record));
            hasher.Add(Rng.StableHash(record.Site));
            hasher.Add(Rng.StableHash(record.Detail));
        }
    }

    private static void WriteRecord(BinaryWriter writer, ShopIncidentRecord record)
    {
        writer.Write(record.Tick);
        writer.Write((byte)record.Kind);
        writer.Write(record.ActorLastingId.Value);
        writer.Write(record.WitnessLastingId.Value);
        writer.Write(record.OtherLastingId.Value);
        writer.Write(record.Faction);
        writer.Write(record.OtherFaction);
        writer.Write(record.ActorSquad);
        writer.Write(record.OtherSquad);
        writer.Write(record.ActionCode);
        writer.Write(record.Stage);
        writer.Write(record.ExtraCode);
        writer.Write(record.Amount);
        writer.Write(record.Units);
        writer.Write(record.Price);
        writer.Write(record.Caught);
        writer.Write(record.Delivered);
        writer.Write(record.Buyback);
        writer.Write(record.Record);
        writer.Write(record.Site);
        writer.Write(record.Detail);
    }

    private static ShopIncidentRecord ReadRecord(BinaryReader reader)
    {
        long tick = reader.ReadInt64();
        var kind = (ShopIncidentKind)reader.ReadByte();
        if (!Enum.IsDefined(kind))
            throw new InvalidDataException($"Stealth Rebalanced incident kind {(byte)kind} is invalid.");

        var actorLasting = new LastingId(reader.ReadUInt64());
        var witnessLasting = new LastingId(reader.ReadUInt64());
        var otherLasting = new LastingId(reader.ReadUInt64());
        int faction = reader.ReadInt32();
        int otherFaction = reader.ReadInt32();
        int actorSquad = reader.ReadInt32();
        int otherSquad = reader.ReadInt32();
        int actionCode = reader.ReadInt32();
        int stage = reader.ReadInt32();
        int extraCode = reader.ReadInt32();
        int amount = reader.ReadInt32();
        int units = reader.ReadInt32();
        long price = reader.ReadInt64();
        bool caught = reader.ReadBoolean();
        bool delivered = reader.ReadBoolean();
        bool buyback = reader.ReadBoolean();
        string record = ReadText(reader);
        string site = ReadText(reader);
        string detail = ReadText(reader);

        // CharacterId is world-local and must never be treated as a reference after a load.
        return new ShopIncidentRecord(
            tick, kind, CharacterId.None, CharacterId.None, CharacterId.None,
            faction, otherFaction, actorSquad, otherSquad, actionCode, stage, extraCode,
            amount, units, price, caught, delivered, buyback, record, site, detail,
            actorLasting, witnessLasting, otherLasting);
    }

    private static string ReadText(BinaryReader reader)
    {
        string value = reader.ReadString();
        if (value.Length > MaxTextLength)
            throw new InvalidDataException($"Stealth Rebalanced incident text exceeds {MaxTextLength} characters.");
        return value;
    }

    private static string Limit(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.Length <= MaxTextLength ? value : value[..MaxTextLength];
    }

    private static void AddLong(ref StateHasher hasher, long value)
    {
        hasher.Add((int)value);
        hasher.Add((int)(value >> 32));
    }
}
