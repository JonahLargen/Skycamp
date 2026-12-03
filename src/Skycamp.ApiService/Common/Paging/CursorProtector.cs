using Microsoft.AspNetCore.DataProtection;
using Skycamp.ApiService.Common.Errors;
using System.Security.Cryptography;
using System.Text.Json;

namespace Skycamp.ApiService.Common.Paging;

// Cursors are encrypted and signed, so clients can neither read nor change them. The scope names the list and its
// filters, and a cursor does not open under another scope.
public sealed class CursorProtector(IDataProtectionProvider provider)
{
    public const int MaxLength = 4000;

    public string Protect<TPosition>(string scope, TPosition position) => For(scope).Protect(JsonSerializer.Serialize(position));

    public TPosition? Unprotect<TPosition>(string scope, string? cursor)
        where TPosition : class
    {
        if (cursor is null)
        {
            return null;
        }

        if (cursor.Length > MaxLength)
        {
            throw new DomainException(PagingErrors.InvalidCursor);
        }

        try
        {
            return JsonSerializer.Deserialize<TPosition>(For(scope).Unprotect(cursor));
        }
        catch (CryptographicException)
        {
            throw new DomainException(PagingErrors.InvalidCursor);
        }
    }

    private IDataProtector For(string scope) => provider.CreateProtector("Skycamp.Cursor", scope);
}
