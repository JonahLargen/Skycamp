using Skycamp.ApiService.Data.Identity;

namespace Skycamp.MigrationService;

// Mirrors the users in src/Skycamp.AppHost/Keycloak/skycamp-realm.json.
public static class DevelopmentUsers
{
    public const string LoginProvider = "keycloak";

    public static readonly DevelopmentUser Alice = new("3b1f7e52-6d0c-4c1e-9a53-0f6f4f6b0a01", "alice@skycamp.example", "Alice Archer");
    public static readonly DevelopmentUser Bob = new("3b1f7e52-6d0c-4c1e-9a53-0f6f4f6b0a02", "bob@skycamp.example", "Bob Bennett");
    public static readonly DevelopmentUser Carol = new("3b1f7e52-6d0c-4c1e-9a53-0f6f4f6b0a03", "carol@skycamp.example", "Carol Castillo");

    public static readonly DevelopmentUser Admin = new("3b1f7e52-6d0c-4c1e-9a53-0f6f4f6b0a04", "admin@skycamp.example", "Ada Admin");

    public static IReadOnlyList<DevelopmentUser> All { get; } = [Alice, Bob, Carol, Admin];
}

public sealed record DevelopmentUser(string Subject, string Email, string DisplayName)
{
    // Same shape as the user that the API creates on the first sign-in.
    public ApplicationUser ToApplicationUser(DateTime createdUtc) => new()
    {
        Id = Guid.Parse(Subject).ToString("N"),
        UserName = Subject,
        NormalizedUserName = Subject.ToUpperInvariant(),
        Email = Email,
        NormalizedEmail = Email.ToUpperInvariant(),
        EmailConfirmed = true,
        DisplayName = DisplayName,
        CreatedUtc = createdUtc
    };
}
