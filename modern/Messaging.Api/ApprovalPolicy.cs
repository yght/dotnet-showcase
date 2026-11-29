namespace Messaging.Workflows;

public enum ApprovalStatus { Pending, Approved, Rejected, Expired }
public enum ApprovalSignal { Approve, Reject, DeadlineReached }
public sealed record ApprovalState(string Tenant, string OperationId,
    DateTimeOffset Deadline, ApprovalStatus Status = ApprovalStatus.Pending);
public sealed record ApprovalDecision(ApprovalState State, string? DispatchKey);

/// <summary>
/// Pure decision core for a durable approval workflow; persistence and timers
/// belong to a hosting orchestrator, not this class.
/// </summary>
public static class ApprovalPolicy
{
    public static ApprovalDecision Apply(ApprovalState state, string tenant, string operationId,
        ApprovalSignal signal, DateTimeOffset orchestrationTime)
    {
        if (tenant != state.Tenant || operationId != state.OperationId)
            throw new ArgumentException("Approval does not match the workflow identity.");
        if (state.Status != ApprovalStatus.Pending) return new(state, null);
        if (orchestrationTime >= state.Deadline)
            return new(state with { Status = ApprovalStatus.Expired }, null);
        return signal switch
        {
            ApprovalSignal.Approve => new(state with { Status = ApprovalStatus.Approved },
                // Unambiguous length-prefix encoding; persist before external dispatch.
                $"{state.Tenant.Length}:{state.Tenant}{state.OperationId.Length}:{state.OperationId}:dispatch:v1"),
            ApprovalSignal.Reject => new(state with { Status = ApprovalStatus.Rejected }, null),
            ApprovalSignal.DeadlineReached => new(state, null),
            _ => throw new ArgumentOutOfRangeException(nameof(signal))
        };
    }
}
