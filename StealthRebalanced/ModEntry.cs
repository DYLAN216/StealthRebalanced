using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Modding;

namespace StealthRebalanced;

/// <summary>
/// The mod entry named by "entry" in meitou.json. The data phase applies guarded FCS shop-profile overrides before world systems are built.
/// </summary>
public sealed class ModEntry : IMod, IModDataPhase
{
    public const string Id = "stealth.rebalanced";

    /// <summary>Applies static shop-template changes once merged game data is available.</summary>
    public void EditData(ModDataContext context) => ShopTradeDataPhase.Edit(context);

    public void Initialize(ModContext context)
    {
        ModText.Register(context);
        WhatsNewWindow.Add(context, context.AddSettings(new StealthRebalancedSettings()));
        context.Log(ModText.Get("Stealth Rebalanced is loaded."));
    }
}

/// <summary>Settings required by the standard What's New window.</summary>
public sealed class StealthRebalancedSettings
{
    [Setting("What's new seen at", VisibleWhen = nameof(HideSeenVersion))]
    public string SeenVersion { get; set; } = "";

    public bool HideSeenVersion => false;
}
