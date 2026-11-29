using System;

Check(Decide("hello", true), 202);
Check(Decide(" ", true), 400);
Check(Decide("hello", false), 403);
Check(Decide(new string('x', 4001), true), 400);
Console.WriteLine("All four union-result checks passed.");

static SubmissionResult Decide(string body, bool permitted)
{
    if (!permitted) return new Forbidden();
    if (string.IsNullOrWhiteSpace(body) || body.Length > 4000)
        return new Invalid("Body must contain 1–4000 nonblank characters.");
    return new Accepted("demo-operation");
}

// No catch-all: adding a new case requires an explicit mapping.
static int Status(SubmissionResult result) => result switch
{
    Accepted => 202,
    Invalid => 400,
    Forbidden => 403,
    null => throw new ArgumentException("A result must be initialized.")
};

static void Check(SubmissionResult result, int expected)
{
    if (Status(result) != expected) throw new Exception("Incorrect result mapping.");
}

public sealed record Accepted(string OperationId);
public sealed record Invalid(string Reason);
public sealed record Forbidden;
public union SubmissionResult(Accepted, Invalid, Forbidden);
