using System.Globalization;
using Messaging;
using Xunit;

namespace Messaging.Tests;

public sealed class ServerTimingTests
{
    [Theory]
    [InlineData("Development", true, true, true)]
    [InlineData("Development", false, true, false)]
    [InlineData("Production", true, true, false)]
    [InlineData("Development", true, false, false)]
    public async Task Header_requires_development_opt_in_and_authentication(
        string environment, bool enabled, bool authenticated, bool expected)
    {
        using var api = new TestApi(environment, enabled);
        using var client = authenticated ? api.User() : api.CreateClient();
        var response = await client.GetAsync("/api/messages/conversations/bob");
        Assert.Equal(expected, response.Headers.Contains("Server-Timing"));
        if (expected)
        {
            var header = string.Join(", ", response.Headers.GetValues("Server-Timing"));
            Assert.Matches(@"db;dur=\d+(\.\d+)?, app;dur=\d+(\.\d+)?", header);
            Assert.True(response.Headers.CacheControl!.NoStore);
        }
    }

    [Fact]
    public void Header_is_bounded_culture_invariant_and_scopes_dispose_once()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-CA");
            var timings = new ServerTimings();
            var scope = timings.MeasureDatabase();
            scope.Dispose();
            scope.Dispose();
            Assert.Equal(1, timings.Header(12.5).Split("db;dur=").Length - 1);
            for (var i = 0; i < 20; i++) timings.MeasureDatabase().Dispose();
            var header = timings.Header(12.5);
            Assert.Equal(8, header.Split("db;dur=").Length - 1);
            Assert.EndsWith("app;dur=12.5", header);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
