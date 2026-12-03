using CsCheck;
using Skycamp.ApiService.Common.Comments;
using System.Net;
using System.Text.RegularExpressions;

namespace Skycamp.ApiService.Tests.Comments;

public sealed partial class CommentMarkupTests
{
    private static readonly Dictionary<string, string> _names = new(StringComparer.Ordinal) { ["u1"] = "Ada <b>", ["u2"] = "Grace" };

    // Likely to combine into something harmful or to confuse the parser.
    private static readonly string[] _pieces =
    [
        "<script>", "</script>", "<img src=x onerror=alert(1)>", "javascript:alert(1)", "http://", "https://example.test/?a=1&b=2", "https://\"onmouseover=x",
        "**", "*", "`", "@{u1}", "@{u2}", "@{", "}", "\"", "'", "&", "&lt;", "<", ">", "\n", " ", "a", "https://a.test/*b*", "&#x3C;", "\u202E"
    ];

    private static readonly Gen<string> _bodies = Gen.OneOf(Gen.Int[0, _pieces.Length - 1].Select(i => _pieces[i]), Gen.String[0, 5])
        .Array[0, 25]
        .Select(string.Concat);

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("**bold** and *italic*", "<strong>bold</strong> and <em>italic</em>")]
    [InlineData("**bold @{u2}**", "<strong>bold <span class=\"mention\">@Grace</span></strong>")]
    [InlineData("`**code** <b>`", "<code>**code** &lt;b&gt;</code>")]
    [InlineData("2 * 3 * 4", "2 * 3 * 4")]
    [InlineData("a < b && c > d", "a &lt; b &amp;&amp; c &gt; d")]
    [InlineData("one\ntwo", "one<br>two")]
    [InlineData("<b>raw</b>", "&lt;b&gt;raw&lt;/b&gt;")]
    [InlineData("@{u1}", "<span class=\"mention\">@Ada &lt;b&gt;</span>")]
    [InlineData("@{gone}", "@{gone}")]
    [InlineData("javascript:alert(1)", "javascript:alert(1)")]
    [InlineData("see https://a.test/x.", "see <a href=\"https://a.test/x\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">https://a.test/x</a>.")]
    [InlineData("https://a.test/?q=\"x", "<a href=\"https://a.test/?q=\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">https://a.test/?q=</a>&quot;x")]
    public void Body_is_rendered(string body, string expected)
    {
        Assert.Equal(expected, CommentMarkup.ToHtml(body, _names));
    }

    [Fact]
    public void Output_contains_no_markup_but_the_known_tags()
    {
        _bodies.Sample(body =>
        {
            var rest = AllowedTags.Replace(CommentMarkup.ToHtml(body, _names), "");

            Assert.DoesNotContain('<', rest);
            Assert.DoesNotContain('>', rest);
            Assert.DoesNotContain('"', rest);
        });
    }

    [Fact]
    public void Tags_are_balanced()
    {
        _bodies.Sample(body =>
        {
            var open = new Stack<string>();

            foreach (Match tag in Tags.Matches(CommentMarkup.ToHtml(body, _names)))
            {
                if (tag.Value.StartsWith("</", StringComparison.Ordinal))
                {
                    Assert.Equal(open.Pop(), tag.Groups["name"].Value);
                }
                else if (tag.Groups["name"].Value != "br")
                {
                    open.Push(tag.Groups["name"].Value);
                }
            }

            Assert.Empty(open);
        });
    }

    [Fact]
    public void Text_without_markup_characters_is_unchanged()
    {
        Gen.Char.AlphaNumeric.Array[0, 200].Select(c => new string(c)).Where(t => !t.Contains("http", StringComparison.Ordinal)).Sample(text =>
            Assert.Equal(text, WebUtility.HtmlDecode(CommentMarkup.ToHtml(text, _names))));
    }

    [Fact]
    public void Mentions_are_found_once()
    {
        Assert.Equal(["u1", "auth0|x-1"], CommentMarkup.FindMentions("@{u1} @{auth0|x-1} @{u1} @{} @{a b} @u3"));
    }

    [GeneratedRegex("<(?:/?(?:strong|em|code)|br|/a|/span|span class=\"mention\"|a href=\"https?://[^\"<>]*\" rel=\"noopener noreferrer nofollow\" target=\"_blank\")>")]
    private static partial Regex AllowedTags { get; }

    [GeneratedRegex("</?(?<name>[a-z]+)[^>]*>")]
    private static partial Regex Tags { get; }
}
