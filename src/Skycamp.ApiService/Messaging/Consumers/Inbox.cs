using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;

namespace Skycamp.ApiService.Messaging;

public static class Inbox
{
    private const int UniqueConstraintViolation = 2627;
    private const int UniqueIndexViolation = 2601;

    public static Task<bool> IsAppliedAsync(this ApplicationDbContext dbContext, Guid eventId, string consumer, CancellationToken cancellationToken)
    {
        return dbContext.InboxMessages.AsNoTracking()
            .AnyAsync(m => m.MessageId == eventId && m.Consumer == consumer, cancellationToken);
    }

    // Saves the consumer's changes together with the inbox record. Returns false when another delivery did so first.
    public static async Task<bool> SaveAppliedAsync(
        this ApplicationDbContext dbContext, Guid eventId, string consumer, DateTime processedOnUtc, CancellationToken cancellationToken)
    {
        dbContext.InboxMessages.Add(new InboxMessage { MessageId = eventId, Consumer = consumer, ProcessedOnUtc = processedOnUtc });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // Any other unique violation is a real failure.
            if (!await dbContext.IsAppliedAsync(eventId, consumer, cancellationToken))
            {
                throw;
            }

            return false;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: UniqueConstraintViolation or UniqueIndexViolation };
}
