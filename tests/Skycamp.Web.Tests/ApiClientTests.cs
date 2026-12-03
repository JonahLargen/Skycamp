using Skycamp.Web.Api;
using Skycamp.Web.Api.Activities;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Api.Workspaces;
using Skycamp.Web.Services;
using Skycamp.Web.Tests.Support;
using System.Net;
using System.Text;

namespace Skycamp.Web.Tests;

public sealed class ApiClientTests : IDisposable
{
    private const string ProblemJson = "application/problem+json";

    private static readonly Guid _id = Guid.Parse("7f0d1c00-0000-4000-8000-000000000001");

    private readonly FakeApi _api = new();

    public void Dispose() => _api.Dispose();

    [Theory]
    [InlineData("""{"title":"Conflict","detail":"The project is archived."}""", ProblemJson, "The project is archived.")]
    [InlineData("""{"title":"Not Found"}""", ProblemJson, "Not Found")]
    [InlineData("""{"detail":"One or more fields are invalid.","errors":{"name":["Name is required."],"text":["Text is too long."]}}""", ProblemJson, "Name is required. Text is too long.")]
    [InlineData("not json", ProblemJson, "Bad Request")]
    [InlineData("<html></html>", "text/html", "Bad Request")]
    [InlineData("", "text/plain", "Bad Request")]
    public async Task Failure_becomes_a_readable_message(string body, string contentType, string expected)
    {
        OnArchive(_ => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(body, Encoding.UTF8, contentType) });

