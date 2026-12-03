using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.Users.GetUserById;

public sealed class GetUserByIdEndpoint : ConditionalGetEndpoint<GetUserByIdRequest, GetUserByIdResponse, GetUserByIdQuery, GetUserByIdResult>
{
    public override void Configure()
    {
        Get("/users/{UserId}");
        Version(1);

        Description(b =>
        {
            b.WithName("GetUserByIdV1");
        });

        Policies(AuthorizationPolicies.UserSync);

        Summary(s =>
        {
            s.Summary = "Gets a user by user ID.";
            s.Description = "Retrieves the details of a specific user using their user ID.";
        });
    }

    public override GetUserByIdQuery MapToMessage(GetUserByIdRequest r)
    {
        return new GetUserByIdQuery()
        {
            UserId = r.UserId
        };
    }

    public override GetUserByIdResponse MapFromResult(GetUserByIdResult e)
    {
        return new GetUserByIdResponse()
        {
            Id = e.Id,
            UserName = e.UserName,
            DisplayName = e.DisplayName,
            Email = e.Email,
            AvatarUrl = e.AvatarUrl,
            CreatedUtc = e.CreatedUtc
        };
    }
}

public sealed record GetUserByIdRequest
{
    public string UserId { get; init; } = null!;
}

public sealed record GetUserByIdResponse
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public DateTime CreatedUtc { get; init; }
}
