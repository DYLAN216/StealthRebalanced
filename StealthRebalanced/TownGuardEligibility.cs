using Meitou.Data.Gameplay.Ai;

namespace StealthRebalanced;

/// <summary>
/// Shared policy for identifying local guards from their active AI job row.
/// CharacterCold.Guarding only identifies the Bodyguard row; town, gate and turret guards use other rows.
/// </summary>
internal static class TownGuardEligibility
{
    public static bool IsEligibleLocalGuard(
        int characterFaction,
        TaskType? runningRow,
        bool inCombat,
        int townFaction,
        int shinobiFaction,
        out string reason)
    {
        if (inCombat)
        {
            reason = "InCombat";
            return false;
        }

        if (characterFaction < 0)
        {
            reason = "InvalidCharacterFaction";
            return false;
        }

        if (characterFaction == shinobiFaction)
        {
            reason = "ShinobiFaction";
            return false;
        }

        if (townFaction < 0)
        {
            reason = "TownFactionUnknown";
            return false;
        }

        if (characterFaction != townFaction)
        {
            reason = "FactionMismatch";
            return false;
        }

        if (!IsGuardJob(runningRow))
        {
            reason = runningRow is null ? "NoRunningJob" : "NotGuardJob";
            return false;
        }

        reason = "LocalGuardFactionMatch";
        return true;
    }

    /// <summary>
    /// Meitou v0.57.0 TaskType rows used by native guard jobs.
    /// Includes static/town/indoor/gate/body guards and turret guard jobs.
    /// </summary>
    internal static bool IsGuardJob(TaskType? row) => row is
        TaskType.StandAtGuardNodeHomebuilding or                 // 38: Static guard
        TaskType.Bodyguard or                                    // 45: Bodyguard
        TaskType.StandAtBuildingGuardNode or                     // 49: Building guard node
        TaskType.ManATurret or                                   // 149: Turret guard
        TaskType.StandAtGuardNodeHometownOutside or              // 157: Static town guard
        TaskType.ManTheGate or                                   // 180: Gate guard
        TaskType.ManATurretOnBuilding or                         // 222: Turret home guard
        TaskType.ManATurretPlayerJob or                          // 234: Turret guard player job
        TaskType.StandAtGuardNodeHomebuildingIndoorsOnly;        // 268: Static guard indoors
}
