using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace Skycamp.ApiService.Common.Comments;

// A small subset of Markdown: **bold**, *italic*, `code` and web addresses, plus mentions written as @{user id}.
// Everything else is text. The only markup in the output is what is written here, because all input is encoded.
public static partial class CommentMarkup
{
    private static readonly HtmlEncoder _encoder = HtmlEncoder.Create(UnicodeRanges.All);

    public static string Normalize(string body) => body.ReplaceLineEndings("\n").Trim();

    public static bool HasControlCharacters(string body) => body.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'));

    // Mentions in code are found as well, since the author picked a person there too.
    public static IReadOnlyCollection<string> FindMentions(string body) =>
        Mentions.Matches(body).Select(m => m.Groups["user"].Value).ToHashSet(StringComparer.Ordinal);

    public static string ToHtml(string body, IReadOnlyDictionary<string, string> names)
    {
        var html = new StringBuilder();

        foreach (var (index, line) in body.Split('\n').Index())
        {
            if (index > 0)
            {
                html.Append("<br>");
            }

            AppendInline(html, line, names);
        }

        return html.ToString();
    }

    private static void AppendInline(StringBuilder html, string text, IReadOnlyDictionary<string, string> names)
    {
        var position = 0;

        foreach (Match match in Inline.Matches(text))
        {
            html.Append(_encoder.Encode(text[position..match.Index]));
            position = match.Index + match.Length;

            if (match.Groups["code"] is { Success: true } code)
            {
                html.Append("<code>").Append(_encoder.Encode(code.Value)).Append("</code>");
            }
            else if (match.Groups["user"] is { Success: true } user)
            {
                AppendMention(html, match.Value, user.Value, names);
            }
            else if (match.Groups["url"] is { Success: true } url)
            {
                AppendLink(html, url.Value);
            }
            else if (match.Groups["bold"] is { Success: true } bold)
            {
                html.Append("<strong>");
                AppendInline(html, bold.Value, names);
                html.Append("</strong>");
            }
            else
            {
                html.Append("<em>");
                AppendInline(html, match.Groups["italic"].Value, names);
                html.Append("</em>");
            }
        }

        html.Append(_encoder.Encode(text[position..]));
    }

    private static void AppendMention(StringBuilder html, string token, string userId, IReadOnlyDictionary<string, string> names)
    {
        if (names.TryGetValue(userId, out var name))
        {
            html.Append("<span class=\"mention\">@").Append(_encoder.Encode(name)).Append("</span>");
        }
        else
        {
            html.Append(_encoder.Encode(token));
        }
    }

    private static void AppendLink(StringBuilder html, string match)
    {
        // Punctuation after an address usually belongs to the sentence.
        var url = match.TrimEnd('.', ',', ';', ':', '!', '?', ')', '*');
        var rest = match[url.Length..];

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            html.Append("<a href=\"").Append(_encoder.Encode(uri.AbsoluteUri)).Append("\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">")
                .Append(_encoder.Encode(url)).Append("</a>");
        }
        else
        {
            html.Append(_encoder.Encode(url));
        }

        html.Append(_encoder.Encode(rest));
    }

    [GeneratedRegex(@"@\{(?<user>[A-Za-z0-9._@|-]{1,450})\}", RegexOptions.ExplicitCapture)]
    private static partial Regex Mentions { get; }

    [GeneratedRegex(
        @"`(?<code>[^`]+)`|@\{(?<user>[A-Za-z0-9._@|-]{1,450})\}|(?<url>https?://[^\s<>""'`]+)|\*\*(?<bold>[^\s*]([^*]*[^\s*])?)\*\*|\*(?<italic>[^\s*]([^*]*[^\s*])?)\*",
        RegexOptions.ExplicitCapture)]
    private static partial Regex Inline { get; }
}
