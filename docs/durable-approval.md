# Approval workflow decision core — Yousof

The tested ApprovalPolicy is the **pure decision core**, not a Durable Task
runtime or a deployed workflow. It demonstrates deadline policy, terminal states,
identity checks and a stable downstream idempotency key. It is not exposed as an
API endpoint and does not persist or dispatch anything.

## Durable Task integration design

A hosting orchestrator would wait for an approval event or durable timer, use
its replay-safe clock, and pass that time to Apply. At or after the deadline,
expiry wins even if approval is available in the same replay. Persist the chosen
state and dispatch intent before invoking an external service. Authorization of
the human approver belongs at the event-ingress boundary; matching identity is
not authorization.

The same pre-transition state and inputs produce the same intent on replay.
The activity must therefore deduplicate by DispatchKey in durable storage and
use the downstream provider's idempotency facility. A crash after the remote
operation succeeds but before its receipt is saved remains an ambiguous outcome:
reconcile before issuing another non-idempotent operation. No exactly-once
external execution is claimed.

Use Durable Task timers rather than Task.Delay in the orchestrator. Put HTTP,
database calls and environment reads in activities; pass stable inputs and use
the orchestration clock. Add integration tests for worker restart, redelivery,
event authorization and provider reconciliation before deployment.

## Run

`dotnet test modern/ModernMessaging.sln --configuration Release`

Seven policy cases cover replay, duplicate post-commit events, deadline ties,
rejection, early timers and wrong tenant/operation events.

Sources:
- [Microsoft orchestration constraints](https://learn.microsoft.com/en-us/azure/durable-task/common/durable-task-code-constraints)
- [Durable Task programming model](https://learn.microsoft.com/en-us/azure/azure-functions/durable/durable-functions-types-features-overview)
