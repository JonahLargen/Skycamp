using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.ApiService.Data.Identity;

public class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public string? DisplayName { get; set; }

    [MaxLength(256)]
    public string? AvatarUrl { get; set; }

    // UTC when empty.
    [MaxLength(64)]
    public string? TimeZoneId { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastLoginUtc { get; set; }
}
