using Meitou.Data.Fcs;
using Meitou.Modding;

namespace StealthRebalanced;

/// <summary>
/// Small, data-only shop profile adjustments inspired by the supplied Realistic Trading snapshot.
/// Meitou's native stolen-item marks, fence rolls and Trader rules remain authoritative.
/// </summary>
internal static class ShopTradeDataPhase
{
    private readonly record struct Profile(
        string StringId,
        string Label,
        float? RefreshHours = null,
        int? FillTotalAmount = null,
        int? BuildingVendorMoney = null,
        bool? BuysStolen = null);

    // Exact StringIds read from the uploaded FCS archives. Targets are optional and never create new dependencies.
    private static readonly Profile[] Profiles =
    [
        new("14494-rebirth.mod", "Thief Group", RefreshHours: 72f, FillTotalAmount: 6, BuildingVendorMoney: 30_000),
        new("51709-rebirth.mod", "Thieves Guild", RefreshHours: 100f, BuildingVendorMoney: 20_000),
        new("51794-rebirth.mod", "Thieves Guild smuggler", RefreshHours: 72f, BuildingVendorMoney: 30_000),
        new("51814-rebirth.mod", "Thieves Guild human", RefreshHours: 100f, BuildingVendorMoney: 50_000),
        new("44856-rebirth.mod", "Adventurer Waystation Bar", RefreshHours: 72f, BuildingVendorMoney: 1_000, BuysStolen: false),
        new("95581-__Mourn.mod", "Adventurer Lagoon Bar (optional)", BuildingVendorMoney: 1_000, BuysStolen: false)
    ];

    /// <summary>
    /// Applies only when the exact record is loaded, has the expected FCS type, is a trader, and has vendor lists.
    /// </summary>
    public static void Edit(ModDataContext context)
    {
        int matched = 0;
        int changed = 0;

        foreach (var profile in Profiles)
        {
            var record = context.Data.Find(profile.StringId);
            if (record is null)
            {
                context.Log($"Shop profile skipped: {profile.Label} ({profile.StringId}) is not loaded.");
                continue;
            }

            if (record.Type != FcsRecordType.SquadTemplate)
            {
                context.LogError($"Shop profile skipped: {profile.StringId} is {record.Type}, expected {FcsRecordType.SquadTemplate}.");
                continue;
            }

            if (!record.GetBool("is trader") || record.ReferenceCount("vendors") == 0)
            {
                context.Log($"Shop profile skipped: {profile.Label} ({profile.StringId}) is not a trader template with vendor lists.");
                continue;
            }

            matched++;
            bool isBuildingShop = record.ReferenceCount("building") > 0;
            bool needsChange =
                (profile.RefreshHours is float refresh && record.GetFloat("vendors refresh time", 24f) != refresh) ||
                (profile.FillTotalAmount is int fill && record.GetInt("vendors fill total amount", 15) != fill) ||
                (profile.BuildingVendorMoney is int money && isBuildingShop && record.GetInt("vendor money") != money) ||
                (profile.BuysStolen is bool buysStolen && record.GetBool("buys stolen") != buysStolen);

            if (!needsChange)
            {
                context.Log(Describe(profile, record, isBuildingShop, "already matches profile"));
                continue;
            }

            // Edit only after all guard checks. ModDataContext.Data itself is read-only.
            var edit = context.Edit(profile.StringId);
            if (profile.RefreshHours is float newRefresh)
                edit.Floats["vendors refresh time"] = newRefresh;
            if (profile.FillTotalAmount is int newFill)
                edit.Ints["vendors fill total amount"] = newFill;
            if (profile.BuildingVendorMoney is int newMoney && isBuildingShop)
                edit.Ints["vendor money"] = newMoney;
            if (profile.BuysStolen is bool newBuysStolen)
                edit.Bools["buys stolen"] = newBuysStolen;

            changed++;
            context.Log(Describe(profile, record, isBuildingShop, "override queued"));
        }

        context.Log($"Shop data phase finished: {matched} compatible trader templates matched; {changed} received overrides.");
    }

    private static string Describe(Profile profile, Meitou.Data.GameRecord record, bool isBuildingShop, string outcome)
    {
        string purse = profile.BuildingVendorMoney is null
            ? "vendor money unchanged"
            : isBuildingShop
                ? $"building purse target={profile.BuildingVendorMoney.Value}"
                : "vendor money not applied (squad-shop purse is derived from stock)";

        return $"Shop profile {profile.Label} ({profile.StringId}): {outcome}; "
            + $"buys stolen currently={record.GetBool("buys stolen")}; "
            + $"buys illegal currently={record.GetBool("buys illegal")}; {purse}.";
    }
}
