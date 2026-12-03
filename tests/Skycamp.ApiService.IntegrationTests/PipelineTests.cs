using Destructurama;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Features.Users.SyncUser;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Globalization;
using System.Net;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class PipelineTests(ApiFixture fixture) : ApiTest(fixture)
{
    public static TheoryData<string> Reads() => Names(e => e.Method == HttpMethod.Get);

    public static TheoryData<string> Writes() => Names(e => e.Method != HttpMethod.Get);

    [Theory]
    [MemberData(nameof(Reads))]
    public async Task Query_runs_read_only_without_tracking_or_transaction(string endpointName)
    {
        await SendOkAsync(endpointName);

        Assert.NotEmpty(Fixture.Factory.Recorder.Commands);
        Assert.All(Fixture.Factory.Recorder.Commands, c => Assert.Equal(new RecordedCommand(true, true, false), c));
    }

    [Theory]
    [MemberData(nameof(Writes))]
    public async Task Command_runs_in_a_transaction(string endpointName)
    {
        await SendOkAsync(endpointName);

        Assert.NotEmpty(Fixture.Factory.Recorder.Commands);
        Assert.All(Fixture.Factory.Recorder.Commands, c => Assert.Equal(new RecordedCommand(false, false, true), c));
    }

    [Fact]
    public async Task Read_only_context_rejects_every_kind_of_write()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.IsReadOnly = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Todos.ExecuteDeleteAsync(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Todos.ExecuteUpdateAsync(s => s.SetProperty(t => t.Text, "x"), Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.ExecuteSqlAsync($"DELETE FROM projectmgmt.Todos", Ct));
    }

    [Fact]
    public async Task Transient_failure_is_retried_without_duplicating_the_write()
    {
        Fixture.Factory.Interference.FailNextSave(new TimeoutException());

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, new { text = "Boil water" }));

        await using var db = Fixture.CreateDbContext();
        Assert.Equal(1, await db.Todos.CountAsync(t => t.Text == "Boil water", Ct));
        Assert.Single(await GetOutboxAsync());
    }

    [Fact]
    public async Task Logged_messages_keep_masked_fields_out()
    {
        var sink = new ListSink();
        using var factory = new SerilogLoggerFactory(new LoggerConfiguration()
            .MinimumLevel.Debug()
            .Destructure.UsingAttributes()
            .WriteTo.Sink(sink)
            .CreateLogger());
        var middleware = new TelemetryMiddleware<SyncUserCommand, SyncUserResult>(
            factory.CreateLogger<TelemetryMiddleware<SyncUserCommand, SyncUserResult>>());
        var command = new SyncUserCommand { LoginProvider = "Auth0", ProviderKey = "auth0|newcomer", Email = "newcomer@example.test" };

        await middleware.ExecuteAsync(command, () => Task.FromResult(new SyncUserResult { UserId = "id", Created = true, Roles = [] }), Ct);

        var payload = Assert.Single(sink.Rendered, m => m.Contains("auth0|newcomer", StringComparison.Ordinal));
        Assert.Contains("***", payload, StringComparison.Ordinal);
        Assert.All(sink.Rendered, m => Assert.DoesNotContain("newcomer@example.test", m, StringComparison.Ordinal));
    }

    private async Task SendOkAsync(string endpointName)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        Fixture.Factory.Recorder.Reset();

        var response = await SendAsync(endpoint.Allowed[0], endpoint.Method, endpoint.Path(World.Own), endpoint.Body?.Invoke(World.Own));

        await AssertStatusAsync(HttpStatusCode.OK, response);
    }

    private static TheoryData<string> Names(Func<EndpointCase, bool> predicate) =>
        [.. EndpointCatalog.All.Values.Where(predicate).Select(e => e.Name)];

    private sealed class ListSink : ILogEventSink
    {
        public List<string> Rendered { get; } = [];

        public void Emit(LogEvent logEvent) => Rendered.Add(logEvent.RenderMessage(CultureInfo.InvariantCulture));
    }
}
