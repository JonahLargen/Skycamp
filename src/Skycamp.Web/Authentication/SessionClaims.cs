using System.Security.Claims;

namespace Skycamp.Web.Authentication;

public static class SessionClaims
{
    public const string AppUserId = "app_user_id";
    public const string SessionKey = "skycamp_session";

    public static string? GetSessionKey(this ClaimsPrincipal principal) => principal.FindFirstValue(SessionKey);
}
