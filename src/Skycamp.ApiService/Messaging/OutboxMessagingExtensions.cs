using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Skycamp.ApiService.BackgroundServices;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Notifications;

namespace Skycamp.ApiService.Messaging;

public static class OutboxMessagingExtensions
{
    // Expects a ServiceBusClient and ApplicationDbContext to be registered.
    public static IServiceCollection AddOutboxMessaging(this IServiceCollection services)
    {
        services.AddOptions<OutboxOptions>()
            .BindConfiguration(OutboxOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<NotificationOptions>()
            .BindConfiguration(NotificationOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<MessagingMetrics>();
        services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddMeter(MessagingMetrics.MeterName));
        services.AddHealthChecks().AddCheck<OutboxHealthCheck>("outbox");

        services.AddSingleton(provider => provider.GetRequiredService<ServiceBusClient>().CreateSender(MessagingEntities.OutboxTopic));
        services.AddScoped<OutboxStore>();
        services.AddScoped<OutboxPublisher>();
        services.AddSingleton<OutboxSignal>();
        services.AddSingleton<OutboxSignalInterceptor>();
        services.ConfigureDbContext<ApplicationDbContext>((provider, options) =>
            options.AddInterceptors(provider.GetRequiredService<OutboxSignalInterceptor>()));

        services.AddSingleton(typeof(IntegrationEventDispatcher<,>));
        services.AddScoped<ProjectActivityRecorder>();
        services.AddScoped<FeedBroadcaster>();
        services.AddScoped<NotificationRecorder>();
        services.AddSingleton<NotificationPusher>();

        services.AddHostedService<OutboxSignalListener>();
        services.AddHostedService<OutboxMonitor>();
        services.AddHostedService<FeedSubscriber>();
        services.AddHostedService<ProjectActivitySubscriber>();
        services.AddHostedService<NotificationSubscriber>();

        return services;
    }
}
