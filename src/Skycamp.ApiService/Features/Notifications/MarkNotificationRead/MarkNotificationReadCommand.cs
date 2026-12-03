using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.Notifications.MarkNotificationRead;

public sealed record MarkNotificationReadCommand : ICommand
{
    public required Guid NotificationId { get; init; }
}

public sealed class MarkNotificationReadCommandValidator : AbstractValidator<MarkNotificationReadCommand>
{
    public MarkNotificationReadCommandValidator()
    {
        RuleFor(x => x.NotificationId)
            .NotEmpty();
    }
}

public sealed class MarkNotificationReadCommandHandler(ApplicationDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : ICommandHandler<MarkNotificationReadCommand>
{
    public async Task ExecuteAsync(MarkNotificationReadCommand command, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);

        var notification = await dbContext.Notifications.FirstOrDefaultAsync(n => n.Id == command.NotificationId && n.UserId == user.Id, ct)
            ?? throw new DomainException(NotificationErrors.NotFound);

        notification.ReadUtc ??= timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.SaveChangesAsync(ct);
    }
}
