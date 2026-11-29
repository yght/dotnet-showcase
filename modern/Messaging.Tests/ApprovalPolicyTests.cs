using Messaging.Workflows;
using Xunit;

namespace Messaging.Tests;

public sealed class ApprovalPolicyTests
{
    private static readonly DateTimeOffset Deadline = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
    private static ApprovalState Pending() => new("tenant-a", "op-1", Deadline);

    [Fact]
    public void Replay_returns_the_same_decision_and_duplicate_delivery_after_commit_is_noop()
    {
        var state = Pending();
        var first = ApprovalPolicy.Apply(state, "tenant-a", "op-1", ApprovalSignal.Approve, Deadline.AddMinutes(-1));
        var replay = ApprovalPolicy.Apply(state, "tenant-a", "op-1", ApprovalSignal.Approve, Deadline.AddMinutes(-1));
        Assert.Equal(first, replay);
        Assert.Equal(ApprovalStatus.Approved, first.State.Status);
        Assert.NotNull(first.DispatchKey);
        Assert.Null(ApprovalPolicy.Apply(first.State, "tenant-a", "op-1", ApprovalSignal.Approve, Deadline).DispatchKey);
        Assert.Equal(ApprovalStatus.Pending, state.Status);
    }

    [Theory]
    [InlineData(ApprovalSignal.Approve)]
    [InlineData(ApprovalSignal.Reject)]
    [InlineData(ApprovalSignal.DeadlineReached)]
    public void Deadline_wins_at_the_boundary(ApprovalSignal signal)
    {
        var decision = ApprovalPolicy.Apply(Pending(), "tenant-a", "op-1", signal, Deadline);
        Assert.Equal(ApprovalStatus.Expired, decision.State.Status);
        Assert.Null(decision.DispatchKey);
    }

    [Fact]
    public void Reject_is_terminal_and_early_timer_does_not_expire()
    {
        var state = Pending();
        var early = ApprovalPolicy.Apply(state, "tenant-a", "op-1", ApprovalSignal.DeadlineReached, Deadline.AddSeconds(-1));
        Assert.Equal(state, early.State);
        var rejected = ApprovalPolicy.Apply(state, "tenant-a", "op-1", ApprovalSignal.Reject, Deadline.AddSeconds(-1));
        Assert.Equal(ApprovalStatus.Rejected, rejected.State.Status);
        Assert.Equal(rejected.State, ApprovalPolicy.Apply(rejected.State, "tenant-a", "op-1",
            ApprovalSignal.Approve, Deadline).State);
    }

    [Theory]
    [InlineData("other", "op-1")]
    [InlineData("tenant-a", "other")]
    public void Rejects_mismatched_event_identity(string tenant, string operation)
    {
        Assert.Throws<ArgumentException>(() => ApprovalPolicy.Apply(Pending(), tenant, operation,
            ApprovalSignal.Approve, Deadline.AddSeconds(-1)));
    }
}
