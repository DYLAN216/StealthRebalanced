using Meitou.Data.Gameplay.Ai;
using StealthRebalanced.Perception;

namespace StealthRebalanced;

/// <summary>
/// Guard and civilian roles are determined by their active AI job, never by faction ownership
/// or town lookup. Town/faction data is not a reliable global eligibility gate.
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

        if (!IsGuardJob(runningRow))
        {
            reason = runningRow is null ? "NoRunningJob" : "NotGuardJob";
            return false;
        }

        reason = "GuardJobRole";
        return true;
    }

    /// <summary>
    /// Meitou v0.59.2 task rows used by native guard jobs.
    /// </summary>
    internal static bool IsGuardJob(TaskType? row) => row is
        TaskType.StandAtGuardNodeHomebuilding or
        TaskType.Bodyguard or
        TaskType.StandAtBuildingGuardNode or
        TaskType.ManATurret or
        TaskType.StandAtGuardNodeHometownOutside or
        TaskType.ManTheGate or
        TaskType.ManATurretOnBuilding or
        TaskType.ManATurretPlayerJob or
        TaskType.StandAtGuardNodeHomebuildingIndoorsOnly or
        TaskType.Patrol or
        TaskType.PatrolTown;

    internal static bool IsActiveResponseContinuation(
        TaskType? runningRow,
        bool hasResponseRecord,
        LastKnownPositionRecord response,
        long currentTick,
        long maxAgeTicks) =>
        runningRow == TaskType.MoveCusOrdered &&
        hasResponseRecord &&
        response.WarningCount <= 3 &&
        !response.AttackIssued &&
        ((currentTick >= response.SeenTick &&
          currentTick - response.SeenTick <= maxAgeTicks) ||
         (response.InvestigationIssued &&
          response.SearchStartedTick >= 0 &&
          currentTick <= response.SearchDeadlineTick));

    /// <summary>
    /// Positive allow-list for civilian witnesses. Unknown jobs do not become civilians implicitly.
    /// </summary>
    internal static bool IsLocalCivilianJob(TaskType? row) => row is
        TaskType.StayInHome or
        TaskType.WanderTown or
        TaskType.Shopping or
        TaskType.RelaxInTownPackage;

    internal static bool IsShopkeeperJob(TaskType? row) =>
        row == TaskType.StandAtShopkeeperNode;
}
