using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;
using System.Diagnostics;

namespace Skycamp.ApiService.Messaging;

public sealed partial class ProjectActivityRecorder(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<ProjectActivityRecorder> logger) : IEventConsumer<ProjectEvent>
{
    public const string ConsumerName = "project-activity";

    private const int UniqueConstraintViolation = 2627;
    private const int UniqueIndexViolation = 2601;

    public async Task HandleAsync(ProjectEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (await IsAppliedAsync(integrationEvent.EventId, cancellationToken))
        {
            LogDuplicate(integrationEvent.EventId);
            return;
        }

        dbContext.InboxMessages.Add(new InboxMessage
        {
            MessageId = integrationEvent.EventId,
            Consumer = ConsumerName,
            ProcessedOnUtc = timeProvider.GetUtcNow().UtcDateTime
        });

        // A project or user deleted between these reads and the save fails on the foreign key, and the retry sees the deletion.
        if (await dbContext.Projects.AnyAsync(p => p.Id == integrationEvent.ProjectId, cancellationToken))
        {
            dbContext.ProjectActivities.Add(await CreateActivityAsync(integrationEvent, cancellationToken));
        }
        else
        {
            LogProjectDeleted(integrationEvent.EventId, integrationEvent.ProjectId);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: UniqueConstraintViolation or UniqueIndexViolation })
        {
            // A concurrent delivery of the same message won. Any other unique violation is a real failure.
            if (!await IsAppliedAsync(integrationEvent.EventId, cancellationToken))
            {
                throw;
            }

            LogDuplicate(integrationEvent.EventId);
        }
    }

    private Task<bool> IsAppliedAsync(Guid eventId, CancellationToken cancellationToken)
    {
        return dbContext.InboxMessages.AsNoTracking()
            .AnyAsync(m => m.MessageId == eventId && m.Consumer == ConsumerName, cancellationToken);
    }

    private async Task<ProjectActivity> CreateActivityAsync(ProjectEvent integrationEvent, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .Where(u => u.Id == integrationEvent.ActorUserId)
            .Select(u => new { u.Id, u.AvatarUrl })
            .FirstOrDefaultAsync(cancellationToken);

        var (activityType, text) = Describe(integrationEvent);

        return new ProjectActivity
        {
            ProjectId = integrationEvent.ProjectId,
            ActivityType = activityType,
            Message = text,
            UserId = user?.Id,
            UserDisplayName = integrationEvent.ActorDisplayName,
            UserAvatarUrl = user?.AvatarUrl,
            OccurredUtc = integrationEvent.OccurredUtc
        };
    }

    private static (string ActivityType, string Text) Describe(ProjectEvent integrationEvent) => integrationEvent switch
    {
        ProjectCreatedEventV1 e => ("ProjectCreated", e.ProjectName),
        TodoCreatedEventV1 e => ("TodoCreated", e.Text),
        TodoCompletedEventV1 e => ("TodoCompleted", e.Text),
        TodoUncompletedEventV1 e => ("TodoUncompleted", e.Text),
        TodoTextEditedEventV1 e => ("TodoTextEdited", e.NewText),
        TodoDueDateChangedEventV1 e => ("TodoDueDateChanged", e.Text),
        TodoDeletedEventV1 e => ("TodoDeleted", e.Text),
        _ => throw new UnreachableException($"No activity is defined for {integrationEvent.GetType().Name}.")
    };

    [LoggerMessage(LogLevel.Debug, "Event {EventId} was already recorded")]
    private partial void LogDuplicate(Guid eventId);

    [LoggerMessage(LogLevel.Information, "Event {EventId} belongs to deleted project {ProjectId} and was not recorded")]
    private partial void LogProjectDeleted(Guid eventId, Guid projectId);
}
