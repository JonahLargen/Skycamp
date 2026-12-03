using System.Security.Claims;

namespace Skycamp.ApiService.Common.Security;

public static class ClaimsPrincipalExtensions
{
    public static string? GetUserName(this ClaimsPrincipal user)
    {
        return user.FindFirstValue("sub");
    }
}
