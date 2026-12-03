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
public sealed class BrowserTests(SkycampFixture fixture) : IAsyncLifetime
{
    private IBrowserContext _context = null!;
    private readonly List<string> _policyViolations = [];
    private IPage _page = null!;

    public async ValueTask InitializeAsync()
    {
        _context = await fixture.NewBrowserContextAsync();
        await _context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true });
        _page = await _context.NewPageAsync();
        _page.Console += (_, message) =>
        {
            // The identity provider serves pages with a policy of its own.
            if (message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase)
                && _page.Url.StartsWith(fixture.WebAddress.ToString(), StringComparison.Ordinal))
            {
                _policyViolations.Add(message.Text);
            }
        };
    }

    public async ValueTask DisposeAsync()
    {
        var failed = TestContext.Current.TestState?.Result == TestResult.Failed;
        var trace = Path.Combine(AppContext.BaseDirectory, "traces", $"{TestContext.Current.Test?.UniqueID}.zip");

        await _context.Tracing.StopAsync(new() { Path = failed ? trace : null });
        await _context.DisposeAsync();

        Assert.True(_policyViolations.Count == 0, string.Join(Environment.NewLine, _policyViolations));
    }

    [Fact]
    public async Task Alice_signs_in_and_sees_the_seeded_projects()
    {
        await SignInAsync("alice");

        await SelectWorkspaceAsync("Product Studio");

        await _page.GotoAsync("/projects");

        await Expect(_page.GetByText("Website Redesign")).ToBeVisibleAsync();
        await Expect(_page.GetByText("Mobile App Beta")).ToBeVisibleAsync();
        await Expect(_page.GetByText("Office Move")).ToHaveCountAsync(0);

        await _page.GetByText("Website Redesign").ClickAsync();

        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Website Redesign" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Feed_receives_live_events_after_the_first_access_token_has_expired()
    {
        const int TokenLifespanSeconds = 20;
        var cancellationToken = TestContext.Current.CancellationToken;

        await fixture.Keycloak.SetAccessTokenLifespanAsync(TokenLifespanSeconds, cancellationToken);

        try
        {
            await SignInAsync("alice");
            await SelectWorkspaceAsync("Product Studio");
            await _page.GotoAsync("/feed");
            await Expect(_page.GetByText("Waiting for a message")).ToBeVisibleAsync();

            var elapsed = Stopwatch.StartNew();
            await Expect(_page.GetByText(await CreateTodoAsync(cancellationToken))).ToBeVisibleAsync(new() { Timeout = 30_000 });

            // The hub closes connections with expired tokens. Events published while the page reconnects are lost, so
            // this keeps publishing until one from after the expiry arrives.
            while (true)
            {
                var expired = elapsed.Elapsed > TimeSpan.FromSeconds(TokenLifespanSeconds + 5);
                var text = await CreateTodoAsync(cancellationToken);

                try
                {
                    await Expect(_page.GetByText(text)).ToBeVisibleAsync(new() { Timeout = 10_000 });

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
            await fixture.Keycloak.SetAccessTokenLifespanAsync(300, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Project_created_in_the_browser_is_recorded_under_its_idempotency_key()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var name = $"Project {Guid.NewGuid():N}";

        await SignInAsync("alice");
        await SelectWorkspaceAsync("Product Studio");
        await _page.GotoAsync("/projects");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Add Project" }).ClickAsync();
        await Expect(_page.Locator("fluent-dialog").GetByText("Add New Project")).ToBeVisibleAsync();
        await FillDialogAsync(0, name);
        await SaveDialogAsync();

        await Expect(_page.Locator("fluent-card", new() { HasText = name })).ToHaveCountAsync(1);

        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var (_, projectId, _) = await FindProjectAsync(api, name, cancellationToken);
        Assert.Equal(1, await fixture.CountIdempotentRequestsAsync(projectId, cancellationToken));
    }

    [Fact]
    public async Task Project_edit_is_saved_unless_someone_else_changed_it_meanwhile()
    {
        const string Project = "Design System";
        var cancellationToken = TestContext.Current.CancellationToken;
        var saved = $"Saved {Guid.NewGuid():N}";
        var elsewhere = $"Elsewhere {Guid.NewGuid():N}";
        var stale = $"Stale {Guid.NewGuid():N}";

        await SignInAsync("alice");
        await SelectWorkspaceAsync("Product Studio");
        await _page.GotoAsync("/projects");

        await OpenEditDialogAsync(Project);
        await FillDialogAsync(1, saved);
        await SaveDialogAsync();
        await Expect(_page.Locator("fluent-card").GetByText(saved)).ToBeVisibleAsync();

        await OpenEditDialogAsync(Project);

        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var (workspaceId, projectId, version) = await FindProjectAsync(api, Project, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/v1")
        {
            Content = JsonContent.Create(new { name = Project, description = elsewhere, isAllAccess = true })
        };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));
        using var response = await api.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await FillDialogAsync(1, stale);
        await SaveDialogAsync();
        await Expect(_page.GetByText("It was changed by someone else").First).ToBeVisibleAsync();

        await _page.ReloadAsync();
        await Expect(_page.Locator("fluent-card").GetByText(elsewhere)).ToBeVisibleAsync();
        await Expect(_page.GetByText(stale)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Signing_out_also_ends_the_identity_provider_session()
    {
        await SignInAsync("bob");

        await _page.GetByRole(AriaRole.Button, new() { Name = "Account of" }).ClickAsync();
        await _page.GetByRole(AriaRole.Menuitem, new() { Name = "Sign out" }).ClickAsync();
        await Expect(_page.GetByRole(AriaRole.Link, new() { Name = "Sign in to Skycamp" })).ToBeVisibleAsync();

        await _page.GotoAsync("/profile");

        await Expect(_page.Locator("#username")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Concurrent_requests_survive_refresh_token_rotation()
    {
        // Shorter than the refresh margin, so every request refreshes. The realm revokes the session on refresh token reuse.
        await fixture.Keycloak.SetAccessTokenLifespanAsync(30, TestContext.Current.CancellationToken);

        try
        {
            await SignInAsync("carol");

            var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
                _context.APIRequest.GetAsync("/profile", new() { MaxRedirects = 0 })));

            Assert.All(responses, response => Assert.Equal(200, response.Status));

            await _page.ReloadAsync();
            await Expect(_page.GetByText("carol@skycamp.example").First).ToBeVisibleAsync();
        }
        finally
        {
            await fixture.Keycloak.SetAccessTokenLifespanAsync(300, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Pages_send_security_headers()
    {
        var response = (await _page.GotoAsync("/"))!;

        Assert.Contains("script-src 'self' 'sha256-", response.Headers["content-security-policy"]);
        Assert.Equal("nosniff", response.Headers["x-content-type-options"]);
        Assert.Equal("DENY", response.Headers["x-frame-options"]);
    }

    // Guards against a policy or a listener that never reports anything.
    [Fact]
    public async Task Injected_script_is_blocked_and_reported()
    {
        await _page.GotoAsync("/");

        await _page.RunAndWaitForConsoleMessageAsync(
            () => _page.EvaluateAsync("() => { const s = document.createElement('script'); s.textContent = 'window.injected = true'; document.body.append(s); }"),
            new() { Predicate = message => message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase) });

        Assert.False(await _page.EvaluateAsync<bool>("() => window.injected === true"));
        Assert.NotEmpty(_policyViolations);
        _policyViolations.Clear();
    }

    [Theory]
    [InlineData("admin", 200)]
    [InlineData("alice", 403)]
    public async Task Job_dashboard_opens_for_admins_only(string userName, int expectedStatus)
    {
        await _page.GotoAsync(new Uri(fixture.ApiAddress, "/hangfire").ToString());
        await _page.Locator("#username").FillAsync(userName);
        await _page.Locator("#password").FillAsync($"{userName}-dev-password");
        var response = await _page.RunAndWaitForResponseAsync(
            () => _page.Locator("#kc-login").ClickAsync(),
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

        var response = await _context.APIRequest.GetAsync(
            $"/login?redirectUri={Uri.EscapeDataString(redirectUri)}",
            new() { MaxRedirects = 0 });

        Assert.Equal(302, response.Status);
        Assert.Equal("/", response.Headers["location"]);
    }

    [Fact]
    public async Task Logout_requires_an_antiforgery_token()
    {
        await SignInAsync("bob");

        var post = await _context.APIRequest.PostAsync("/logout", new() { MaxRedirects = 0 });
        var get = await _context.APIRequest.GetAsync("/logout", new() { MaxRedirects = 0 });
        var profile = await _context.APIRequest.GetAsync("/profile", new() { MaxRedirects = 0 });

        Assert.Equal(400, post.Status);
        Assert.Equal("/", get.Headers["location"]);
        Assert.Equal(200, profile.Status);
    }

    private async Task SelectWorkspaceAsync(string name)
    {
        await _page.GotoAsync("/preferences");

        var switcher = _page.GetByRole(AriaRole.Button, new() { Name = "Switch workspace" });
        await switcher.ClickAsync();
        await _page.GetByRole(AriaRole.Menuitemradio, new() { Name = name }).ClickAsync();

        await Expect(switcher).ToContainTextAsync(name);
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

    private async Task<HttpClient> CreateApiClientAsync(string userName, CancellationToken cancellationToken)
    {
        var api = fixture.CreateApiClient();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await fixture.Keycloak.GetUserTokenAsync(userName, cancellationToken));

        return api;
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

    private async Task OpenEditDialogAsync(string project)
    {
        await _page.Locator("fluent-card", new() { HasText = project }).GetByTitle("Edit").ClickAsync();
        await Expect(_page.Locator("fluent-dialog").GetByText("Edit Project")).ToBeVisibleAsync();
    }

    private async Task FillDialogAsync(int field, string value)
    {
        var input = _page.Locator("fluent-dialog fluent-text-field input").Nth(field);

        await input.FillAsync(value);
        await input.PressAsync("Tab");
    }

    private Task SaveDialogAsync() =>
        _page.Locator("fluent-dialog").GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

    private async Task SignInAsync(string userName)
    {
        await _page.GotoAsync("/login?redirectUri=/profile");
        await _page.Locator("#username").FillAsync(userName);
        await _page.Locator("#password").FillAsync($"{userName}-dev-password");
        await _page.Locator("#kc-login").ClickAsync();

        await Expect(_page.GetByText($"{userName}@skycamp.example").First).ToBeVisibleAsync();
    }
}
