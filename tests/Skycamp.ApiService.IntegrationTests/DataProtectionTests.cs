using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skycamp.ApiService.IntegrationTests.Infrastructure;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class DataProtectionTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Stored_keys_are_encrypted_and_shared_between_hosts()
    {
        await using var other = Fixture.CreateFactory();
        var payload = Protector(Fixture.Factory).Protect("secret");

        Assert.Equal("secret", Protector(other).Unprotect(payload));

        await using var db = Fixture.CreateDbContext();
        var keys = await db.DataProtectionKeys.Select(k => k.Xml).ToListAsync(Ct);
        Assert.NotEmpty(keys);
        Assert.All(keys, xml =>
        {
            Assert.Contains("EncryptedData", xml);
            Assert.DoesNotContain("<masterKey", xml);
        });
    }

    [Fact]
    public async Task Host_does_not_start_without_a_certificate_outside_development()
    {
        await using var factory = Fixture.CreateFactory(settings: new() { ["DataProtection:CertificatePath"] = "" });

        var exception = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("DataProtection:CertificatePath", exception.Message);
    }

    private static IDataProtector Protector(ApiFactory factory) =>
        factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
}
