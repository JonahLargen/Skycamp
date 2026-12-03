using Destructurama.Attributed;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.Users.SyncUser;

public sealed record SyncUserCommand : ICommand<SyncUserResult>
{
    public required string LoginProvider { get; init; }

    public required string ProviderKey { get; init; }

    [LogMasked]
    public string? Email { get; init; }

    public bool EmailVerified { get; init; }

    public string? DisplayName { get; init; }

    public string? AvatarUrl { get; init; }
}

public sealed class SyncUserCommandValidator : AbstractValidator<SyncUserCommand>
{
    public SyncUserCommandValidator()
    {
        RuleFor(x => x.LoginProvider)
            .NotEmpty();

        RuleFor(x => x.ProviderKey)
            .NotEmpty();

        RuleFor(x => x.Email)
            .EmailAddress()
            .When(x => !string.IsNullOrEmpty(x.Email));

        RuleFor(x => x.DisplayName)
            .MaximumLength(100)
            .When(x => !string.IsNullOrEmpty(x.DisplayName));

        RuleFor(x => x.AvatarUrl)
            .MaximumLength(256)
            .When(x => !string.IsNullOrEmpty(x.AvatarUrl));
    }
}

public sealed record SyncUserResult
{
    public required string UserId { get; init; }
    public required bool Created { get; init; }
    public required List<string> Roles { get; init; }
}

public sealed class SyncUserCommandHandler(UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : ICommandHandler<SyncUserCommand, SyncUserResult>
{
    public async Task<SyncUserResult> ExecuteAsync(SyncUserCommand command, CancellationToken ct = default)
    {
        var created = false;
        ApplicationUser? user;

        user = await userManager.FindByLoginAsync(command.LoginProvider, command.ProviderKey);

        if (user == null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString("N"),
                UserName = command.ProviderKey,
                Email = command.Email,
                EmailConfirmed = command.EmailVerified,
                DisplayName = command.DisplayName,
                AvatarUrl = command.AvatarUrl,
                CreatedUtc = timeProvider.GetUtcNow().UtcDateTime,
                LastLoginUtc = timeProvider.GetUtcNow().UtcDateTime
            };

            var createResult = await userManager.CreateAsync(user);

            if (!createResult.Succeeded)
            {
                throw new DomainException(UserErrors.SyncFailed);
            }

            var addLoginResult = await userManager.AddLoginAsync(user, new UserLoginInfo(command.LoginProvider, command.ProviderKey, command.LoginProvider));

            if (!addLoginResult.Succeeded)
            {
                throw new DomainException(UserErrors.SyncFailed);
            }

            created = true;
        }
        else
        {
            user.Email = command.Email;
            user.EmailConfirmed = command.EmailVerified;
            user.LastLoginUtc = timeProvider.GetUtcNow().UtcDateTime;
            user.DisplayName = command.DisplayName;
            user.AvatarUrl = command.AvatarUrl;

            var updateResult = await userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                throw new DomainException(UserErrors.SyncFailed);
            }
        }

        var roles = await userManager.GetRolesAsync(user);

        return new SyncUserResult()
        {
            UserId = user.Id,
            Created = created,
            Roles = roles.ToList()
        };
    }
}
