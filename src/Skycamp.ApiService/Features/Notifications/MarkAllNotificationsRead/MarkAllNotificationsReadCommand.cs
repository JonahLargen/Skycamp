using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.Notifications.MarkAllNotificationsRead;

public sealed record MarkAllNotificationsReadCommand : ICommand<MarkAllNotificationsReadResult>;

public sealed record MarkAllNotificationsReadResult(int Count);

public sealed class MarkAllNotificationsReadCommandHandler(ApplicationDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : ICommandHandler<MarkAllNotificationsReadCommand, MarkAllNotificationsReadResult>
{
    public async Task<MarkAllNotificationsReadResult> ExecuteAsync(MarkAllNotificationsReadCommand command, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        return new MarkAllNotificationsReadResult(await dbContext.Notifications
            .Where(n => n.UserId == user.Id && n.ReadUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadUtc, now), ct));
    }
}
