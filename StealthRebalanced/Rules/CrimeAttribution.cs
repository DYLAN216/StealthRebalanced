namespace StealthRebalanced.Rules;

/// <summary>
/// What is known about a criminal event. This is independent from detecting an intruder and from guard aggression.
/// This is a design type only; it is not connected to Meitou simulation.
/// </summary>
public enum CrimeAttribution
{
    NoCrimeKnown,
    WitnessedButUnattributed,
    AttributedToPlayer
}
