using System.Diagnostics;
using System.Globalization;

namespace Messaging;

// Only fixed application-owned names are emitted. Never include SQL, IDs or URLs.
public sealed class ServerTimings
{
    private readonly List<double> databaseDurations = [];
    private readonly object gate = new();

    public IDisposable MeasureDatabase() => new Measurement(this);

    public string Header(double elapsed)
    {
        lock (gate)
        {
            var values = databaseDurations.Select(ms => "db;dur=" + Format(ms)).ToList();
            values.Add("app;dur=" + Format(elapsed));
            return string.Join(", ", values);
        }
    }

    private static string Format(double ms) => ms.ToString("0.###", CultureInfo.InvariantCulture);

    private sealed class Measurement(ServerTimings owner) : IDisposable
    {
        private readonly long started = Stopwatch.GetTimestamp();
        private int disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            lock (owner.gate)
            {
                if (owner.databaseDurations.Count < 8)
                    owner.databaseDurations.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }
    }
}

public static class ServerTimingExtensions
{
    public static IApplicationBuilder UseDeveloperServerTiming(this WebApplication app)
    {
        return app.Use(async (context, next) =>
        {
            if (!app.Environment.IsDevelopment() ||
                !app.Configuration.GetValue<bool>("Diagnostics:ServerTiming") ||
                context.User.Identity?.IsAuthenticated != true)
            {
                await next(context);
                return;
            }
            var timings = new ServerTimings();
            context.Features.Set(timings);
            var started = Stopwatch.GetTimestamp();
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["Server-Timing"] =
                    timings.Header(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                context.Response.Headers.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            await next(context);
        });
    }
}
