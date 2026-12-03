using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.Notifications.GetUnreadNotificationCount;

public sealed record GetUnreadNotificationCountQuery : IQuery<GetUnreadNotificationCountResult>;

public sealed record GetUnreadNotificationCountResult(int Count);

public sealed class GetUnreadNotificationCountQueryHandler(ApplicationDbContext dbContext, ICurrentUser currentUser)
    : IQueryHandler<GetUnreadNotificationCountQuery, GetUnreadNotificationCountResult>
{
    public async Task<GetUnreadNotificationCountResult> ExecuteAsync(GetUnreadNotificationCountQuery query, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);

        return new GetUnreadNotificationCountResult(await dbContext.Notifications.CountAsync(n => n.UserId == user.Id && n.ReadUtc == null, ct));
    }
}
