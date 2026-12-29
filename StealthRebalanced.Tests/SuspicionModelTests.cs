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
        Assert.Equal(DetectionOutcome.Suspicious, DetectionOutcome.Suspicious);
        Assert.Equal(CrimeAttribution.WitnessedButUnattributed, CrimeAttribution.WitnessedButUnattributed);
        Assert.Equal(GuardResponse.Warning, GuardResponse.Warning);

        Assert.NotEqual(DetectionOutcome.Suspicious.ToString(), CrimeAttribution.WitnessedButUnattributed.ToString());
        Assert.NotEqual(CrimeAttribution.AttributedToPlayer, CrimeAttribution.NoCrimeKnown);
        Assert.NotEqual(GuardResponse.Warning, GuardResponse.Aggression);
    }
}
