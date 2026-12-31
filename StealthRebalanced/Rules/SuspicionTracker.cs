using System;

namespace StealthRebalanced.Rules;

public readonly record struct SuspicionState(float Score, DetectionOutcome Outcome)
{
    public static SuspicionState Unaware => new(0f, DetectionOutcome.Unaware);
}

/// <summary>Pure domain tracker; not connected to Meitou perception or guard AI.</summary>
public static class SuspicionTracker
{
    // Provisional thresholds; balance them only after real perception signals are verified.
    public const float SuspiciousEnter = 0.20f;
    public const float InvestigatingEnter = 0.55f;
    public const float IdentifiedEnter = 0.85f;
    private const float SuspiciousExit = 0.15f;
    private const float InvestigatingExit = 0.45f;
    private const float IdentifiedExit = 0.72f;

    public static SuspicionState Advance(in SuspicionState current, float targetScore, float elapsedSeconds, float risePerSecond, float fallPerSecond)
    {
        SuspicionModel.RequireFinite(current.Score, nameof(current));
        SuspicionModel.RequireFinite(targetScore, nameof(targetScore));
        SuspicionModel.RequireFinite(elapsedSeconds, nameof(elapsedSeconds));
        SuspicionModel.RequireFinite(risePerSecond, nameof(risePerSecond));
        SuspicionModel.RequireFinite(fallPerSecond, nameof(fallPerSecond));
        if (elapsedSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        if (risePerSecond < 0f) throw new ArgumentOutOfRangeException(nameof(risePerSecond));
        if (fallPerSecond < 0f) throw new ArgumentOutOfRangeException(nameof(fallPerSecond));

        var score = SuspicionModel.Clamp01(current.Score);
        var target = SuspicionModel.Clamp01(targetScore);
        var maxStep = (target >= score ? risePerSecond : fallPerSecond) * elapsedSeconds;
        if (!float.IsFinite(maxStep)) maxStep = 1f;
        if (target > score) score = MathF.Min(target, score + maxStep);
        else if (target < score) score = MathF.Max(target, score - maxStep);
        return new SuspicionState(score, Classify(score, current.Outcome));
    }

    private static DetectionOutcome Classify(float score, DetectionOutcome previous)
    {
        // Promote before applying retention thresholds. Otherwise a state can block its own
        // escalation (for example, Suspicious would return before reaching Investigating).
        if (score >= IdentifiedEnter) return DetectionOutcome.IdentifiedIntruder;
        if (previous == DetectionOutcome.IdentifiedIntruder && score >= IdentifiedExit)
            return DetectionOutcome.IdentifiedIntruder;

        if (score >= InvestigatingEnter) return DetectionOutcome.Investigating;
        if ((previous == DetectionOutcome.IdentifiedIntruder || previous == DetectionOutcome.Investigating)
            && score >= InvestigatingExit)
            return DetectionOutcome.Investigating;

        if (score >= SuspiciousEnter) return DetectionOutcome.Suspicious;
        if (previous != DetectionOutcome.Unaware && score >= SuspiciousExit)
            return DetectionOutcome.Suspicious;

        return DetectionOutcome.Unaware;
    }
}
