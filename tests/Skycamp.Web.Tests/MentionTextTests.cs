using Skycamp.Web.Api.Comments;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Components.Comments;

namespace Skycamp.Web.Tests;

public sealed class MentionTextTests
{
    private static readonly ProjectMember[] _people =
    [
        Person("1", "Ann"),
        Person("2", "Ann Lee"),
        Person("3", "Bob (Design)"),
        Person("4", null)
    ];

    [Theory]
    [InlineData("Hi @Ann!", "Hi @{1}!")]
    [InlineData("Hi @Ann Lee, hi @Ann", "Hi @{2}, hi @{1}")]
    [InlineData("hi @ann lee", "hi @{2}")]
    [InlineData("@Bob (Design) please", "@{3} please")]
    [InlineData("mail ann@Ann.example", "mail ann@Ann.example")]
    [InlineData("@Anna", "@Anna")]
    [InlineData("@Nobody", "@Nobody")]
    public void Names_become_ids(string text, string expected)
    {
        Assert.Equal(expected, MentionText.Encode(text, _people));
    }

    [Fact]
    public void Ids_become_names_and_unknown_ones_stay()
    {
        Assert.Equal("Hi @Ann Lee and @{9}", MentionText.Decode("Hi @{2} and @{9}", [new CommentMention("2", "Ann Lee"), new CommentMention("9", null)]));
    }

    private static ProjectMember Person(string id, string? name) => new() { Id = id, DisplayName = name, RoleName = "Member" };
}
