using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Notifications;

namespace Skycamp.ApiService.Features.Notifications.UpdateNotificationPreferences;

public sealed record UpdateNotificationPreferencesCommand : ICommand
{
    public string? TimeZoneId { get; init; }
    public required IReadOnlyList<NotificationType> DisabledTypes { get; init; }
}

public sealed class UpdateNotificationPreferencesCommandValidator : AbstractValidator<UpdateNotificationPreferencesCommand>
{
    public UpdateNotificationPreferencesCommandValidator()
    {
        RuleFor(x => x.TimeZoneId)
            .MaximumLength(64)
            .Must(id => TimeZoneInfo.TryFindSystemTimeZoneById(id!, out _))
            .WithMessage("TimeZoneId must be a known time zone")
            .When(x => x.TimeZoneId is not null);

        RuleFor(x => x.DisabledTypes)
            .NotNull();

        RuleForEach(x => x.DisabledTypes)
            .IsInEnum();
    }
}

public sealed class UpdateNotificationPreferencesCommandHandler(ApplicationDbContext dbContext, ICurrentUser currentUser)
    : ICommandHandler<UpdateNotificationPreferencesCommand>
{
    public async Task ExecuteAsync(UpdateNotificationPreferencesCommand command, CancellationToken ct = default)
    {
        var (userId, _) = await currentUser.GetAsync(ct);
        var user = await dbContext.Users.SingleAsync(u => u.Id == userId, ct);
        var stored = await dbContext.NotificationPreferences.Where(p => p.UserId == userId).ToDictionaryAsync(p => p.Type, ct);

        user.TimeZoneId = command.TimeZoneId;

        foreach (var type in Enum.GetValues<NotificationType>())
        {
            if (!stored.TryGetValue(type, out var preference))
            {
                preference = new NotificationPreference { UserId = userId, Type = type };
                dbContext.NotificationPreferences.Add(preference);
            }

            preference.IsEnabled = !command.DisabledTypes.Contains(type);
        }

        await dbContext.SaveChangesAsync(ct);
    }
}
