using Meitou.Data.Gameplay.Ai;
using StealthRebalanced.Perception;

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
        TaskType.StandAtGuardNodeHomebuildingIndoorsOnly or    // 268: Static guard indoors
        TaskType.Patrol or                                      // 22: Patrolling
        TaskType.PatrolTown;                                    // 36: Patrolling town

    /// <summary>
    /// A MoveCusOrdered row may continue a response only for a recently seen pair that was
    /// already recorded by the guard-perception system. It never establishes guard eligibility
    /// on its own.
    /// </summary>
    internal static bool IsActiveResponseContinuation(
        TaskType? runningRow,
        bool hasResponseRecord,
        LastKnownPositionRecord response,
        long currentTick,
        long maxAgeTicks) =>
        runningRow == TaskType.MoveCusOrdered &&
        hasResponseRecord &&
        currentTick >= response.SeenTick &&
        maxAgeTicks >= 0 &&
        currentTick - response.SeenTick <= maxAgeTicks &&
        response.WarningCount < 3 &&
        !response.AttackIssued;

    /// <summary>
    /// Positive allow-list for local civilian witnesses. Unknown jobs deliberately do not
    /// receive civilian speech: a missing guard classification must never imply "civilian".
    /// </summary>
    internal static bool IsLocalCivilianJob(TaskType? row) => row is
        TaskType.StayInHome or
        TaskType.WanderTown or
        TaskType.Shopping or
        TaskType.RelaxInTownPackage;

    internal static bool IsShopkeeperJob(TaskType? row) =>
        row == TaskType.StandAtShopkeeperNode;
}
