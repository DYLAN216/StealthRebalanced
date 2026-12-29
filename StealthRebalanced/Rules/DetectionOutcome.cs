namespace StealthRebalanced.Rules;

/// <summary>
/// Detection of an intruder by an observer. Crime attribution and the guard's response are separate concepts.
/// This is a design type only; it is not connected to Meitou simulation.
/// </summary>
public enum DetectionOutcome
{
    Unaware,
    Suspicious,
    Investigating,
    IdentifiedIntruder
}
