using System;

namespace StealthRebalanced.Rules;

public readonly record struct SuspicionInputs(float StealthSkill, float GuardPerception, float DistanceFactor, float VisibilityFactor, float IntrusionFactor, float GuardAlertness);

/// <summary>Pure deterministic suspicion calculation; provisional and not connected to Meitou gameplay.</summary>
public static class SuspicionModel
{
    public static float Calculate(in SuspicionInputs input)
    {
        RequireFinite(input.StealthSkill, nameof(input.StealthSkill));
        RequireFinite(input.GuardPerception, nameof(input.GuardPerception));
        RequireFinite(input.DistanceFactor, nameof(input.DistanceFactor));
        RequireFinite(input.VisibilityFactor, nameof(input.VisibilityFactor));
        RequireFinite(input.IntrusionFactor, nameof(input.IntrusionFactor));
        RequireFinite(input.GuardAlertness, nameof(input.GuardAlertness));

        var skill = Clamp01(input.StealthSkill / 100f);
        var perception = Clamp01(input.GuardPerception / 100f);
        var distance = Clamp01(input.DistanceFactor);
        var visibility = Clamp01(input.VisibilityFactor);
        var intrusion = Clamp01(input.IntrusionFactor);
        var alertness = Clamp01(input.GuardAlertness);
        var observerPressure = (0.30f * perception) + (0.25f * (1f - distance))
            + (0.25f * visibility) + (0.20f * alertness);
        return Clamp01((0.65f * observerPressure) + (0.35f * intrusion) - (0.55f * skill));
    }

    internal static void RequireFinite(float value, string parameterName)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(parameterName, "Suspicion inputs must be finite numbers.");
    }

    internal static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}
