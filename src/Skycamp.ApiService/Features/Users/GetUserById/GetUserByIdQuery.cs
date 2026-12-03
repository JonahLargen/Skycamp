using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.Users.GetUserById;

public sealed record GetUserByIdQuery : IQuery<GetUserByIdResult>
{
    public required string UserId { get; init; }
}

public sealed class GetUserByIdQueryValidator : AbstractValidator<GetUserByIdQuery>
{
    public GetUserByIdQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}

public sealed record GetUserByIdResult
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public DateTime CreatedUtc { get; init; }
}

public sealed class GetUserByIdQueryHandler(UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<GetUserByIdQuery, GetUserByIdResult>, IQueryHandler<GetUserByIdQuery, GetUserByIdResult>
{
    public override async Task<GetUserByIdResult> ExecuteAsync(GetUserByIdQuery query, CancellationToken ct = default)
    {
        var user = await userManager.Users
            .Where(u => u.Id == query.UserId)
            .Select(u => new GetUserByIdResult
            {
                Id = u.Id,
                UserName = u.UserName,
                DisplayName = u.DisplayName,
                Email = u.Email,
                AvatarUrl = u.AvatarUrl,
                CreatedUtc = u.CreatedUtc
            })
            .FirstOrDefaultAsync(ct);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 404);
        }

        return user;
    }
}
