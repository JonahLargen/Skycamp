using Bunit;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Components.Projects;
using Skycamp.Web.Tests.Support;
using System.Net;

namespace Skycamp.Web.Tests.Components;

public sealed class ProjectTodosTests : ComponentTest
{
    private static readonly Guid _projectId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000011");
    private static readonly Guid _todoId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000021");

    private static string ListPath => $"/todomanagement/projects/{_projectId}/todos/v1";

    private static string TogglePath => $"/todomanagement/todos/{_todoId}/toggle-complete/v1";

    [Fact]
    public void Todos_are_grouped_under_headings()
    {
        OnList(Todo(), Todo(text: "Later on", due: Today.AddDays(20)), Todo(text: "Some day", due: null));

        var todos = RenderTodos();

        Assert.Equal(["Overdue", "Later", "No due date"], todos.FindAll("h2").Select(h => h.FirstChild!.TextContent.Trim()));
    }

    [Fact]
    public void Completing_shows_at_once_and_continues_from_the_new_version()
    {
        var answer = new TaskCompletionSource();
        OnList(Todo());
        Api.On(HttpMethod.Post, TogglePath, async _ =>
        {
            await answer.Task;
            return FakeApi.Json(new { isCompleted = true });
        });
        var todos = RenderTodos();

        todos.Find("ul input[type=checkbox]").Change(true);
        Assert.True(todos.Find("ul input[type=checkbox]").HasAttribute("checked"));
        Assert.True(todos.Find("ul input[type=checkbox]").HasAttribute("disabled"));

        OnList(Todo(version: "AAAC", isCompleted: true));
        answer.SetResult();
        todos.WaitForAssertion(() => Assert.False(todos.Find("ul input[type=checkbox]").HasAttribute("disabled")));
        Assert.Contains("Book the van completed.", todos.Find("[role=status]").TextContent);

        todos.Find("ul input[type=checkbox]").Change(false);
        todos.WaitForAssertion(() =>
            Assert.Equal("\"AAAC\"", Assert.Single(Api.Requests.Last(r => r.Method == HttpMethod.Post).Headers.IfMatch).Tag));
    }

    [Fact]
    public void Refused_completion_is_taken_back()
    {
        OnList(Todo());
        Api.On(HttpMethod.Post, TogglePath, _ => FakeApi.Problem(HttpStatusCode.Forbidden, "Your role in this project does not allow this."));
        var todos = RenderTodos();

        todos.Find("ul input[type=checkbox]").Change(true);

        todos.WaitForAssertion(() => Assert.False(todos.Find("ul input[type=checkbox]").HasAttribute("checked")));
        Assert.Equal("Your role in this project does not allow this.", Assert.Single(ToastTitles));
    }

    [Fact]
    public void Stale_completion_loads_what_the_other_person_saved()
    {
        OnList(Todo());
        Api.On(HttpMethod.Post, TogglePath, _ => new HttpResponseMessage(HttpStatusCode.PreconditionFailed));
        var todos = RenderTodos();

        OnList(Todo(text: "Book the truck"));
        todos.Find("ul input[type=checkbox]").Change(true);

        todos.WaitForAssertion(() => Assert.Contains("Book the truck", todos.Markup));
        Assert.Contains("changed by someone else", Assert.Single(ToastTitles));
    }

    [Fact]
    public void More_todos_are_appended_from_the_cursor()
    {
        Api.On(HttpMethod.Get, ListPath, request => request.Query.Contains("cursor=next")
            ? FakeApi.Json(new { todos = new[] { Todo(text: "Second page") } })
            : FakeApi.Json(new { todos = new[] { Todo() }, nextCursor = "next" }));
        var todos = RenderTodos();

        todos.FindAll("button").Single(b => b.TextContent.Trim() == "Load more").Click();

        todos.WaitForAssertion(() => Assert.Contains("Second page", todos.Markup));
        Assert.Contains("Book the van", todos.Markup);
        Assert.DoesNotContain("Load more", todos.Markup);
    }

    [Fact]
    public void Mine_only_asks_for_the_signed_in_user()
    {
        OnList();
        var todos = RenderTodos();

        todos.Find("label.check input").Change(true);

        todos.WaitForAssertion(() => Assert.Contains($"assigneeId={UserId}", Api.Requests[^1].Query));
        Assert.Contains("No matching todos", todos.Markup);
    }

    [Fact]
    public void Viewers_see_todos_they_cannot_change()
    {
        OnList(Todo());

        var todos = RenderTodos("Viewer");

        Assert.True(todos.Find("ul input[type=checkbox]").HasAttribute("disabled"));
        Assert.DoesNotContain("Add todo", todos.Markup);
        Assert.Empty(todos.FindAll("[role=menu]"));
    }

    [Fact]
    public void Failed_load_can_be_retried()
    {
        Api.On(HttpMethod.Get, ListPath, _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var todos = RenderTodos();

        OnList(Todo());
        todos.FindAll("button").Single(b => b.TextContent.Trim() == "Try again").Click();

        todos.WaitForAssertion(() => Assert.Contains("Book the van", todos.Markup));
    }

    private static object Todo(string text = "Book the van", string version = "AAAB", bool isCompleted = false) => Todo(text, Today.AddDays(-1), version, isCompleted);

    private static object Todo(string text, DateOnly? due, string version = "AAAB", bool isCompleted = false) => new
    {
        id = text.StartsWith("Book", StringComparison.Ordinal) ? _todoId : Guid.NewGuid(),
        version,
        text,
        dueDate = due,
        isCompleted
    };

    private void OnList(params object[] todos) => Api.On(HttpMethod.Get, ListPath, new { todos });

    private IRenderedComponent<ProjectTodos> RenderTodos(string role = "Member") => Render<ProjectTodos>(p => p.Add(t => t.Project, new ProjectDetails
    {
        Id = _projectId,
        Version = "AAAB",
        Name = "Office Move",
        RoleName = role
    }));
}
