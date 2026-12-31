namespace StealthRebalanced;

/// <summary>
/// Pure policy shared by the shop-alarm and perception systems.
/// </summary>
internal static class TownGuardEligibility
{
    public static bool IsEligibleLocalGuard(
        int characterFaction,
        bool guarding,
        bool inCombat,
        int townFaction,
        int shinobiFaction)
    {
        return guarding &&
               !inCombat &&
               characterFaction >= 0 &&
               townFaction >= 0 &&
               characterFaction != shinobiFaction &&
               characterFaction == townFaction;
    }
}
