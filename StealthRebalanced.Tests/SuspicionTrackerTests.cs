using StealthRebalanced.Rules;

namespace StealthRebalanced.Tests;

public sealed class SuspicionTrackerTests
{
    [Fact]
    public void Advance_RisesAtConfiguredRate_AndClassifiesStages()
    {
        var state = SuspicionState.Unaware;
        state = SuspicionTracker.Advance(state, 1f, 1f, 0.3f, 0.2f);
        Assert.Equal(0.3f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Suspicious, state.Outcome);
        state = SuspicionTracker.Advance(state, 1f, 1f, 0.3f, 0.2f);
        Assert.Equal(0.6f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Investigating, state.Outcome);
        state = SuspicionTracker.Advance(state, 1f, 1f, 0.3f, 0.2f);
        Assert.Equal(0.9f, state.Score, 3);
        Assert.Equal(DetectionOutcome.IdentifiedIntruder, state.Outcome);
    }

    [Fact]
    public void Advance_DecaysAtConfiguredRate_AndUsesHysteresis()
    {
        var state = new SuspicionState(0.9f, DetectionOutcome.IdentifiedIntruder);
        state = SuspicionTracker.Advance(state, 0f, 1f, 0.2f, 0.1f);
        Assert.Equal(0.8f, state.Score, 3);
        Assert.Equal(DetectionOutcome.IdentifiedIntruder, state.Outcome);
        state = SuspicionTracker.Advance(state, 0f, 1f, 0.2f, 0.1f);
        Assert.Equal(0.7f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Investigating, state.Outcome);
    }

    [Fact]
    public void Advance_ZeroElapsedTime_DoesNotChangeScore()
    {
        var state = new SuspicionState(0.4f, DetectionOutcome.Suspicious);
        Assert.Equal(state, SuspicionTracker.Advance(state, 1f, 0f, 10f, 10f));
    }

    [Fact]
    public void Advance_ClampsScoreAndTarget()
    {
        var state = new SuspicionState(-2f, DetectionOutcome.Unaware);
        var next = SuspicionTracker.Advance(state, 5f, 1f, 1f, 1f);
        Assert.Equal(1f, next.Score);
        Assert.Equal(DetectionOutcome.IdentifiedIntruder, next.Outcome);
    }

    [Fact]
    public void Advance_RejectsNegativeRatesAndElapsedTime()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SuspicionTracker.Advance(SuspicionState.Unaware, 0.5f, -1f, 1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => SuspicionTracker.Advance(SuspicionState.Unaware, 0.5f, 1f, -1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => SuspicionTracker.Advance(SuspicionState.Unaware, 0.5f, 1f, 1f, -1f));
    }

    [Fact]
    public void Advance_RejectsNonFiniteInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SuspicionTracker.Advance(SuspicionState.Unaware, float.NaN, 1f, 1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => SuspicionTracker.Advance(SuspicionState.Unaware, 0.5f, float.PositiveInfinity, 1f, 1f));
    }
    [Fact]
    public void Advance_DemotesThroughHysteresisBands()
    {
        var state = new SuspicionState(0.9f, DetectionOutcome.IdentifiedIntruder);

        state = SuspicionTracker.Advance(state, 0f, 1f, 0.2f, 0.1f);
        Assert.Equal(0.8f, state.Score, 3);
        Assert.Equal(DetectionOutcome.IdentifiedIntruder, state.Outcome);

        state = SuspicionTracker.Advance(state, 0f, 1f, 0.2f, 0.1f);
        Assert.Equal(0.7f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Investigating, state.Outcome);

        state = SuspicionTracker.Advance(state, 0f, 2f, 0.2f, 0.1f);
        Assert.Equal(0.5f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Investigating, state.Outcome);

        state = SuspicionTracker.Advance(state, 0f, 1f, 0.2f, 0.1f);
        Assert.Equal(0.4f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Suspicious, state.Outcome);

        state = SuspicionTracker.Advance(state, 0f, 2.6f, 0.2f, 0.1f);
        Assert.Equal(0.14f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Unaware, state.Outcome);
    }

    [Fact]
    public void Advance_SuspiciousState_IsRetainedUntilItsExitThreshold()
    {
        var state = new SuspicionState(0.18f, DetectionOutcome.Suspicious);
        state = SuspicionTracker.Advance(state, 0f, 0.2f, 0.2f, 0.1f);
        Assert.Equal(0.16f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Suspicious, state.Outcome);

        state = SuspicionTracker.Advance(state, 0f, 0.2f, 0.2f, 0.1f);
        Assert.Equal(0.14f, state.Score, 3);
        Assert.Equal(DetectionOutcome.Unaware, state.Outcome);
    }
}
