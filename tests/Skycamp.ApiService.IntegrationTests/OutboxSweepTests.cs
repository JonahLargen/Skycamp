using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Skycamp.ApiService.Configuration;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using Skycamp.ApiService.Jobs;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class OutboxSweepTests(ApiFixture fixture) : ApiTest(fixture)
{
    // By default the scheduler only looks every 15 seconds, whatever the cron expression says.
    [Fact]
    public async Task Outbox_is_swept_every_five_seconds()
    {
        await using var factory = Fixture.CreateFactory(configure: services => services.AddHangfireServer(BackgroundJobExtensions.ConfigureServer));
        _ = factory.Server;
        var monitoring = factory.Services.GetRequiredService<JobStorage>().GetMonitoringApi();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));
        List<DateTime> runs;

        do
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), timeout.Token);

            runs = [.. monitoring.SucceededJobs(0, 100)
                .Where(j => j.Value.Job?.Type == typeof(OutboxPublisherJob))
                .Select(j => j.Value.SucceededAt!.Value)
                .Order()];
        }
        while (runs.Count < 4);

        // The first run catches up with the time before the start.
        Assert.All(runs.Skip(1).Zip(runs.Skip(2)), gap => Assert.InRange(gap.Second - gap.First, TimeSpan.Zero, TimeSpan.FromSeconds(11)));
    }
}
