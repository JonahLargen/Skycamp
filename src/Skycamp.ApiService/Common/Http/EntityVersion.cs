using Microsoft.Net.Http.Headers;
using Skycamp.ApiService.Common.Errors;

namespace Skycamp.ApiService.Common.Http;

// The version of an entity as clients see it. It stands alone in listings and starts the ETag of a single resource.
// That ETag also covers data from other tables, such as members, which a change to the entity does not depend on.
public static class EntityVersion
{
    private const char Separator = '.';

    public static string Format(byte[] rowVersion) => Convert.ToHexStringLower(rowVersion);

    public static string FormatETag(string version, string contentHash) => $"\"{version}{Separator}{contentHash}\"";

    public static string FromETag(string opaqueTag) => opaqueTag.Trim('"').Split(Separator, 2)[0];
}

// The state of the entity that a change was based on, taken from If-Match.
public sealed class VersionPrecondition
{
    private readonly string[] _versions;
    private readonly bool _isAny;

    private VersionPrecondition(string[] versions, bool isAny)
    {
        _versions = versions;
        _isAny = isAny;
    }

    public static VersionPrecondition FromIfMatch(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            throw new DomainException(VersionErrors.Required);
        }

        if (!EntityTagHeaderValue.TryParseList([header], out var tags))
        {
            throw new DomainException(VersionErrors.Malformed);
        }

        // If-Match uses the strong comparison, so weak tags never match.
        return new VersionPrecondition(
            [.. tags.Where(t => !t.IsWeak).Select(t => EntityVersion.FromETag(t.Tag.ToString()))],
            tags.Contains(EntityTagHeaderValue.Any));
    }

    // EF compares the loaded row version again when it saves.
    public void Require(byte[] rowVersion)
    {
        if (!_isAny && !_versions.Contains(EntityVersion.Format(rowVersion), StringComparer.Ordinal))
        {
            throw new DomainException(VersionErrors.Mismatch);
        }
    }
}
