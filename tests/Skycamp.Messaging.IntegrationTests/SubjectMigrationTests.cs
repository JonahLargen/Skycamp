using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Skycamp.Messaging.IntegrationTests.Infrastructure;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class SubjectMigrationTests(ContainersFixture containers) : DatabaseTest(containers)
{
    public override async ValueTask InitializeAsync()
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync("MyTodosIndex", Cancellation);
    }

    [Fact]
    public async Task Existing_subjects_are_found_by_their_exact_spelling_only()
    {
        await AddLegacyUserAsync("auth0|AbC");

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(Cancellation);

        Assert.True(await dbContext.Users.AnyAsync(u => u.NormalizedUserName == "auth0|AbC", Cancellation));
        Assert.False(await dbContext.Users.AnyAsync(u => u.NormalizedUserName == "auth0|abc", Cancellation));
        Assert.True(await dbContext.Set<IdentityUserLogin<string>>().AnyAsync(l => l.ProviderKey == "auth0|AbC", Cancellation));
        Assert.False(await dbContext.Set<IdentityUserLogin<string>>().AnyAsync(l => l.ProviderKey == "auth0|abc", Cancellation));
    }

    [Fact]
    public async Task Keys_still_reject_duplicates_and_the_migration_can_be_reverted()
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(Cancellation);
        await dbContext.GetService<IMigrator>().MigrateAsync("MyTodosIndex", Cancellation);
        await dbContext.Database.MigrateAsync(Cancellation);
        await AddUserAsync("auth0|AbC");
        await AddUserAsync("auth0|abc");

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => AddUserAsync("auth0|abc"));

        Assert.Contains("UserNameIndex", exception.InnerException!.Message, StringComparison.Ordinal);
    }

    private async Task AddLegacyUserAsync(string subject)
    {
        var id = Guid.NewGuid().ToString("N");

        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO AspNetUsers (Id, UserName, NormalizedUserName, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount, CreatedUtc)
            VALUES ({id}, {subject}, {subject.ToUpperInvariant()}, 0, 0, 0, 0, 0, SYSUTCDATETIME());
            INSERT INTO AspNetUserLogins (LoginProvider, ProviderKey, UserId) VALUES ('auth0', {subject}, {id});
            """,
            Cancellation);
    }
}
