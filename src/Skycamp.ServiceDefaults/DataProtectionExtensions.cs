using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography.X509Certificates;

namespace Microsoft.Extensions.Hosting;

public static class DataProtectionExtensions
{
    private const string SectionName = "DataProtection";

    // Keys are stored where other processes can read them, so they are encrypted with a certificate. Development works
    // without one. Keys that were stored before a certificate was configured stay readable and unencrypted.
    public static IDataProtectionBuilder ProtectKeysAtRest(this IDataProtectionBuilder dataProtection, IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(SectionName);

        if (section["CertificatePath"] is not { Length: > 0 } path)
        {
            return builder.Environment.IsDevelopment()
                ? dataProtection
                : throw new InvalidOperationException($"{SectionName}:CertificatePath is required outside Development.");
        }

        dataProtection.ProtectKeysWithCertificate(Load(path, section["CertificatePassword"]));

        // After a rotation, existing keys still need the certificate that encrypted them.
        if (section["PreviousCertificatePath"] is { Length: > 0 } previousPath)
        {
            dataProtection.UnprotectKeysWithAnyCertificate(Load(previousPath, section["PreviousCertificatePassword"]));
        }

        return dataProtection;
    }

    private static X509Certificate2 Load(string path, string? password)
    {
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password);

        return certificate.HasPrivateKey
            ? certificate
            : throw new InvalidOperationException($"The certificate in {path} has no private key.");
    }
}
