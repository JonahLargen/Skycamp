using Hangfire;
using Skycamp.ApiService.Jobs;
using Skycamp.ApiService.Messaging;

namespace Skycamp.ApiService.Configuration;

public static class BackgroundJobExtensions
{
    private const string DashboardPolicy = "HangfireDashboard";

    public static IHostApplicationBuilder AddBackgroundJobs(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHangfire(configuration => configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(builder.Configuration.GetConnectionString("sqldb")));
        builder.Services.AddHangfireServer(ConfigureServer);

        var hasSignIn = builder.AddDashboardSignIn(OperationsExtensions.DashboardPath);

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(DashboardPolicy, policy =>
            {
                policy.RequireRole("Admin");

                if (hasSignIn)
                {
                    policy.AddAuthenticationSchemes(DashboardSignInExtensions.CookieScheme);
                }
            });

        return builder;
    }

    // Recurring jobs cannot run more often than the scheduler looks for them, and the outbox is swept every 5 seconds.
    public static void ConfigureServer(BackgroundJobServerOptions options) => options.SchedulePollingInterval = TimeSpan.FromSeconds(5);

    public static IHostApplicationBuilder AddMessaging(this IHostApplicationBuilder builder)
    {
        builder.AddAzureServiceBusClient(connectionName: "messaging");

        builder.Services.AddOutboxMessaging();

        return builder;
    }

    public static WebApplication UseBackgroundJobs(this WebApplication app)
    {
        app.MapHangfireDashboardWithAuthorizationPolicy(DashboardPolicy)
            .DisableRequestTimeout();

        var jobs = app.Services.GetRequiredService<IRecurringJobManager>();

        jobs.AddOrUpdate<OutboxPublisherJob>(
            "OutboxPublisherJob",
            job => job.PublishUnprocessedMessagesAsync(CancellationToken.None),
            "*/5 * * * * *");

        jobs.AddOrUpdate<OutboxCleanupJob>(
            "OutboxCleanupJob",
            job => job.DeleteExpiredMessagesAsync(CancellationToken.None),
            Cron.Hourly());

        jobs.AddOrUpdate<IdempotencyCleanupJob>(
            "IdempotencyCleanupJob",
            job => job.DeleteExpiredRequestsAsync(CancellationToken.None),
            Cron.Hourly());

        jobs.AddOrUpdate<TodoReminderJob>(
            "TodoReminderJob",
            job => job.SendDueRemindersAsync(CancellationToken.None),
            "*/15 * * * *");

        jobs.AddOrUpdate<NotificationCleanupJob>(
            "NotificationCleanupJob",
            job => job.DeleteExpiredNotificationsAsync(CancellationToken.None),
            Cron.Daily());

        return app;
    }
}
