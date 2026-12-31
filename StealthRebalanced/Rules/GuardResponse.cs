namespace StealthRebalanced.Rules;

/// <summary>
/// The response chosen by a guard/authority. It is independent from detection and crime attribution.
/// This is a design type only; it is not connected to Meitou simulation.
/// </summary>
public enum GuardResponse
{
    None,
    Warning,
    CallingForReinforcements,
    Aggression
}
