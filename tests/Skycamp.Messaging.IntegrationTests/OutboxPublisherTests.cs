using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Jobs;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;
using Skycamp.Messaging.IntegrationTests.Infrastructure;
using System.Diagnostics.Metrics;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class OutboxPublisherTests(ContainersFixture containers) : DatabaseTest(containers)
{
    private static readonly ServiceBusException Outage = new("down", ServiceBusFailureReason.ServiceCommunicationProblem);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly FakeSender _sender = new();
    private readonly OutboxOptions _options = new() { MaxAttempts = 3, BatchSize = 25 };
    private readonly ServiceProvider _services = new ServiceCollection().AddMetrics().BuildServiceProvider();

    [Fact]
    public async Task Messages_are_sent_in_batches_and_marked()
    {
        var events = Enumerable.Range(0, 30).Select(i => TestEvents.TodoCreated(Guid.NewGuid(), $"{i}")).ToList();
        await AddToOutboxAsync(events);

        var published = await PublishAsync();

        Assert.Equal(30, published);
        Assert.Equal(events.Select(e => e.EventId), _sender.SentIds);
        Assert.Equal(4, _sender.BatchesSent);

        var row = await GetRowAsync(events[0].EventId);
        Assert.Equal(_time.GetUtcNow().UtcDateTime, row.ProcessedOnUtc);
        Assert.Equal(1, row.Attempts);
        Assert.Null(row.LockId);

        var message = _sender.Sent[0];
        Assert.Equal("todo.created.v1", message.Subject);
        Assert.Equal(events[0].ProjectId.ToString(), message.SessionId);
        Assert.Equal(row.Payload, message.Body.ToString());
    }

    [Fact]
    public async Task Concurrent_publishers_send_every_message_once_and_keep_project_order()
    {
        var projects = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToArray();
        var events = Enumerable.Range(0, 140).Select(i => TestEvents.TodoCreated(projects[i % projects.Length], $"{i}")).ToList();
        await AddToOutboxAsync(events);
        _options.BatchSize = 9;
        _options.MaxBatchesPerRun = 100;
        _sender.MaxMessagesPerBatch = 4;
        _sender.AfterSend = () => Task.Run(Thread.Yield);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            // A publisher stops when the rest is leased to others, so each keeps going until the outbox is empty.
            while (_sender.Sent.Count < events.Count)
            {
                await PublishAsync();
            }
        })));

        Assert.Equal(events.Select(e => e.EventId).Order(), _sender.SentIds.Order());
        Assert.All(projects, project => Assert.Equal(
            events.Where(e => e.ProjectId == project).Select(e => e.EventId),
            _sender.Sent.Where(m => m.SessionId == project.ToString()).Select(m => Guid.Parse(m.MessageId))));
    }

    [Fact]
    public async Task Leased_partition_is_not_claimed_until_the_lease_expires()
    {
        var project = Guid.NewGuid();
        var other = Guid.NewGuid();
        var first = TestEvents.TodoCreated(project);
        await AddToOutboxAsync(first);

        // A publisher that dies here never settles the claim.
        await using (var dbContext = CreateDbContext())
        {
            var lease = await CreateStore(dbContext).ClaimAsync(Cancellation);
            Assert.Equal(first.EventId, Assert.Single(lease.Messages).Id);
        }

        var second = TestEvents.TodoCreated(project);
        var unrelated = TestEvents.TodoCreated(other);
        await AddToOutboxAsync(second, unrelated);

        await PublishAsync();
        Assert.Equal([unrelated.EventId], _sender.SentIds);

        _time.Advance(_options.LeaseDuration);
        await PublishAsync();
        Assert.Equal([unrelated.EventId, first.EventId, second.EventId], _sender.SentIds);
    }

    [Fact]
    public async Task Crash_between_send_and_mark_repeats_the_message_with_the_same_id()
    {
        var integrationEvent = TestEvents.TodoCreated(Guid.NewGuid());
        await AddToOutboxAsync(integrationEvent);
        // Renaming the table makes the update after the send fail.
        _sender.AfterSend = () => ExecuteAsync("EXEC sp_rename 'messaging.OutboxMessages', 'Hidden'");

        await Assert.ThrowsAnyAsync<Exception>(PublishAsync);

        await ExecuteAsync("EXEC sp_rename 'messaging.Hidden', 'OutboxMessages'");
        _sender.AfterSend = () => Task.CompletedTask;

        Assert.Equal(0, await PublishAsync());
        _time.Advance(_options.LeaseDuration);
        Assert.Equal(1, await PublishAsync());

        Assert.Equal([integrationEvent.EventId, integrationEvent.EventId], _sender.SentIds);
    }

    [Fact]
    public async Task Poison_message_holds_back_its_project_until_it_is_dead_lettered()
    {
        var project = Guid.NewGuid();
        var poison = TestEvents.TodoCreated(project, "poison");
        var next = TestEvents.TodoCreated(project, "next");
        var unrelated = TestEvents.TodoCreated(Guid.NewGuid(), "unrelated");
        await AddToOutboxAsync(poison, next, unrelated);
        _sender.Fault = m => m.MessageId == poison.EventId.ToString() ? new ServiceBusException("bad", ServiceBusFailureReason.GeneralError) : null;

        for (var attempt = 1; attempt < _options.MaxAttempts; attempt++)
        {
            await PublishAsync();

            var row = await GetRowAsync(poison.EventId);
            Assert.Equal(attempt, row.Attempts);
            Assert.Equal(_time.GetUtcNow().UtcDateTime + _options.GetRetryDelay(attempt), row.NextAttemptOnUtc);
            Assert.Contains("bad", row.LastError);
            Assert.Equal([unrelated.EventId], _sender.SentIds);

            // Nothing happens before the delay is over.
            await PublishAsync();
            Assert.Equal(attempt, (await GetRowAsync(poison.EventId)).Attempts);

            _time.Advance(_options.GetRetryDelay(attempt));
        }

        await PublishAsync();

        var deadLettered = await GetRowAsync(poison.EventId);
        Assert.Equal(_options.MaxAttempts, deadLettered.Attempts);
        Assert.NotNull(deadLettered.DeadLetteredOnUtc);
        Assert.Null(deadLettered.ProcessedOnUtc);
        Assert.Contains("bad", deadLettered.LastError);
        Assert.Equal([unrelated.EventId, next.EventId], _sender.SentIds);
    }

    [Fact]
    public async Task Broker_outage_backs_off_and_never_dead_letters()
    {
        var events = Enumerable.Range(0, 3).Select(_ => TestEvents.TodoCreated(Guid.NewGuid())).ToList();
        await AddToOutboxAsync(events);
        _sender.Fault = _ => Outage;

        for (var attempt = 1; attempt <= _options.MaxAttempts + 2; attempt++)
        {
            Assert.Equal(0, await PublishAsync());

            var row = await GetRowAsync(events[^1].EventId);
            Assert.Equal(attempt, row.Attempts);
            Assert.Null(row.DeadLetteredOnUtc);

            _time.Advance(_options.GetRetryDelay(attempt));
        }

        _sender.Fault = _ => null;

        Assert.Equal(3, await PublishAsync());
        Assert.Null((await GetRowAsync(events[0].EventId)).LastError);
    }

    [Fact]
    public async Task Outage_does_not_use_up_the_attempts_of_a_message()
    {
        var integrationEvent = TestEvents.TodoCreated(Guid.NewGuid());
        await AddToOutboxAsync(integrationEvent);
        _sender.Fault = _ => Outage;

        for (var attempt = 1; attempt <= _options.MaxAttempts; attempt++)
        {
            await PublishAsync();
            _time.Advance(_options.MaxRetryDelay);
        }

        _sender.Fault = _ => new ServiceBusException("bad", ServiceBusFailureReason.GeneralError);
        await PublishAsync();

        Assert.Null((await GetRowAsync(integrationEvent.EventId)).DeadLetteredOnUtc);
    }

    [Fact]
    public async Task Oversized_message_is_dead_lettered_without_blocking_its_project()
    {
        var project = Guid.NewGuid();
        var oversized = TestEvents.TodoCreated(project);
        var next = TestEvents.TodoCreated(project);
        await AddToOutboxAsync(oversized, next);
        _sender.Fits = m => m.MessageId != oversized.EventId.ToString();

        await PublishAsync();

        Assert.Equal([next.EventId], _sender.SentIds);
        Assert.NotNull((await GetRowAsync(oversized.EventId)).DeadLetteredOnUtc);
    }

    [Fact]
    public async Task Cancellation_releases_the_rows_that_were_not_sent()
    {
        await AddToOutboxAsync(Enumerable.Range(0, 20).Select(_ => TestEvents.TodoCreated(Guid.NewGuid())));
        using var stopping = new CancellationTokenSource();
        _sender.AfterSend = stopping.CancelAsync;

        Assert.Equal(10, await RunPublisherAsync(stopping.Token));
        _sender.AfterSend = () => Task.CompletedTask;

        Assert.Equal(10, await PublishAsync());
        Assert.Equal(20, _sender.SentIds.Distinct().Count());
    }

    [Fact]
    public async Task Uncommitted_insert_does_not_block_the_publisher()
    {
        await using var writer = CreateDbContext();
        await using var transaction = await writer.Database.BeginTransactionAsync(Cancellation);
        var uncommitted = TestEvents.TodoCreated(Guid.NewGuid());
        writer.OutboxMessages.Add(OutboxMessage.Create(uncommitted));
        await writer.SaveChangesAsync(Cancellation);

        var committed = TestEvents.TodoCreated(Guid.NewGuid());
        await AddToOutboxAsync(committed);

        await PublishAsync();
        Assert.Equal([committed.EventId], _sender.SentIds);

        await transaction.CommitAsync(Cancellation);
        await PublishAsync();
        Assert.Equal([committed.EventId, uncommitted.EventId], _sender.SentIds);
    }

    [Fact]
    public async Task Saving_an_event_signals_the_publisher()
    {
        var signal = new OutboxSignal();
        await using var dbContext = CreateSignallingDbContext(signal);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(TestEvents.TodoCreated(Guid.NewGuid())));
        await dbContext.SaveChangesAsync(Cancellation);

        Assert.True(await signal.WaitAsync(Cancellation));
    }

    [Fact]
    public async Task Event_saved_in_a_transaction_signals_the_publisher_on_commit()
    {
        var signal = new OutboxSignal();
        await using var dbContext = CreateSignallingDbContext(signal);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(Cancellation);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(TestEvents.TodoCreated(Guid.NewGuid())));
        await dbContext.SaveChangesAsync(Cancellation);
        Assert.False(signal.IsPending);

        await transaction.CommitAsync(Cancellation);

        Assert.True(signal.IsPending);
    }

    [Fact]
    public async Task Cleanup_removes_what_is_past_retention_and_keeps_dead_letters()
    {
        var old = TestEvents.TodoCreated(Guid.NewGuid());
        var deadLettered = TestEvents.TodoCreated(Guid.NewGuid());
        await AddToOutboxAsync(old, deadLettered);
        _sender.Fits = m => m.MessageId != deadLettered.EventId.ToString();
        await PublishAsync();
        await AddInboxMessageAsync(old.EventId);

        _time.Advance(_options.ProcessedRetention + TimeSpan.FromMinutes(1));
        var recent = TestEvents.TodoCreated(Guid.NewGuid());
        var pending = TestEvents.TodoCreated(Guid.NewGuid());
        await AddToOutboxAsync(recent);
        await PublishAsync();
        await AddToOutboxAsync(pending);

        await CleanUpAsync();

        await using var dbContext = CreateDbContext();
        Assert.Equal(
            new[] { deadLettered.EventId, recent.EventId, pending.EventId }.Order(),
            (await dbContext.OutboxMessages.Select(m => m.Id).ToListAsync(Cancellation)).Order());
        Assert.Equal(1, await dbContext.InboxMessages.CountAsync(Cancellation));

        _time.Advance(_options.InboxRetention);
        await CleanUpAsync();
        Assert.Equal(0, await dbContext.InboxMessages.CountAsync(Cancellation));
    }

    [Fact]
    public async Task Health_and_metrics_report_the_backlog()
    {
        var integrationEvent = TestEvents.TodoCreated(Guid.NewGuid()) with { OccurredUtc = _time.GetUtcNow().UtcDateTime };
        await AddToOutboxAsync(integrationEvent);
        var metrics = CreateMetrics();
        var measurements = new Dictionary<string, double>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, l) =>
            {
                if (ReferenceEquals(instrument.Meter.Scope, _services.GetRequiredService<IMeterFactory>()))
                {
                    l.EnableMeasurementEvents(instrument);
                }
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, _, _) => measurements[instrument.Name] = value);
        listener.SetMeasurementEventCallback<double>((instrument, value, _, _) => measurements[instrument.Name] = value);
        listener.Start();

        Assert.Equal(HealthStatus.Healthy, (await CheckHealthAsync()).Status);

        await using (var dbContext = CreateDbContext())
        {
            metrics.RecordBacklog(await CreateStore(dbContext).GetBacklogAsync(Cancellation));
        }

        _time.Advance(_options.LagThreshold + TimeSpan.FromSeconds(1));
        listener.RecordObservableInstruments();

        var health = await CheckHealthAsync();
        Assert.Equal(HealthStatus.Degraded, health.Status);
        Assert.Equal(1, health.Data["depth"]);
        Assert.Equal(1, measurements["skycamp.outbox.depth"]);
        Assert.Equal(61, measurements["skycamp.outbox.oldest_age"]);

        await PublishAsync();
        Assert.Equal(HealthStatus.Healthy, (await CheckHealthAsync()).Status);
        Assert.Equal(1, measurements["skycamp.outbox.published"]);
    }

    public override async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await base.DisposeAsync();
    }

    private ApplicationDbContext CreateSignallingDbContext(OutboxSignal signal) => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlServer(ConnectionString)
        .AddInterceptors(new OutboxSignalInterceptor(signal))
        .Options);

    private Task<int> PublishAsync() => RunPublisherAsync(Cancellation);

    private async Task<int> RunPublisherAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = CreateDbContext();
        var publisher = new OutboxPublisher(
            CreateStore(dbContext),
            _sender,
            Options.Create(_options),
            CreateMetrics(),
            _time,
            NullLogger<OutboxPublisher>.Instance);

        return await publisher.PublishPendingAsync(cancellationToken);
    }

    private OutboxStore CreateStore(ApplicationDbContext dbContext) => new(dbContext, Options.Create(_options), _time);

    private MessagingMetrics CreateMetrics() => new(_services.GetRequiredService<IMeterFactory>(), _time);

    private async Task<HealthCheckResult> CheckHealthAsync()
    {
        await using var dbContext = CreateDbContext();

        return await new OutboxHealthCheck(CreateStore(dbContext), Options.Create(_options), _time)
            .CheckHealthAsync(new HealthCheckContext(), Cancellation);
    }

    private async Task CleanUpAsync()
    {
        await using var dbContext = CreateDbContext();

        await new OutboxCleanupJob(dbContext, Options.Create(_options), _time, NullLogger<OutboxCleanupJob>.Instance)
            .DeleteExpiredMessagesAsync(Cancellation);
    }

    private async Task AddInboxMessageAsync(Guid messageId)
    {
        await using var dbContext = CreateDbContext();
        dbContext.InboxMessages.Add(new InboxMessage { MessageId = messageId, Consumer = "test", ProcessedOnUtc = _time.GetUtcNow().UtcDateTime });
        await dbContext.SaveChangesAsync(Cancellation);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlRawAsync(sql, Cancellation);
    }
}
