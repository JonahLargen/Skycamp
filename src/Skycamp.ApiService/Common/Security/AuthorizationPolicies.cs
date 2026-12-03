namespace Skycamp.ApiService.Common.Security;

public static class AuthorizationPolicies
{
    public const string UserSync = "UserSync";

    // Granted to the service account of the web app, never to people. Covers syncing users and looking them up by id.
    public const string UserSyncRole = "user-sync";
}
