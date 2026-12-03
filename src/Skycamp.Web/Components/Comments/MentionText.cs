using Skycamp.Web.Api.Comments;
using Skycamp.Web.Api.Projects;
using System.Text.RegularExpressions;

namespace Skycamp.Web.Components.Comments;

// People write "@Alice Archer" and the API stores "@{user id}".
public static partial class MentionText
{
    public static string Encode(string text, IEnumerable<ProjectMember> people)
    {
        var ids = people
            .Where(person => !string.IsNullOrWhiteSpace(person.DisplayName))
            .DistinctBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(person => person.DisplayName!, person => person.Id, StringComparer.OrdinalIgnoreCase);

        if (ids.Count == 0)
        {
            return text;
        }

        // The longest name first, so that "@Ann Lee" is not taken for a mention of "Ann".
        var names = string.Join('|', ids.Keys.OrderByDescending(name => name.Length).Select(Regex.Escape));

        return Regex.Replace(
            text,
            $@"(?<!\w)@({names})(?!\w)",
            match => $"@{{{ids[match.Groups[1].Value]}}}",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    public static string Decode(string body, IEnumerable<CommentMention> mentions)
    {
        var names = mentions.Where(mention => mention.DisplayName is not null).ToDictionary(mention => mention.UserId, mention => mention.DisplayName);

        return Mention.Replace(body, match => names.TryGetValue(match.Groups[1].Value, out var name) ? $"@{name}" : match.Value);
    }

    [GeneratedRegex(@"@\{([^}]+)\}")]
    private static partial Regex Mention { get; }
}
