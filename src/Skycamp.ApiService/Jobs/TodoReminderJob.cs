using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.Notifications;
using System.Globalization;

namespace Skycamp.ApiService.Jobs;

// Reminds assignees of todos due today or tomorrow, by the calendar of their time zone. Each due date of a todo is sent
// to a user once. Runs store one after another, and the unique index on the notification's source backs that up.
public sealed partial class TodoReminderJob(
    ApplicationDbContext dbContext,
    NotificationPusher pusher,
    IOptions<NotificationOptions> options,
    TimeProvider timeProvider,
    ILogger<TodoReminderJob> logger)
{
    private const int BatchSize = 200;

    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(60)]
    public async Task SendDueRemindersAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var utcToday = DateOnly.FromDateTime(now.UtcDateTime);
        var total = 0;

        // Local dates differ from the UTC date by at most one day.
        var (from, to) = (utcToday.AddDays(-1), utcToday.AddDays(2));
        var timeZoneIds = await dbContext.Todos
            .Where(t => !t.IsCompleted && t.PrimaryAssigneeId != null && t.DueDate >= from && t.DueDate <= to)
            .Select(t => t.PrimaryAssignee.TimeZoneId)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var timeZoneId in timeZoneIds)
        {
            var localNow = TimeZoneInfo.ConvertTime(now, Find(timeZoneId));

            if (localNow.Hour >= options.Value.ReminderHour)
            {
                total += await SendAsync(timeZoneId, DateOnly.FromDateTime(localNow.DateTime), cancellationToken);
            }
        }

        LogSent(total);
    }

    private async Task<int> SendAsync(string? timeZoneId, DateOnly today, CancellationToken cancellationToken)
    {
        var tomorrow = today.AddDays(1);
        var total = 0;
        var lastId = Guid.Empty;

        while (true)
        {
            var batch = await dbContext.Todos
                .Where(t => !t.IsCompleted
                    && t.DueDate >= today
                    && t.DueDate <= tomorrow
                    && t.Project.ArchivedUtc == null
                    && t.PrimaryAssigneeId != null
                    && t.PrimaryAssignee.TimeZoneId == timeZoneId
                    && dbContext.ProjectUsers.Any(pu => pu.ProjectId == t.ProjectId && pu.UserId == t.PrimaryAssigneeId)
                    && !dbContext.NotificationPreferences.Any(p => p.UserId == t.PrimaryAssigneeId && p.Type == NotificationType.TodoDueSoon && !p.IsEnabled)
                    && t.Id > lastId)
                .OrderBy(t => t.Id)
                .Take(BatchSize)
                .Select(t => new DueTodo(t.Id, t.PrimaryAssigneeId!, t.Text, t.DueDate!.Value, t.ProjectId, t.Project.WorkspaceId))
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
            {
                return total;
            }

            total += await StoreAsync(batch, cancellationToken);
            lastId = batch[^1].Id;
        }
    }

    private async Task<int> StoreAsync(List<DueTodo> batch, CancellationToken cancellationToken)
    {
        var notifications = await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            // A failed attempt leaves its entities behind.
            dbContext.ChangeTracker.Clear();

            await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

            // Overlapping runs would insert the same keys in different orders and deadlock.
            await dbContext.Database.ExecuteSqlAsync(
                $"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = N'skycamp-todo-reminders', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 50000, N'The reminder lock was not granted.', 1;
                """,
                ct);

            var created = await AddMissingAsync(batch, ct);

            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return created;
        }, cancellationToken);

        dbContext.ChangeTracker.Clear();

        await pusher.PushAsync(notifications, cancellationToken);

        return notifications.Count;
    }

    private async Task<List<Notification>> AddMissingAsync(List<DueTodo> batch, CancellationToken cancellationToken)
    {
        var userIds = batch.Select(t => t.AssigneeId).Distinct().ToList();
        var sources = batch.Select(SourceOf).ToList();
        var sent = await dbContext.Notifications
            .Where(n => userIds.Contains(n.UserId) && sources.Contains(n.Source))
            .Select(n => new { n.UserId, n.Source })
            .ToHashSetAsync(cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var notifications = batch
            .Where(t => !sent.Contains(new { UserId = t.AssigneeId, Source = SourceOf(t) }))
            .Select(t => new Notification
            {
                UserId = t.AssigneeId,
                Type = NotificationType.TodoDueSoon,
                Source = SourceOf(t),
                WorkspaceId = t.WorkspaceId,
                ProjectId = t.ProjectId,
                TodoId = t.Id,
                Subject = t.Text,
                Detail = t.DueDate.ToString("O", CultureInfo.InvariantCulture),
                CreatedUtc = now
            })
            .ToList();

        dbContext.Notifications.AddRange(notifications);

        return notifications;
    }

    private static string SourceOf(DueTodo todo) => $"due:{todo.Id:N}:{todo.DueDate:yyyyMMdd}";

    private static TimeZoneInfo Find(string? id) => id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var timeZone) ? timeZone : TimeZoneInfo.Utc;

    private sealed record DueTodo(Guid Id, string AssigneeId, string Text, DateOnly DueDate, Guid ProjectId, Guid WorkspaceId);

    [LoggerMessage(LogLevel.Information, "Sent {Count} reminders for todos that are due soon")]
    private partial void LogSent(int count);
}
