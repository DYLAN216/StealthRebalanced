using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Population;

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
        var settings = new StealthRebalancedSettings();
        var settingsGroup = context.AddSettings(settings);
        context.AddSystem("ShopIncidents", build => new ShopIncidentSystem(settings, build.Find<PopulationSystem>()!.Data), SystemAnchor.AfterPart(StandardParts.Trade));
        context.AddSystem("GuardPerception", build => new GuardPerceptionSystem(build.Find<AggroSystem>(), build.Find<DialogueSystem>(), build.Find<PopulationSystem>()!.Data, message => context.Log(message)), SystemAnchor.End);
        ModText.Register(context);
        WhatsNewWindow.Add(context, settingsGroup);
        context.Log(ModText.Get("Stealth Rebalanced is loaded."));
    }
}

/// <summary>Settings required by the standard What's New window.</summary>
public sealed class StealthRebalancedSettings
{
    [Setting("What's new seen at", VisibleWhen = nameof(HideSeenVersion))]
    public string SeenVersion { get; set; } = "";

    public bool HideSeenVersion => false;

    [Setting("Exempt alarm faction IDs (comma-separated)")] 
    public string ExemptAlarmFactionIds { get; set; } = ""; 

}
