using Skycamp.Web.Authentication;
using System.Security.Claims;

namespace Skycamp.Web.Tests;

public sealed class UserSyncEventsTests
{
    [Fact]
    public void Profile_beyond_the_limits_of_the_api_is_cut_to_fit()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("name", new string('n', 101)),
            new Claim("picture", $"https://pictures.test/{new string('p', 256)}"),
            new Claim("email_verified", "true")
        ]);

        var request = UserSyncEvents.CreateRequest(identity, "subject", "keycloak");

        Assert.Equal(new string('n', 100), request.DisplayName);
        Assert.Null(request.AvatarUrl);
        Assert.True(request.EmailVerified);
    }
}
