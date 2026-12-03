using Destructurama.Attributed;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.Users.SyncUser;

public sealed class SyncUserEndpoint : MessageEndpoint<SyncUserRequest, SyncUserResponse, SyncUserCommand, SyncUserResult>
{
    public override void Configure()
    {
        Post("/users/sync");
        Version(1);

        Description(b =>
        {
            b.ExcludeFromDescription();
            b.WithName("SyncUserV1");
        });

        Policies(AuthorizationPolicies.UserSync);

        Summary(s =>
        {
            s.Summary = "Synchronize user data";
            s.Description = "Synchronizes user data between systems.";
        });
    }

    public override SyncUserResponse MapFromResult(SyncUserResult e)
    {
        return new SyncUserResponse
        {
            UserId = e.UserId,
            Created = e.Created,
            Roles = e.Roles
        };
    }

    public override SyncUserCommand MapToMessage(SyncUserRequest r)
    {
        return new SyncUserCommand
        {
            LoginProvider = r.LoginProvider,
            ProviderKey = r.ProviderKey,
            Email = r.Email,
            EmailVerified = r.EmailVerified,
            DisplayName = r.DisplayName,
            AvatarUrl = r.AvatarUrl
        };
    }
}

public sealed class SyncUserRequest
{
    public required string LoginProvider { get; init; }

    public required string ProviderKey { get; init; }

    [LogMasked]
    public string? Email { get; init; }

    public bool EmailVerified { get; init; }

    public string? DisplayName { get; init; }

    public string? AvatarUrl { get; init; }
}

public sealed class SyncUserResponse
{
    public required string UserId { get; init; }
    public required bool Created { get; init; }
    public required List<string> Roles { get; init; }
}
