using System;

namespace StealthRebalanced.Rules;

/// <summary>Inputs for a proposed guard-suspicion calculation.</summary>
public readonly record struct SuspicionInputs(
    float StealthSkill,
    float GuardPerception,
    float DistanceFactor,
    float VisibilityFactor,
    float IntrusionFactor,
    float GuardAlertness);

/// <summary>Pure deterministic calculation translating context into a normalized suspicion score.</summary>
/// <remarks>This is a design model only; it is not registered with Meitou or called from gameplay. Its coefficients are provisional.</remarks>
public static class SuspicionModel
{
    /// <summary>Calculates a score clamped to the inclusive range 0..1 for finite inputs.</summary>
    public static float Calculate(in SuspicionInputs input)
    {
        var skill = Clamp01(input.StealthSkill / 100f);
        var perception = Clamp01(input.GuardPerception / 100f);
        var distance = Clamp01(input.DistanceFactor);
        var visibility = Clamp01(input.VisibilityFactor);
        var intrusion = Clamp01(input.IntrusionFactor);
        var alertness = Clamp01(input.GuardAlertness);

        // Skill reduces suspicion; close range, clear visibility, intrusion and alert guards increase it.
        var observerPressure = (0.30f * perception) + (0.25f * (1f - distance))
            + (0.25f * visibility) + (0.20f * alertness);
        var raw = (0.65f * observerPressure) + (0.35f * intrusion) - (0.55f * skill);
        return Clamp01(raw);
    }

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}
