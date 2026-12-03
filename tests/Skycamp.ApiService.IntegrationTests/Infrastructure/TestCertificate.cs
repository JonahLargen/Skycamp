using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

// Shared by all hosts of a run, because they share the stored keys.
public static class TestCertificate
{
    public static string Path { get; } = Create();

    private static string Create()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Skycamp tests", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "data-protection.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pkcs12));

        return path;
    }
}
