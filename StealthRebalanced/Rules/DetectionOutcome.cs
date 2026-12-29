namespace StealthRebalanced.Rules;

/// <summary>Proposed conceptual states for future detection logic; not connected to Meitou simulation.</summary>
public enum DetectionOutcome
{
    Unaware,
    Suspicious,
    Investigating,
    IdentifiedIntruder,
    ConfirmedCrime
}
