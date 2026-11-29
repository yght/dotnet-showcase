# Explicit operation outcomes — Yousof

A C# 15 union models accepted, invalid and forbidden outcomes without a collection
of nullable fields. The project targets .NET 11 and is separate from the API.

```bash
dotnet run --project labs/UnionResults -c Release
```

Four executable checks are included for the mapping and input boundaries. The switch has
no default branch, so adding a case exposes incomplete handling at compile time.
The null-content case is handled explicitly. This is an in-process model, not a
JSON wire contract: public APIs should map it to documented status codes and DTOs.

Source: [Microsoft union tutorial](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/tutorials/unions).

Validation status: build succeeded on SDK 11.0.100 with zero warnings and errors; execution has not been verified. This lab is excluded from CI execution until the validation blocker is investigated. Do not treat the included checks as a recorded passing run.