        var result = await ArchiveAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ApiErrorKind.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, ApiErrorKind.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, ApiErrorKind.NotFound)]
    [InlineData(HttpStatusCode.Conflict, ApiErrorKind.Invalid)]
    [InlineData(HttpStatusCode.PreconditionFailed, ApiErrorKind.Stale)]
    [InlineData(HttpStatusCode.TooManyRequests, ApiErrorKind.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, ApiErrorKind.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ApiErrorKind.Unavailable)]
    public async Task Status_decides_the_kind_of_error(HttpStatusCode status, ApiErrorKind expected)
    {
        OnArchive(_ => new HttpResponseMessage(status));

        Assert.Equal(expected, (await ArchiveAsync()).Error?.Kind);
    }

    [Fact]
    public async Task Server_errors_do_not_leak_their_details()
    {
        OnArchive(_ => FakeApi.Problem(HttpStatusCode.InternalServerError, "Login failed for user 'sa'."));

        Assert.DoesNotContain("sa", (await ArchiveAsync()).Error!.Message.Split(' '));
    }

    [Fact]
    public async Task Unreachable_api_is_a_result()
    {
        OnArchive(_ => throw new HttpRequestException("No connection could be made."));

        Assert.Equal(ApiErrorKind.Unavailable, (await ArchiveAsync()).Error?.Kind);
    }

    [Fact]
    public async Task Timeout_is_a_result()
    {
        OnArchive(_ => throw new TaskCanceledException("The request timed out."));

        Assert.Equal(ApiErrorKind.Unavailable, (await ArchiveAsync()).Error?.Kind);
    }

    [Fact]
    public async Task Cancellation_by_the_caller_is_not_a_result()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new ProjectsApiClient(_api.CreateClient()).ArchiveAsync(_id, _id, cancelled.Token));
    }

    [Fact]
    public async Task Unreadable_answer_is_a_result()
    {
        _api.On(HttpMethod.Get, "/projectmanagement/workspaces/v1", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{", Encoding.UTF8, "application/json")
        });

        var result = await new WorkspacesApiClient(_api.CreateClient()).ListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ApiErrorKind.Unexpected, result.Error?.Kind);
    }

    [Fact]
    public async Task Create_sends_an_idempotency_key()
    {
        _api.On(HttpMethod.Post, "/projectmanagement/workspaces/v1", new { id = _id });

        var result = await new WorkspacesApiClient(_api.CreateClient()).CreateAsync(
            new WorkspaceRequest("Studio", null),
            TestContext.Current.CancellationToken);

        Assert.Equal(_id, result.Data?.Id);
        Assert.True(Guid.TryParse(Assert.Single(_api.Requests).Headers.GetValues("Idempotency-Key").Single(), out _));
    }

    [Fact]
    public async Task Change_names_the_version_it_is_based_on()
    {
        var path = $"/todomanagement/todos/{_id}/v1";
        _api.On(HttpMethod.Delete, path, _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        var result = await new TodosApiClient(_api.CreateClient()).DeleteAsync(_id, "AAAB", TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("\"AAAB\"", Assert.Single(Assert.Single(_api.Requests).Headers.IfMatch).Tag);
    }

    [Fact]
    public async Task Project_filters_become_query_parameters()
    {
        _api.On(HttpMethod.Get, $"/projectmanagement/workspaces/{_id}/projects/v1", new { projects = Array.Empty<object>() });

        await new ProjectsApiClient(_api.CreateClient()).ListAsync(
            _id,
            new ProjectQuery { FavoritesOnly = true, Search = " a&b ", Sort = ProjectSort.LastUpdated },
            TestContext.Current.CancellationToken);

        Assert.Equal("?status=Active&isFavorite=true&search=a%26b&sort=LastUpdated&order=Desc", Assert.Single(_api.Requests).Query);
    }

    [Fact]
    public async Task Listings_are_followed_to_the_last_page()
    {
        _api.On(HttpMethod.Get, "/projectmanagement/workspaces/v1", request => request.Query switch
        {
            "" => Workspaces("First", "a+b"),
            "?cursor=a%2Bb" => Workspaces("Second", null),
            _ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        });

        var result = await new WorkspacesApiClient(_api.CreateClient()).ListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["First", "Second"], result.Data!.Select(workspace => workspace.Name));

        static HttpResponseMessage Workspaces(string name, string? nextCursor) =>
            FakeApi.Json(new { workspaces = new[] { new { id = _id, version = "AAAB", name, roleName = "Owner" } }, nextCursor });
    }

    [Fact]
    public async Task Dashboard_asks_once_for_the_todos_of_all_projects()
    {
        var today = new DateOnly(2026, 12, 3);
        _api.On(HttpMethod.Get, $"/projectmanagement/workspaces/{_id}/projects/v1", new { projects = Array.Empty<object>() });
        _api.On(HttpMethod.Get, $"/todomanagement/workspaces/{_id}/my-todos/v1", new
        {
            todos = new[] { new { id = _id, version = "AAAB", projectId = _id, projectName = "Office Move", projectRoleName = "Member", text = "Book the van", dueDate = today } }
        });
        var projects = new ProjectsApiClient(_api.CreateClient());
        var loader = new DashboardLoader(
            projects,
            new TodosApiClient(_api.CreateClient()),
            new RecentActivityLoader(projects, new ActivitiesApiClient(_api.CreateClient())));

        var result = await loader.LoadAsync(_id, today, TestContext.Current.CancellationToken);

        var item = Assert.Single(result.Data!.Todos);
        Assert.Equal(("Office Move", "Book the van", today), (item.ProjectName, item.Todo.Text, item.Todo.DueDate));
        Assert.Equal("?status=Open&dueTo=2026-12-10&limit=100", Assert.Single(_api.Requests, r => r.Path.Contains("todos")).Query);
    }

    [Fact]
    public async Task Todo_is_found_by_its_text_in_one_request()
    {
        OnTodos(_ => Page(_id, "Book the van"));

        var result = await FindAsync("Book the van");

        Assert.Equal("Book the van", result.Data?.Text);
        Assert.Contains("search=Book%20the%20van", Assert.Single(_api.Requests).Query);
    }

    [Fact]
    public async Task Renamed_todo_is_found_on_a_later_page()
    {
        OnTodos(request => request.Query switch
        {
            var query when query.Contains("search=") => Page(null, null),
            var query when query.Contains("cursor=next") => Page(_id, "Book the truck"),
            _ => Page(Guid.Empty, "Something else", "next")
        });

        Assert.Equal("Book the truck", (await FindAsync("Book the van")).Data?.Text);
    }

    [Fact]
    public async Task Deleted_todo_is_reported_as_missing()
    {
        OnTodos(_ => Page(null, null));

        Assert.Equal(ApiErrorKind.NotFound, (await FindAsync("Book the van")).Error?.Kind);
    }

    private static HttpResponseMessage Page(Guid? id, string? text, string? nextCursor = null) => FakeApi.Json(new
    {
        todos = id is null ? [] : new[] { new { id, version = "AAAB", text } },
        nextCursor
    });

    private void OnTodos(Func<SentRequest, HttpResponseMessage> answer) =>
        _api.On(HttpMethod.Get, $"/todomanagement/projects/{_id}/todos/v1", answer);

    private void OnArchive(Func<SentRequest, HttpResponseMessage> answer) =>
        _api.On(HttpMethod.Post, $"/projectmanagement/workspaces/{_id}/projects/{_id}/archive/v1", answer);

    private Task<ApiResult> ArchiveAsync() =>
        new ProjectsApiClient(_api.CreateClient()).ArchiveAsync(_id, _id, TestContext.Current.CancellationToken);

    private Task<ApiResult<TodoItem>> FindAsync(string lastKnownText) =>
        new TodosApiClient(_api.CreateClient()).FindAsync(_id, _id, lastKnownText, TestContext.Current.CancellationToken);
}
