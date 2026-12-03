using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Skycamp.ApiService.BackgroundServices;
using Skycamp.ApiService.Common.Tracing;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;
using Skycamp.Messaging.IntegrationTests.Infrastructure;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace Skycamp.Messaging.IntegrationTests;

// Runs against the Service Bus emulator. The tests share its topic and run one after another. Messages another test left
// behind belong to projects that do not exist in the current database.
public sealed class ServiceBusPipelineTests(ContainersFixture containers) : DatabaseTest(containers)
{
    private IHost _host = null!;

    private ServiceBusClient Client => _host.Services.GetRequiredService<ServiceBusClient>();

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();

        _host = CreateHost();
        await _host.StartAsync(Cancellation);
    }

    [Fact]
    public async Task Stored_events_become_activities_in_order_and_in_the_trace_of_the_request()
    {
        var processed = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == TelemetryConstants.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.Kind == ActivityKind.Consumer)
                {
                    processed.Enqueue(activity);
                }
            }
        };
        ActivitySource.AddActivityListener(listener);
        var user = await AddUserAsync("ada");
        var workspace = await AddWorkspaceAsync(user);
        var projects = new[] { await AddProjectAsync(workspace, user), await AddProjectAsync(workspace, user) };
        var events = Enumerable.Range(0, 40)
            .Select(i => TestEvents.TodoCreated(projects[i % 2].Id, $"{i}", workspace.Id, user.Id, minute: i))
            .ToList();

        using var request = new Activity("request").SetIdFormat(ActivityIdFormat.W3C).Start();
        await AddToOutboxAsync(events);
        request.Stop();
        await PublishAsync();

        await WaitUntilAsync(async () => await CountActivitiesAsync() == events.Count, "all activities are stored");

        await using var dbContext = CreateDbContext();
        foreach (var project in projects)
        {
            // The sequential key follows the order in which the consumer inserted the rows.
            var activities = await dbContext.ProjectActivities.Where(a => a.ProjectId == project.Id).OrderBy(a => a.Id).ToListAsync(Cancellation);

            Assert.Equal(events.Where(e => e.ProjectId == project.Id).Select(e => e.Text), activities.Select(a => a.Message));
            Assert.Equal(events.Where(e => e.ProjectId == project.Id).Select(e => e.OccurredUtc), activities.Select(a => a.OccurredUtc));
        }

        Assert.Contains(processed, a => a.TraceId == request.TraceId && (string?)a.GetTagItem("messaging.message.id") == events[0].EventId.ToString());
    }

    [Fact]
    public async Task Message_delivered_twice_is_recorded_once()
    {
        var user = await AddUserAsync("ada");
        var workspace = await AddWorkspaceAsync(user);
        var project = await AddProjectAsync(workspace, user);
        var repeated = TestEvents.TodoCreated(project.Id, "repeated", workspace.Id, user.Id);
        var last = TestEvents.TodoCreated(project.Id, "last", workspace.Id, user.Id, minute: 1);

        await SendAsync(CreateMessage(repeated), CreateMessage(repeated), CreateMessage(last));

        // The session delivers in order, so both copies were handled once the last event is there.
        await WaitUntilAsync(
            async () =>
            {
                await using var dbContext = CreateDbContext();
                return await dbContext.ProjectActivities.AnyAsync(a => a.Message == "last", Cancellation);
            },
            "the last event is recorded");

        Assert.Equal(2, await CountActivitiesAsync());
    }

    [Fact]
    public async Task Poison_messages_are_dead_lettered_with_a_reason_and_do_not_block_the_session()
    {
        var user = await AddUserAsync("ada");
        var workspace = await AddWorkspaceAsync(user);
        var project = await AddProjectAsync(workspace, user);
        var session = project.Id.ToString();
        var unknown = new ServiceBusMessage("{}") { MessageId = Guid.NewGuid().ToString(), Subject = "todo.exploded.v1", SessionId = session };
        var malformed = new ServiceBusMessage("{}") { MessageId = Guid.NewGuid().ToString(), Subject = "todo.created.v1", SessionId = session };
        var valid = TestEvents.TodoCreated(project.Id, "valid", workspace.Id, user.Id);

        await SendAsync(unknown, malformed, CreateMessage(valid));

        await WaitUntilAsync(async () => await CountActivitiesAsync() == 1, "the valid event is recorded");
        Assert.Equal("UnknownEventType", (await FindDeadLetterAsync(MessagingEntities.ActivitySubscription, unknown.MessageId)).DeadLetterReason);
        Assert.Equal("MalformedPayload", (await FindDeadLetterAsync(MessagingEntities.ActivitySubscription, malformed.MessageId)).DeadLetterReason);
    }

    [Fact]
    public async Task Transient_failure_is_retried_and_permanent_failure_ends_in_the_dead_letter_queue()
    {
        var project = Guid.NewGuid();
        var transient = TestEvents.TodoCreated(project, "transient");
        var permanent = TestEvents.TodoCreated(project, "permanent");
        var after = TestEvents.TodoCreated(project, "after");
        var consumer = _host.Services.GetRequiredService<FlakyConsumer>();
        consumer.ShouldFail = (e, attempt) => e.Text == "permanent" || (e.Text == "transient" && attempt < 3);

        await SendAsync(CreateMessage(transient), CreateMessage(permanent), CreateMessage(after));

        await WaitUntilAsync(() => Task.FromResult(consumer.Attempts.Count(id => id == after.EventId) == 1), "the last event is handled");
        Assert.Equal(
            [.. Enumerable.Repeat(transient.EventId, 3), .. Enumerable.Repeat(permanent.EventId, 4), after.EventId],
            consumer.Attempts.Where(id => id == transient.EventId || id == permanent.EventId || id == after.EventId));

        var deadLetter = await FindDeadLetterAsync(MessagingEntities.FeedSubscription, permanent.EventId.ToString());
        Assert.Equal("MaxDeliveryCountExceeded", deadLetter.DeadLetterReason);
        Assert.Contains("flaky", (string)deadLetter.ApplicationProperties["LastError"]);
    }

    [Fact]
    public async Task Processing_resumes_after_a_restart()
    {
        var user = await AddUserAsync("ada");
        var workspace = await AddWorkspaceAsync(user);
        var project = await AddProjectAsync(workspace, user);
        await StopHostAsync();

        await AddToOutboxAsync(TestEvents.TodoCreated(project.Id, "while stopped", workspace.Id, user.Id));
        _host = CreateHost();
        await PublishAsync();
        Assert.Equal(0, await CountActivitiesAsync());

        await _host.StartAsync(Cancellation);

        await WaitUntilAsync(async () => await CountActivitiesAsync() == 1, "the event is recorded");
    }

    public override async ValueTask DisposeAsync()
    {
        await StopHostAsync();
        await base.DisposeAsync();
    }

    private IHost CreateHost()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        var services = builder.Services;
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
        services.AddMetrics();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(ConnectionString));
        services.AddSingleton(new ServiceBusClient(Containers.ServiceBusConnectionString));
        services.AddSingleton(provider => provider.GetRequiredService<ServiceBusClient>().CreateSender(MessagingEntities.OutboxTopic));
        services.AddOptions<OutboxOptions>();
        services.AddSingleton<MessagingMetrics>();
        services.AddScoped<OutboxStore>();
        services.AddScoped<OutboxPublisher>();
        services.AddSingleton(typeof(IntegrationEventDispatcher<,>));
        services.AddScoped<ProjectActivityRecorder>();
        services.AddSingleton<FlakyConsumer>();
        services.AddHostedService<ProjectActivitySubscriber>();
        services.AddHostedService<FlakySubscriber>();

        return builder.Build();
    }

    private async Task StopHostAsync()
    {
        await _host.StopAsync(CancellationToken.None);
        await ((IAsyncDisposable)_host).DisposeAsync();
    }

    private async Task PublishAsync()
    {
        await using var scope = _host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxPublisher>().PublishPendingAsync(Cancellation);
    }

    private async Task SendAsync(params ServiceBusMessage[] messages)
    {
        foreach (var message in messages)
        {
            await _host.Services.GetRequiredService<ServiceBusSender>().SendMessageAsync(message, Cancellation);
        }
    }

    private static ServiceBusMessage CreateMessage(ProjectEvent integrationEvent) => new(IntegrationEventSerializer.Serialize(integrationEvent))
    {
        MessageId = integrationEvent.EventId.ToString(),
        Subject = IntegrationEventSerializer.GetTypeName(integrationEvent.GetType()),
        SessionId = integrationEvent.PartitionKey
    };

    private async Task<int> CountActivitiesAsync()
    {
        await using var dbContext = CreateDbContext();

        return await dbContext.ProjectActivities.CountAsync(Cancellation);
    }

    private async Task<ServiceBusReceivedMessage> FindDeadLetterAsync(string subscription, string messageId)
    {
        await using var receiver = Client.CreateReceiver(
            MessagingEntities.OutboxTopic,
            subscription,
            new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });
        ServiceBusReceivedMessage? found = null;

        await WaitUntilAsync(
            async () =>
            {
                var messages = await receiver.PeekMessagesAsync(100, fromSequenceNumber: 0, Cancellation);
                found = messages.FirstOrDefault(m => m.MessageId == messageId);

                return found is not null;
            },
            $"message {messageId} is in the dead letter queue");

        return found!;
    }

    private sealed class FlakySubscriber(
        ServiceBusClient client,
        IntegrationEventDispatcher<TodoCreatedEventV1, FlakyConsumer> dispatcher,
        TimeProvider timeProvider,
        ILogger<FlakySubscriber> logger)
        : IntegrationEventProcessor<TodoCreatedEventV1, FlakyConsumer>(client, MessagingEntities.FeedSubscription, dispatcher, timeProvider, logger);

    private sealed class FlakyConsumer : IEventConsumer<TodoCreatedEventV1>
    {
        public ConcurrentQueue<Guid> Attempts { get; } = [];

        public Func<TodoCreatedEventV1, int, bool> ShouldFail { get; set; } = (_, _) => false;

        public Task HandleAsync(TodoCreatedEventV1 integrationEvent, CancellationToken cancellationToken)
        {
            Attempts.Enqueue(integrationEvent.EventId);

            return ShouldFail(integrationEvent, Attempts.Count(id => id == integrationEvent.EventId))
                ? Task.FromException(new InvalidOperationException("flaky"))
                : Task.CompletedTask;
        }
    }
}
