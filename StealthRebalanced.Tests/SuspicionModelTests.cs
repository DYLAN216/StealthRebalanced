using StealthRebalanced.Rules;

namespace StealthRebalanced.Tests;

public sealed class SuspicionModelTests
{
    [Fact]
    public void Result_IsClamped_ToTheUnitInterval_ForExtremeFiniteInputs()
    {
        var low = SuspicionModel.Calculate(new SuspicionInputs(-100, -100, 5, -5, -5, -5));
        var high = SuspicionModel.Calculate(new SuspicionInputs(0, 200, -5, 5, 5, 5));

        Assert.Equal(0f, low);
        Assert.Equal(1f, high);
    }

    [Fact]
    public void Calculate_RejectsNonFiniteInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SuspicionModel.Calculate(new SuspicionInputs(float.NaN, 50, 0.5f, 0.5f, 0.5f, 0.5f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SuspicionModel.Calculate(new SuspicionInputs(50, 50, 0.5f, float.PositiveInfinity, 0.5f, 0.5f)));
    }

    [Fact]
    public void HigherStealth_ReducesSuspicion_WhenContextIsUnchanged()
    {
        var novice = SuspicionModel.Calculate(new SuspicionInputs(10, 60, 0.4f, 0.8f, 0.8f, 0.7f));
        var expert = SuspicionModel.Calculate(new SuspicionInputs(90, 60, 0.4f, 0.8f, 0.8f, 0.7f));

        Assert.True(expert < novice);
    }

    [Fact]
    public void BetterCoverAndDistance_ReduceSuspicion()
    {
        var exposed = SuspicionModel.Calculate(new SuspicionInputs(40, 60, 0.1f, 1f, 0.6f, 0.5f));
        var concealed = SuspicionModel.Calculate(new SuspicionInputs(40, 60, 0.9f, 0.1f, 0.6f, 0.5f));

        Assert.True(concealed < exposed);
    }

    [Fact]
    public void SameInputs_AlwaysProduceTheSameResult()
    {
        var input = new SuspicionInputs(50, 50, 0.5f, 0.5f, 0.5f, 0.5f);
        Assert.Equal(SuspicionModel.Calculate(input), SuspicionModel.Calculate(input));
    }

    [Fact]
    public void Detection_CrimeAttribution_AndGuardResponse_AreIndependentAxes()
    {
        var detectionStates = Enum.GetNames<DetectionOutcome>();
        var crimeStates = Enum.GetNames<CrimeAttribution>();
        var guardResponses = Enum.GetNames<GuardResponse>();

        Assert.Contains(nameof(DetectionOutcome.Suspicious), detectionStates);
        Assert.Contains(nameof(DetectionOutcome.IdentifiedIntruder), detectionStates);
        Assert.DoesNotContain("ConfirmedCrime", detectionStates);
        Assert.DoesNotContain("Aggression", detectionStates);

        Assert.Contains(nameof(CrimeAttribution.WitnessedButUnattributed), crimeStates);
        Assert.Contains(nameof(CrimeAttribution.AttributedToPlayer), crimeStates);
        Assert.DoesNotContain("Aggression", crimeStates);

        Assert.Contains(nameof(GuardResponse.Warning), guardResponses);
        Assert.Contains(nameof(GuardResponse.CallingForReinforcements), guardResponses);
        Assert.Contains(nameof(GuardResponse.Aggression), guardResponses);
        Assert.DoesNotContain("ConfirmedCrime", guardResponses);
    }
}
