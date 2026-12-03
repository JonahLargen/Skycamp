using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Authentication;

public sealed class IdentityProviderOptions
{
    public const string SectionName = "Authentication";

    [Required, Url]
    public string Authority { get; set; } = null!;

    [Required]
    public string Audience { get; set; } = null!;

    // Stored with the subject in AspNetUserLogins, so changing it detaches existing users from their logins.
    [Required]
    public string LoginProvider { get; set; } = null!;

    [Required]
    public string ClientId { get; set; } = null!;

    [Required]
    public string ClientSecret { get; set; } = null!;

    [Required]
    public string ServiceClientId { get; set; } = null!;

    [Required]
    public string ServiceClientSecret { get; set; } = null!;

    public string Scope { get; set; } = "openid profile email";

    public bool RequireHttpsMetadata { get; set; } = true;

    [Range(typeof(TimeSpan), "00:05:00", "7.00:00:00")]
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromHours(8);
}
