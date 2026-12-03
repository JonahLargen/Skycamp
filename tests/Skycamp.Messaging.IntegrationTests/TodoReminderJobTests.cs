using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Configuration;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.Jobs;
using Skycamp.ApiService.Notifications;
using Skycamp.Messaging.IntegrationTests.Infrastructure;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class TodoReminderJobTests(ContainersFixture containers) : DatabaseTest(containers)
{
    private static readonly DateOnly _today = new(2030, 6, 10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2030, 6, 10, 12, 0, 0, TimeSpan.Zero));
    private ServiceProvider _services = null!;
    private Project _project = null!;
    private BoardColumn _column = null!;
    private BoardColumn _doneColumn = null!;
    private string _assignee = null!;
    private int _todos;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();

        var services = new ServiceCollection().AddLogging().AddSingleton<NotificationPusher>();
        services.AddFeedHub(Containers.RedisConnectionString);
        _services = services.BuildServiceProvider();

        var user = await AddUserAsync("ada");
        _assignee = user.Id;
        _project = await AddProjectAsync(await AddWorkspaceAsync(user), user);

        await using var dbContext = CreateDbContext();
        dbContext.Attach(_project);
        var columns = BoardColumn.CreateDefaults(_project);
        dbContext.AddRange(columns);
        await dbContext.SaveChangesAsync(Cancellation);
        (_column, _doneColumn) = (columns[0], columns[2]);
    }

    [Fact]
    public async Task Todos_due_today_and_tomorrow_are_sent()
    {
        await AddTodoAsync("yesterday", _today.AddDays(-1));
        await AddTodoAsync("today", _today);
        await AddTodoAsync("tomorrow", _today.AddDays(1));
        await AddTodoAsync("later", _today.AddDays(2));
        await AddTodoAsync("undated", null);

        await RunAsync();

        var notifications = await GetAsync();
        Assert.Equal(["today", "tomorrow"], notifications.Select(n => n.Subject).Order());
        Assert.All(notifications, n => Assert.Equal((_assignee, NotificationType.TodoDueSoon), (n.UserId, n.Type)));
        Assert.Contains(notifications, n => n.Detail == "2030-06-10");
    }

    [Fact]
    public async Task Todos_that_need_no_attention_are_left_out()
    {
        await AddTodoAsync("unassigned", _today, t => t.PrimaryAssigneeId = null);
        await AddTodoAsync("done", _today, t => t.Place(_doneColumn, t.Rank, DateTime.UtcNow));
        var departed = await AddUserAsync("departed");
        await AddTodoAsync("departed", _today, t => t.PrimaryAssigneeId = departed.Id);

        await RunAsync();
        Assert.Empty(await GetAsync());

        await AddTodoAsync("archived", _today);
        await using (var dbContext = CreateDbContext())
        {
            await dbContext.Projects.ExecuteUpdateAsync(s => s.SetProperty(p => p.ArchivedUtc, DateTime.UtcNow), Cancellation);
        }

        await RunAsync();
        Assert.Empty(await GetAsync());
    }

    // Noon UTC on the 10th is 2:00 on the 10th in Honolulu and 0:00 on the 11th in Auckland.
    [Theory]
    [InlineData(null, 12, new[] { "10", "11" })]
    [InlineData("Nowhere/Unknown", 12, new[] { "10", "11" })]
    [InlineData("Pacific/Honolulu", 12, new string[0])]
    [InlineData("Pacific/Honolulu", 18, new[] { "10", "11" })]
    [InlineData("Pacific/Auckland", 12, new string[0])]
    [InlineData("Pacific/Auckland", 20, new[] { "11", "12" })]
    [InlineData("Pacific/Kiritimati", 11, new string[0])]
    [InlineData("Pacific/Kiritimati", 18, new[] { "11", "12" })]
    [InlineData("Europe/Berlin", 6, new[] { "10", "11" })]
    [InlineData("Europe/Berlin", 5, new string[0])]
    public async Task Days_follow_the_time_zone_of_the_assignee(string? timeZoneId, int utcHour, string[] expected)
    {
        await SetTimeZoneAsync(timeZoneId);

        for (var day = 8; day <= 14; day++)
        {
            await AddTodoAsync($"{day}", new DateOnly(2030, 6, day));
        }

        var time = new FakeTimeProvider(new DateTimeOffset(2030, 6, 10, utcHour, 0, 0, TimeSpan.Zero));

        await RunAsync(time);

        Assert.Equal(expected, (await GetAsync()).Select(n => n.Subject).Order());
    }

    [Fact]
    public async Task Todo_is_sent_once_per_due_date()
    {
        var id = await AddTodoAsync("Launch", _today.AddDays(1));

        await RunAsync();
        await RunAsync();
        _time.Advance(TimeSpan.FromDays(1));
        await RunAsync();
        Assert.Single(await GetAsync());

        await using (var dbContext = CreateDbContext())
        {
            await dbContext.Todos.Where(t => t.Id == id).ExecuteUpdateAsync(s => s.SetProperty(t => t.DueDate, _today.AddDays(2)), Cancellation);
        }

        await RunAsync();
        Assert.Equal(2, (await GetAsync()).Count);
    }

    [Fact]
    public async Task Overlapping_runs_send_once()
    {
        for (var i = 0; i < 30; i++)
        {
            await AddTodoAsync($"todo {i}", _today);
        }

        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => RunAsync()));

        Assert.Equal(30, (await GetAsync()).Count);
    }

    [Fact]
    public async Task More_todos_than_fit_in_a_batch_are_sent()
    {
        var ranks = Rank.Spread(450);
        await using (var dbContext = CreateDbContext())
        {
            dbContext.AddRange(ranks.Select(rank => NewTodo("todo", _today, rank)));
            await dbContext.SaveChangesAsync(Cancellation);
        }

        await RunAsync();

        Assert.Equal(450, (await GetAsync()).Count);
    }

    [Fact]
    public async Task Disabled_reminders_are_not_sent()
    {
        await AddTodoAsync("Launch", _today);
        await using (var dbContext = CreateDbContext())
        {
            dbContext.NotificationPreferences.Add(new() { UserId = _assignee, Type = NotificationType.TodoDueSoon, IsEnabled = false });
            await dbContext.SaveChangesAsync(Cancellation);
        }

        await RunAsync();

        Assert.Empty(await GetAsync());
    }

    [Fact]
    public async Task Cleanup_deletes_notifications_past_retention()
    {
        var options = new NotificationOptions();
        var now = _time.GetUtcNow().UtcDateTime;
        await using var dbContext = CreateDbContext();
        dbContext.Notifications.Add(new() { UserId = _assignee, Source = "old", Subject = "old", CreatedUtc = now - options.Retention - TimeSpan.FromMinutes(1) });
        dbContext.Notifications.Add(new() { UserId = _assignee, Source = "kept", Subject = "kept", CreatedUtc = now - options.Retention + TimeSpan.FromMinutes(1) });
        await dbContext.SaveChangesAsync(Cancellation);

        await new NotificationCleanupJob(dbContext, Options.Create(options), _time, NullLogger<NotificationCleanupJob>.Instance)
            .DeleteExpiredNotificationsAsync(Cancellation);

        Assert.Equal("kept", Assert.Single(await GetAsync()).Subject);
    }

    public override async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await base.DisposeAsync();
    }

    private async Task RunAsync(TimeProvider? time = null)
    {
        await using var dbContext = CreateDbContext();

        await new TodoReminderJob(
            dbContext,
            _services.GetRequiredService<NotificationPusher>(),
            Options.Create(new NotificationOptions()),
            time ?? _time,
            NullLogger<TodoReminderJob>.Instance).SendDueRemindersAsync(Cancellation);
    }

    private async Task<Guid> AddTodoAsync(string text, DateOnly? dueDate, Action<Todo>? change = null)
    {
        var todo = NewTodo(text, dueDate, Rank.Spread(100)[_todos++]);

        await using var dbContext = CreateDbContext();
        dbContext.Attach(_doneColumn);
        change?.Invoke(todo);
        dbContext.Todos.Add(todo);
        await dbContext.SaveChangesAsync(Cancellation);

        return todo.Id;
    }

    private Todo NewTodo(string text, DateOnly? dueDate, string rank) => new()
    {
        ProjectId = _project.Id,
        ColumnId = _column.Id,
        Rank = rank,
        Text = text,
        DueDate = dueDate,
        PrimaryAssigneeId = _assignee,
        CreateUserId = _assignee
    };

    private async Task SetTimeZoneAsync(string? id)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.TimeZoneId, id), Cancellation);
    }

    private async Task<List<Notification>> GetAsync()
    {
        await using var dbContext = CreateDbContext();

        return await dbContext.Notifications.AsNoTracking().ToListAsync(Cancellation);
    }
}
