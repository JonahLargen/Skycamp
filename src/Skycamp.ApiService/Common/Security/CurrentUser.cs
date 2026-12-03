using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Common.Security;

public sealed record AppUser(string Id, string? DisplayName);

public interface ICurrentUser
{
    Task<AppUser> GetAsync(CancellationToken ct);
}

public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor, ApplicationDbContext dbContext, ILookupNormalizer normalizer) : ICurrentUser
{
    private AppUser? _user;

    public async Task<AppUser> GetAsync(CancellationToken ct) => _user ??= await FindAsync(ct) ?? throw new DomainException(UserErrors.NotSynced);

    private async Task<AppUser?> FindAsync(CancellationToken ct)
    {
        var userName = normalizer.NormalizeName(httpContextAccessor.HttpContext?.User.GetUserName());

        if (userName is null)
        {
            return null;
        }

        return await dbContext.Users
            .Where(u => u.NormalizedUserName == userName)
            .Select(u => new AppUser(u.Id, u.DisplayName))
            .FirstOrDefaultAsync(ct);
    }
}
