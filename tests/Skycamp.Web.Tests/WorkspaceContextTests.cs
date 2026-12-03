using Microsoft.Extensions.DependencyInjection;
using Skycamp.Web.Api;
using Skycamp.Web.Services;
using Skycamp.Web.Tests.Support;
using System.Net;

namespace Skycamp.Web.Tests;

public sealed class WorkspaceContextTests : ComponentTest
{
    private static readonly Guid _facilities = Guid.Parse("7f0d1c00-0000-4000-8000-000000000002");
    private static readonly Guid _studio = Guid.Parse("7f0d1c00-0000-4000-8000-000000000001");

    private WorkspaceContext Context => Services.GetRequiredService<WorkspaceContext>();

    [Fact]
    public async Task First_workspace_by_name_is_shown_until_one_is_selected()
    {
        OnWorkspaces();

        await Context.EnsureLoadedAsync();
        Assert.Equal("Facilities", Context.Current?.Name);

        var changes = 0;
        Context.Changed += () => changes++;
        await Context.SelectAsync(_studio);

        Assert.Equal("Product Studio", Context.Current?.Name);
        Assert.Equal(1, changes);
        Assert.Equal(_studio, Assert.Single(JSInterop.Invocations["skycamp.rememberWorkspace"]).Arguments[0]);
    }

    [Fact]
    public async Task Remembered_workspace_that_is_gone_is_ignored()
    {
        OnWorkspaces();
        Services.GetRequiredService<BrowserState>().WorkspaceId = Guid.NewGuid();

        await Context.EnsureLoadedAsync();

        Assert.Equal("Facilities", Context.Current?.Name);
    }

    [Fact]
    public async Task Shell_and_page_share_one_request()
    {
        var answer = new TaskCompletionSource();
        Api.On(HttpMethod.Get, "/projectmanagement/workspaces/v1", async _ =>
        {
            await answer.Task;
            return FakeApi.Json(new { workspaces = Array.Empty<object>() });
        });

        var shell = Context.EnsureLoadedAsync();
        var page = Context.EnsureLoadedAsync();
        answer.SetResult();
        await Task.WhenAll(shell, page);

        Assert.Single(Api.Requests);
    }

    [Fact]
    public async Task Failed_load_is_retried()
    {
        Api.On(HttpMethod.Get, "/projectmanagement/workspaces/v1", _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        await Context.EnsureLoadedAsync();
        Assert.Equal(ApiErrorKind.Unavailable, Context.Error?.Kind);

        OnWorkspaces();
        await Context.EnsureLoadedAsync();

        Assert.Null(Context.Error);
        Assert.NotNull(Context.Current);
    }

    private void OnWorkspaces() => Api.On(HttpMethod.Get, "/projectmanagement/workspaces/v1", new
    {
        workspaces = new[]
        {
            new { id = _studio, version = "AAAB", name = "Product Studio", roleName = "Owner" },
            new { id = _facilities, version = "AAAB", name = "Facilities", roleName = "Member" }
        }
    });
}
