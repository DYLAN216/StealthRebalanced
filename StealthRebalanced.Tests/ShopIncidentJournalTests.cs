using System.IO;
using Meitou.Simulation;
using StealthRebalanced.Incidents;

namespace StealthRebalanced.Tests;

public sealed class ShopIncidentJournalTests
{
    [Fact]
    public void SaveData_RoundTripsNativeIncidentFactsAndLastingIds()
    {
        var expected = new ShopIncidentRecord(
            Tick: 1234,
            Kind: ShopIncidentKind.TradeSale,
            Actor: CharacterId.None,
            Witness: CharacterId.None,
            Other: CharacterId.None,
            Faction: 5,
            OtherFaction: 9,
            ActorSquad: 12,
            OtherSquad: 14,
            ActionCode: 0,
            Stage: 2,
            ExtraCode: 0,
            Amount: 0,
            Units: 4,
            Price: 875,
            Caught: false,
            Delivered: true,
            Buyback: false,
            Record: "meitou.sword",
            Site: "shop.counter",
            Detail: "",
            ActorLastingId: new LastingId(0x123400000001),
            WitnessLastingId: LastingId.None,
            OtherLastingId: new LastingId(0x123400000002));

        var source = new ShopIncidentJournal();
        source.Append(expected);

        using var stream = new MemoryStream();
        source.Write(stream);
        stream.Position = 0;

        var restored = new ShopIncidentJournal();
        restored.Read(stream);

        Assert.Equal(1, restored.Count);
        Assert.Equal(expected, restored[0]);
    }

    [Fact]
    public void Journal_KeepsOnlyTheNewestCapacityRecords()
    {
        var journal = new ShopIncidentJournal();

        for (int i = 0; i < ShopIncidentJournal.Capacity + 10; i++)
        {
            journal.Append(new ShopIncidentRecord(
                Tick: i,
                Kind: ShopIncidentKind.GoodsTaken,
                Actor: new CharacterId(1, 1),
                Witness: CharacterId.None,
                Other: CharacterId.None,
                Faction: 2,
                OtherFaction: -1,
                ActorSquad: -1,
                OtherSquad: -1,
                ActionCode: 0,
                Stage: 0,
                ExtraCode: 0,
                Amount: 0,
                Units: 1,
                Price: 0,
                Caught: false,
                Delivered: false,
                Buyback: false,
                Record: "meitou.food",
                Site: "shop.storage",
                Detail: ""));
        }

        Assert.Equal(ShopIncidentJournal.Capacity, journal.Count);
        Assert.Equal(10, journal[0].Tick);
        Assert.Equal(ShopIncidentJournal.Capacity + 9, journal[^1].Tick);
    }

    [Fact]
    public void Read_RejectsAnUnsupportedSaveFormat()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(0x5352494E);
            writer.Write(99);
            writer.Write(0);
        }
        stream.Position = 0;

        Assert.Throws<InvalidDataException>(() => new ShopIncidentJournal().Read(stream));
    }
}
