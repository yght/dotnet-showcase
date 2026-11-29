using System.Diagnostics;
using System.Runtime.CompilerServices;

var ambient = new AsyncLocal<string?> { Value = "demo-request" };
var value = await ReadAsync(ambient);
if (value != "demo-request") throw new Exception("ExecutionContext did not flow.");
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
try
{
    await Task.Delay(100, cancellation.Token);
    throw new Exception("Expected cancellation.");
}
catch (OperationCanceledException) { Console.WriteLine("Cancellation preserved."); }
try
{
    await FailAsync();
    throw new Exception("Expected application error.");
}
catch (InvalidOperationException error)
{
    Console.WriteLine("Application exception propagated: " + error.Message);
}
var machines = typeof(Program).Assembly.GetTypes()
    .Count(t => typeof(IAsyncStateMachine).IsAssignableFrom(t));
Console.WriteLine($"Compiler-generated state machine types in this assembly: {machines}");
Console.WriteLine("Semantic checks passed. Counts and stacks are observations, not benchmarks.");

static async Task<string?> ReadAsync(AsyncLocal<string?> ambient)
{
    await Task.Yield(); // Exercise a suspension, not just completed-task awaits.
    Console.WriteLine(new StackTrace());
    return ambient.Value;
}

static async Task FailAsync()
{
    await Task.Yield();
    throw new InvalidOperationException("demo failure");
}
