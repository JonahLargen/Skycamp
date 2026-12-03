using Microsoft.Playwright;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using static Microsoft.Playwright.Assertions;

namespace Skycamp.EndToEndTests;

[Collection("Skycamp")]
[Trait("Category", "EndToEnd")]
public sealed class TodoTests(SkycampFixture fixture) : BrowserTest(fixture)
{
    [Fact]
    public async Task Todo_is_added_completed_and_found_under_completed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var projectId = await CreateProjectAsync(api, $"Project {Guid.NewGuid():N}", cancellationToken);

        await SignInAsync("alice");
        await Page.GotoAsync($"/projects/{projectId}/todos");
        await Expect(Page.GetByText("No open todos")).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Add todo" }).ClickAsync();
        var text = Page.GetByLabel("What needs to be done?");
        await Expect(text).ToBeFocusedAsync();
        await text.FillAsync("Order the paint");
        await Page.Locator("fluent-dialog").GetByRole(AriaRole.Button, new() { Name = "Add todo" }).ClickAsync();

        var todo = Page.GetByRole(AriaRole.Checkbox, new() { Name = "Order the paint" });
        await todo.CheckAsync();
        await Expect(Page.GetByRole(AriaRole.Status).GetByText("Order the paint completed.")).ToHaveCountAsync(1);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Completed", Exact = true }).ClickAsync();
        await Expect(todo).ToBeCheckedAsync();

        var todos = await api.GetFromJsonAsync<JsonObject>($"/todomanagement/projects/{projectId}/todos/v1?status=Completed", cancellationToken);
        Assert.Single(todos!["todos"]!.AsArray());
    }

    [Fact]
    public async Task Todo_changed_elsewhere_is_not_completed_by_accident()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var projectId = await CreateProjectAsync(api, $"Project {Guid.NewGuid():N}", cancellationToken);
        await CreateTodoAsync(api, projectId, new { text = "Order the paint" }, cancellationToken);

        await SignInAsync("alice");
        await Page.GotoAsync($"/projects/{projectId}/todos");
        var todo = Page.GetByRole(AriaRole.Checkbox, new() { Name = "Order the paint" });
        await Expect(todo).ToBeEnabledAsync();

        var todos = await api.GetFromJsonAsync<JsonObject>($"/todomanagement/projects/{projectId}/todos/v1", cancellationToken);
        var stored = todos!["todos"]![0]!;
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/todomanagement/todos/{stored["id"]}/v1")
        {
            Content = JsonContent.Create(new { text = "Cancel the paint" })
        };
        request.Headers.TryAddWithoutValidation("If-Match", $"\"{stored["version"]}\"");
        using var response = await api.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await todo.ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Checkbox, new() { Name = "Cancel the paint" })).Not.ToBeCheckedAsync();
        await Expect(todo).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Link_to_a_project_in_another_workspace_switches_the_workspace()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var projectId = await CreateProjectAsync(api, $"Project {Guid.NewGuid():N}", cancellationToken);

        await SignInAsync("alice");
        await SelectWorkspaceAsync("Facilities");
        await Page.GotoAsync($"/projects/{projectId}/people");

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Switch workspace" })).ToContainTextAsync("Product Studio");
        await Expect(Page.GetByRole(AriaRole.List, new() { Name = "Members" }).GetByText("Alice Archer")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Page_of_a_project_is_left_when_someone_deletes_it()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var name = $"Project {Guid.NewGuid():N}";
        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var projectId = await CreateProjectAsync(api, name, cancellationToken);

        await SignInAsync("alice");
        await Page.GotoAsync($"/projects/{projectId}/todos");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Edit", Exact = true })).ToBeEnabledAsync();
        await Expect(Page.Locator("[data-feed='Live']")).ToHaveCountAsync(1);

        var url = $"/projectmanagement/workspaces/{ProductStudioId}/projects/{projectId}/v1";
        var project = await api.GetFromJsonAsync<JsonObject>(url, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.TryAddWithoutValidation("If-Match", $"\"{project!["version"]}\"");
        using var response = await api.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Projects", Level = 1 })).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await Expect(Page.GetByRole(AriaRole.Status).GetByText($"{name} was deleted by Alice Archer.")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task Unknown_project_is_answered_with_404()
    {
        await SignInAsync("alice");

        var response = await Page.GotoAsync($"/projects/{Guid.NewGuid()}");

        Assert.Equal(404, response!.Status);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Page not found" })).ToBeVisibleAsync();
    }
}
