using System.Globalization;
using System.Text;

namespace Skycamp.ApiService.Common.Boards;

// Ranks are hexadecimal fractions compared ordinally, so a card can go between two others without touching either.
// The first digits form a number that leaves gaps for appending, and further digits are added when a gap is used up.
// Those never end in zero, because nothing fits between "A" and "A0". The AddBoards migration writes the same format.
public static class Rank
{
    public const int MaxLength = 40;

    private const int BaseLength = 8;
    private const string Digits = "0123456789ABCDEF";
    private const long Step = 1024;
    private const long Middle = 0x80000000;
    private const long End = 0x100000000;

    // Returns null when there is no room, in which case the list has to be spread out first.
    public static string? Between(string? before, string? after)
    {
        if (before is null && after is null)
        {
            return Format(Middle);
        }

        if (after is null)
        {
            var next = BaseOf(before!) + Step;

            return next < End ? Format(next) : null;
        }

        if (before is null)
        {
            var previous = BaseOf(after) - Step;

            return previous > 0 ? Format(previous) : null;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(string.CompareOrdinal(before, after), 0, nameof(before));

        return Bisect(before, after);
    }

    // Evenly spaced ranks around the middle. The avoided rank is held by a card that is not part of the list.
    public static IReadOnlyList<string> Spread(int count, string? avoid = null)
    {
        var start = Middle - (count / 2 * Step);
        var offset = avoid is { Length: BaseLength } && (BaseOf(avoid) - start) % Step == 0 ? 1 : 0;

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(start, nameof(count));

        return [.. Enumerable.Range(0, count).Select(i => Format(start + offset + (i * Step)))];
    }

    private static string? Bisect(string before, string after)
    {
        var result = new StringBuilder();
        var isBounded = true;

        for (var i = 0; i < MaxLength; i++)
        {
            var low = DigitAt(before, i);
            var high = isBounded ? DigitAt(after, i) : Digits.Length;

            if (high - low > 1)
            {
                return result.Append(Digits[(low + high) / 2]).ToString().PadRight(BaseLength, '0');
            }

            result.Append(Digits[low]);

            // Already below the upper bound, whatever follows.
            isBounded &= low == high;
        }

        return null;
    }

    private static int DigitAt(string rank, int index) => index < rank.Length ? Digits.IndexOf(rank[index], StringComparison.Ordinal) : 0;

    private static long BaseOf(string rank) => long.Parse(rank.AsSpan(0, BaseLength), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static string Format(long number) => number.ToString("X8", CultureInfo.InvariantCulture);
}
