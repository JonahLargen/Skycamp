using Bunit;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Components.Projects;
using Skycamp.Web.Services;
using Skycamp.Web.Tests.Support;
using System.Net;
using System.Text.Json.Nodes;

namespace Skycamp.Web.Tests.Components;

public sealed class ProjectBoardTests : ComponentTest
{
    private static readonly Guid _projectId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000011");
    private static readonly Guid _cardId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000021");
    private static readonly Guid _otherCardId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000022");
    private static readonly Guid _todoColumnId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000031");
    private static readonly Guid _doneColumnId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000032");

    private static string BoardPath => $"/todomanagement/projects/{_projectId}/board/v1";

    private static string MovePath => $"/todomanagement/todos/{_cardId}/move/v1";

    [Fact]
    public void Move_shows_at_once_and_names_the_neighbors()
    {
        var answer = new TaskCompletionSource();
        OnBoard();
        Api.On(HttpMethod.Post, MovePath, async _ =>
        {
            await answer.Task;
            return FakeApi.Json(new { version = "AAAC", isCompleted = false });
        });
        var board = RenderBoard();

        MenuItem(board, "Move down").Click();

        Assert.Equal(["Second", "First"], Cards(board, 0));
        Assert.Contains("First moved to To do, position 2 of 2.", board.Find("[role=status]").TextContent);
        var request = Api.Requests.Single(r => r.Path == MovePath);
        Assert.Equal("\"AAAB\"", Assert.Single(request.Headers.IfMatch).Tag);
        Assert.Equal(_otherCardId.ToString(), JsonNode.Parse(request.Body!)!["previousTodoId"]!.GetValue<string>());
        Assert.Null(JsonNode.Parse(request.Body!)!["nextTodoId"]);

        answer.SetResult();
    }

    [Fact]
    public void Next_move_is_based_on_the_version_of_the_last_one()
    {
        OnBoard();
        Api.On(HttpMethod.Post, MovePath, _ => FakeApi.Json(new { version = "AAAC", isCompleted = false }));
        var board = RenderBoard();

        MenuItem(board, "Move down").Click();
        MenuItem(board, "Move up").Click();

        board.WaitForAssertion(() => Assert.Equal(
            ["\"AAAB\"", "\"AAAC\""],
            Api.Requests.Where(r => r.Path == MovePath).Select(r => r.Headers.IfMatch.Single().Tag)));
    }

    [Theory]
    [InlineData(HttpStatusCode.PreconditionFailed, "“First” was changed by someone else.")]
    [InlineData(HttpStatusCode.Conflict, "The column is full.")]
    public void Refused_move_is_taken_back(HttpStatusCode status, string message)
    {
        OnBoard();
        Api.On(HttpMethod.Post, MovePath, _ => FakeApi.Problem(status, "The column is full."));
        var board = RenderBoard();

        MenuItem(board, "Move to Done").Click();

        board.WaitForAssertion(() => Assert.Equal(["First", "Second"], Cards(board, 0)));
        Assert.Empty(Cards(board, 1));
        Assert.Equal(message, Assert.Single(ToastTitles));
        Assert.Contains("First was not moved.", board.Find("[role=status]").TextContent);
        Assert.Equal(2, Api.Requests.Count(r => r.Path == BoardPath));
    }

    [Fact]
    public async Task Board_is_loaded_again_when_the_feed_returns()
    {
        await using var server = new FeedServer();
        await using var feed = server.CreateConnection();
        await server.StartAsync();
        await feed.StartAsync(FeedScope.Project(_projectId), Xunit.TestContext.Current.CancellationToken);
        OnBoard();
        var board = RenderBoard(feed: feed);
        Assert.Single(Api.Requests, r => r.Path == BoardPath);

        await server.StopAsync();
        OnBoard(firstText: "Changed meanwhile");
        await server.StartAsync();

        board.WaitForAssertion(() => Assert.Equal(["Changed meanwhile", "Second"], Cards(board, 0)), TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Full_columns_are_not_offered()
    {
        OnBoard(doneLimit: 0);

        Assert.True(MenuItem(RenderBoard(), "Move to Done (full)").HasAttribute("disabled"));
    }

    [Fact]
    public void Viewers_cannot_move_or_manage()
    {
        OnBoard();

        var board = RenderBoard("Viewer");

        Assert.Empty(board.FindAll("[role=menu]"));
        Assert.All(board.FindAll("[data-card-id]"), card => Assert.Equal("false", card.GetAttribute("draggable")));
    }

    [Fact]
    public void Members_move_cards_but_do_not_manage_columns()
    {
        OnBoard();

        var board = RenderBoard("Member");

        Assert.DoesNotContain("Add column", board.Markup);
        Assert.Empty(board.FindAll("[aria-label^='Actions for column']"));
    }

    private static List<string> Cards(IRenderedComponent<ProjectBoard> board, int column) =>
        [.. board.FindAll("[data-column-id]")[column].QuerySelectorAll(".card-title").Select(card => card.TextContent)];

    private static AngleSharp.Dom.IElement MenuItem(IRenderedComponent<ProjectBoard> board, string text) =>
        board.Find($"[data-card-id='{_cardId}']").QuerySelectorAll("[role=menuitem]").Single(item => item.TextContent.Trim() == text);

    private void OnBoard(int? doneLimit = null, string firstText = "First") => Api.On(HttpMethod.Get, BoardPath, new
    {
        columns = new object[]
        {
            new
            {
                id = _todoColumnId,
                version = "AAAB",
                name = "To do",
                cardCount = 2,
                cards = new[]
                {
                    new { id = _cardId, version = "AAAB", text = firstText },
                    new { id = _otherCardId, version = "AAAB", text = "Second" }
                }
            },
            new { id = _doneColumnId, version = "AAAB", name = "Done", isDone = true, wipLimit = doneLimit, cardCount = 0, cards = Array.Empty<object>() }
        }
    });

    private IRenderedComponent<ProjectBoard> RenderBoard(string role = "Owner", FeedConnection? feed = null) => Render<ProjectBoard>(p => p.Add(b => b.Feed, feed).Add(b => b.Project, new ProjectDetails
    {
        Id = _projectId,
        Version = "AAAB",
        Name = "Office Move",
        RoleName = role
    }));
}
