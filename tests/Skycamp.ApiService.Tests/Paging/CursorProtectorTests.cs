using CsCheck;
using Microsoft.AspNetCore.DataProtection;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Paging;

namespace Skycamp.ApiService.Tests.Paging;

public sealed class CursorProtectorTests
{
    private static readonly Gen<Position> _positions = Gen.Select(
        Gen.String[0, 500],
        Gen.DateTime.Select(d => DateTime.SpecifyKind(d, DateTimeKind.Utc)),
        Gen.Guid,
        Gen.Bool,
        (text, at, id, flag) => new Position(text, at, id, flag));

    private readonly CursorProtector _cursors = new(new EphemeralDataProtectionProvider());

    [Fact]
    public void Position_survives_the_round_trip()
    {
        Gen.Select(Gen.String[1, 50], _positions).Where((scope, position) => IsWellFormed(scope) && IsWellFormed(position.Text)).Sample((scope, position) =>
            Assert.Equal(position, _cursors.Unprotect<Position>(scope, _cursors.Protect(scope, position))));
    }

    [Fact]
    public void Cursor_is_safe_in_a_query_string()
    {
        _positions.Sample(position => Assert.Matches("^[A-Za-z0-9_-]+$", _cursors.Protect("scope", position)));
    }

    [Fact]
    public void Changed_cursor_is_refused()
    {
        Gen.Select(_positions, Gen.Int[0, int.MaxValue], Gen.Char.AlphaNumeric).Sample((position, at, replacement) =>
        {
            var cursor = _cursors.Protect("scope", position).ToCharArray();
            // The last character carries padding bits, which the decoder may ignore.
            var index = at % (cursor.Length - 1);

            if (cursor[index] == replacement)
            {
                return;
            }

            cursor[index] = replacement;

            AssertRefused("scope", new string(cursor));
        });
    }

    [Fact]
    public void Cursor_of_another_scope_is_refused()
    {
        Gen.Select(_positions, Gen.String.AlphaNumeric, Gen.String.AlphaNumeric)
            .Where((_, scope, other) => scope != other)
            .Sample((position, scope, other) => AssertRefused(other, _cursors.Protect(scope, position)));
    }

    [Fact]
    public void Arbitrary_text_is_refused()
    {
        Gen.String[0, 200].Sample(text => AssertRefused("scope", text));
    }

    private void AssertRefused(string scope, string cursor)
    {
        var exception = Assert.Throws<DomainException>(() => _cursors.Unprotect<Position>(scope, cursor));

        Assert.Equal(PagingErrors.InvalidCursor, exception.Error);
    }

    // Lone surrogates cannot be stored in JSON. SQL Server columns do not produce them for valid input.
    private static bool IsWellFormed(string text) => !text.Any(char.IsSurrogate);

    private sealed record Position(string Text, DateTime At, Guid Id, bool Flag);
}
