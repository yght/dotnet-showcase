# Runtime Async comparison — Yousof

Requires SDK 11.0.100 or later in the .NET 11 line. The application API remains
on .NET 10. Runtime Async is explicitly opt-in in this isolated project.

From the repository root, clean between builds to avoid reusing compiler output:

```bash
dotnet clean labs/RuntimeAsync -c Release
dotnet run --project labs/RuntimeAsync -c Release -p:RuntimeAsync=false
dotnet clean labs/RuntimeAsync -c Release
dotnet run --project labs/RuntimeAsync -c Release -p:RuntimeAsync=true
```

Both modes check suspension, ambient ExecutionContext, cancellation and exception
propagation. Each prints a live stack and the number of compiler-generated
IAsyncStateMachine types in its own assembly. Exception traces alone are not a
reliable comparison. Results are not latency or allocation benchmarks; no
performance gain is claimed.

The .NET 11 runtime libraries use the new model independently of the application's
compiler setting, so the disabled run is an application-compilation baseline,
not a wholly pre-runtime-async process.

Source: [Microsoft runtime documentation](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime).

Validation on SDK 11.0.100: both modes passed their semantic checks. The disabled
build reported three compiler-generated state-machine types in the sample
assembly; the enabled build reported zero. These are build-specific observations,
not a benchmark or an API guarantee.
