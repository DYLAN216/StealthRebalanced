using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Modding;

namespace StealthRebalanced;

/// <summary>
/// The mod entry named by "entry" in meitou.json. It currently registers localization and the standard What's New settings only.
/// </summary>
public sealed class ModEntry : IMod
{
    /// <summary>The stable ID declared in meitou.json.</summary>
    public const string Id = "stealth.rebalanced";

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
