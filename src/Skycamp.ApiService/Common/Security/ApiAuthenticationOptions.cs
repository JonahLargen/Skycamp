using System.ComponentModel.DataAnnotations;

namespace Skycamp.ApiService.Common.Security;

public sealed class ApiAuthenticationOptions
{
    public const string SectionName = "Authentication";

    [Required, Url]
    public string Authority { get; set; } = null!;

    [Required]
    public string Audience { get; set; } = null!;

    [Required]
    public string RoleClaimType { get; set; } = "roles";

    public bool RequireHttpsMetadata { get; set; } = true;
}
