using Microsoft.AspNetCore.Identity;

namespace Skycamp.ApiService.Common.Security;

// User names are subjects of an identity provider, where names that differ in case are different people.
public sealed class SubjectNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) => name;

    public string? NormalizeEmail(string? email) => email?.Normalize().ToUpperInvariant();
}
