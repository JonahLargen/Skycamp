using Microsoft.Playwright;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using static Microsoft.Playwright.Assertions;

namespace Skycamp.EndToEndTests;

// One collection, because tests change settings of the shared realm.
[Collection("Skycamp")]
[Trait("Category", "EndToEnd")]
public sealed class BrowserTests(SkycampFixture fixture) : BrowserTest(fixture)
{
    [Fact]
    public async Task Alice_signs_in_and_sees_the_seeded_projects()
    {
        await SignInAsync("alice");

        await SelectWorkspaceAsync("Product Studio");

        await Page.GotoAsync("/projects");

        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Website Redesign" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Mobile App Beta" })).ToBeVisibleAsync();
        await Expect(Page.GetByText("Office Move")).ToHaveCountAsync(0);

        await Page.GetByRole(AriaRole.Link, new() { Name = "Website Redesign" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Website Redesign", Level = 1 })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Todos", Exact = true }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Checkbox, new() { Name = "Build landing page template" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Feed_receives_live_events_after_the_first_access_token_has_expired()
    {
        const int TokenLifespanSeconds = 20;
        var cancellationToken = TestContext.Current.CancellationToken;

        await Fixture.Keycloak.SetAccessTokenLifespanAsync(TokenLifespanSeconds, cancellationToken);

        try
        {
            await SignInAsync("alice");
            await SelectWorkspaceAsync("Product Studio");
            await Page.GotoAsync("/feed");
            await Expect(Page.GetByText("Live", new() { Exact = true }).And(Page.Locator("[role=status] *"))).ToBeVisibleAsync();

            var elapsed = Stopwatch.StartNew();
            await Expect(Page.GetByText(await CreateTodoAsync(cancellationToken))).ToBeVisibleAsync(new() { Timeout = 30_000 });

            // The hub closes connections with expired tokens. Events published while the page reconnects are lost, so
            // this keeps publishing until one from after the expiry arrives.
            while (true)
            {
                var expired = elapsed.Elapsed > TimeSpan.FromSeconds(TokenLifespanSeconds + 5);
                var text = await CreateTodoAsync(cancellationToken);

                try
                {
                    await Expect(Page.GetByText(text)).ToBeVisibleAsync(new() { Timeout = 10_000 });

                    if (expired)
                    {
                        break;
                    }
                }
                catch (PlaywrightException) when (elapsed.Elapsed < TimeSpan.FromSeconds(90))
                {
                }
            }
        }
        finally
        {
            await Fixture.Keycloak.SetAccessTokenLifespanAsync(300, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Project_created_in_the_browser_is_recorded_under_its_idempotency_key()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var name = $"Project {Guid.NewGuid():N}";

        await SignInAsync("alice");
        await SelectWorkspaceAsync("Product Studio");
        await Page.GotoAsync("/projects");
        await Page.GetByRole(AriaRole.Button, new() { Name = "New project" }).ClickAsync();
        await Page.GetByLabel("Name", new() { Exact = true }).FillAsync(name);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create project" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = name })).ToHaveCountAsync(1);

        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var (_, projectId, _) = await FindProjectAsync(api, name, cancellationToken);
        Assert.Equal(1, await Fixture.CountIdempotentRequestsAsync(projectId, cancellationToken));
    }

    [Fact]
    public async Task Conflicting_project_edit_shows_both_versions_and_saves_the_chosen_one()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var name = $"Project {Guid.NewGuid():N}";
        var saved = $"Saved {Guid.NewGuid():N}";
        var elsewhere = $"Elsewhere {Guid.NewGuid():N}";
        var mine = $"Mine {Guid.NewGuid():N}";

        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var projectId = await CreateProjectAsync(api, name, cancellationToken);

        await SignInAsync("alice");
        await SelectWorkspaceAsync("Product Studio");
        await Page.GotoAsync($"/projects?q={Uri.EscapeDataString(name)}");

        await OpenEditDialogAsync(name);
        await Description.FillAsync(saved);
        await SaveDialogAsync();
        await Expect(Page.GetByRole(AriaRole.Article).GetByText(saved)).ToBeVisibleAsync();

        await OpenEditDialogAsync(name);

        var projectUrl = $"/projectmanagement/workspaces/{ProductStudioId}/projects/{projectId}/v1";
        var project = await api.GetFromJsonAsync<JsonObject>(projectUrl, cancellationToken);
        var version = project!["version"]!.GetValue<string>();
        Assert.Equal(name, project["name"]!.GetValue<string>());

        using var request = new HttpRequestMessage(HttpMethod.Put, projectUrl)
        {
            Content = JsonContent.Create(new { name, description = elsewhere, isAllAccess = true })
        };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));
        using var response = await api.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await Description.FillAsync(mine);
        await SaveDialogAsync();

        var theirs = Page.GetByRole(AriaRole.Cell, new() { Name = elsewhere });
        await Expect(theirs).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Cell, new() { Name = mine })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Keep editing" }).ClickAsync();
        await Expect(Description).ToHaveValueAsync(mine);
        await SaveDialogAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Use theirs" }).ClickAsync();
        await Expect(Description).ToHaveValueAsync(elsewhere);

        await Description.FillAsync(mine);
        await SaveDialogAsync();
        await Expect(Page.GetByRole(AriaRole.Article).GetByText(mine)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Signing_out_also_ends_the_identity_provider_session()
    {
        await SignInAsync("bob");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Account of" }).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Sign in to Skycamp" })).ToBeVisibleAsync();

        await Page.GotoAsync("/profile");

        await Expect(Page.Locator("#username")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Concurrent_requests_survive_refresh_token_rotation()
    {
        // Shorter than the refresh margin, so every request refreshes. The realm revokes the session on refresh token reuse.
        await Fixture.Keycloak.SetAccessTokenLifespanAsync(30, TestContext.Current.CancellationToken);

        try
        {
            await SignInAsync("carol");

            var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
                Context.APIRequest.GetAsync("/profile", new() { MaxRedirects = 0 })));

            Assert.All(responses, response => Assert.Equal(200, response.Status));

            await Page.ReloadAsync();
            await Expect(Page.GetByText("carol@skycamp.example").First).ToBeVisibleAsync();
        }
        finally
        {
            await Fixture.Keycloak.SetAccessTokenLifespanAsync(300, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Pages_send_security_headers()
    {
        var response = (await Page.GotoAsync("/"))!;

        Assert.Contains("script-src 'self' 'sha256-", response.Headers["content-security-policy"]);
        Assert.Equal("nosniff", response.Headers["x-content-type-options"]);
        Assert.Equal("DENY", response.Headers["x-frame-options"]);
    }

    // Guards against a policy or a listener that never reports anything.
    [Fact]
    public async Task Injected_script_is_blocked_and_reported()
    {
        await Page.GotoAsync("/");

        await Page.RunAndWaitForConsoleMessageAsync(
            () => Page.EvaluateAsync("() => { const s = document.createElement('script'); s.textContent = 'window.injected = true'; document.body.append(s); }"),
            new() { Predicate = message => message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase) });

        Assert.False(await Page.EvaluateAsync<bool>("() => window.injected === true"));
        Assert.NotEmpty(PolicyViolations);
        PolicyViolations.Clear();
    }

    [Theory]
    [InlineData("admin", 200)]
    [InlineData("alice", 403)]
    public async Task Job_dashboard_opens_for_admins_only(string userName, int expectedStatus)
    {
        await Page.GotoAsync(new Uri(Fixture.ApiAddress, "/hangfire").ToString());
        await Page.Locator("#username").FillAsync(userName);
        await Page.Locator("#password").FillAsync($"{userName}-dev-password");
        var response = await Page.RunAndWaitForResponseAsync(
            () => Page.Locator("#kc-login").ClickAsync(),
            r => r.Url.EndsWith("/hangfire", StringComparison.Ordinal));

        Assert.Equal(expectedStatus, response.Status);
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    public async Task Login_does_not_redirect_to_another_site(string redirectUri)
    {
        await SignInAsync("alice");

        var response = await Context.APIRequest.GetAsync(
            $"/login?redirectUri={Uri.EscapeDataString(redirectUri)}",
            new() { MaxRedirects = 0 });

        Assert.Equal(302, response.Status);
        Assert.Equal("/", response.Headers["location"]);
    }

    [Fact]
    public async Task Logout_requires_an_antiforgery_token()
    {
        await SignInAsync("bob");

        var post = await Context.APIRequest.PostAsync("/logout", new() { MaxRedirects = 0 });
        var get = await Context.APIRequest.GetAsync("/logout", new() { MaxRedirects = 0 });
        var profile = await Context.APIRequest.GetAsync("/profile", new() { MaxRedirects = 0 });

        Assert.Equal(400, post.Status);
        Assert.Equal("/", get.Headers["location"]);
        Assert.Equal(200, profile.Status);
    }

    // Creates a todo as Bob in a project that Alice also belongs to.
    private async Task<string> CreateTodoAsync(CancellationToken cancellationToken)
    {
        using var api = await CreateApiClientAsync("bob", cancellationToken);
        var (_, projectId, _) = await FindProjectAsync(api, "Website Redesign", cancellationToken);

        var text = $"Todo {Guid.NewGuid():N}";
        using var response = await api.PostAsJsonAsync($"/todomanagement/projects/{projectId}/todos/v1", new { text }, cancellationToken);
        response.EnsureSuccessStatusCode();

        return text;
    }

    private static async Task<(string WorkspaceId, string ProjectId, string Version)> FindProjectAsync(
        HttpClient api,
        string name,
        CancellationToken cancellationToken)
    {
        var workspaces = await api.GetFromJsonAsync<JsonObject>("/projectmanagement/workspaces/v1", cancellationToken);
        var workspaceId = workspaces!["workspaces"]!.AsArray()
            .Single(w => w!["name"]!.GetValue<string>() == "Product Studio")!["id"]!.GetValue<string>();
        var projects = await api.GetFromJsonAsync<JsonObject>($"/projectmanagement/workspaces/{workspaceId}/projects/v1", cancellationToken);
        var project = projects!["projects"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == name)!;

        return (workspaceId, project["id"]!.GetValue<string>(), project["version"]!.GetValue<string>());
    }

    private ILocator Description => Page.GetByLabel("Description");

    private async Task OpenEditDialogAsync(string project)
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = $"Actions for {project}" }).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Edit" }).ClickAsync();
        await Expect(Page.GetByLabel("Name", new() { Exact = true })).ToBeFocusedAsync();
    }

    private Task SaveDialogAsync() =>
        Page.Locator("fluent-dialog").GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
}
