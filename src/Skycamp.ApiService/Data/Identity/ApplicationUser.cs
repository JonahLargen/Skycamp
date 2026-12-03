using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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

// Subjects of an identity provider are compared exactly.
public sealed class SubjectConfiguration : IEntityTypeConfiguration<ApplicationUser>, IEntityTypeConfiguration<IdentityUserLogin<string>>
{
    private const string Collation = "Latin1_General_100_BIN2";

    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.UserName)
            .UseCollation(Collation);

        builder.Property(u => u.NormalizedUserName)
            .UseCollation(Collation);
    }

    public void Configure(EntityTypeBuilder<IdentityUserLogin<string>> builder)
    {
        builder.Property(l => l.ProviderKey)
            .UseCollation(Collation);
    }
}
