using Microsoft.Playwright;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using static Microsoft.Playwright.Assertions;

namespace Skycamp.EndToEndTests;

// Gives each test a browser context of its own and keeps a trace of those that fail.
public abstract class BrowserTest(SkycampFixture fixture) : IAsyncLifetime
{
    protected const string ProductStudioId = "7f0d1c00-0000-4000-8000-000000000001";

    protected SkycampFixture Fixture { get; } = fixture;

    protected IBrowserContext Context { get; private set; } = null!;

    protected List<string> PolicyViolations { get; } = [];

    protected IPage Page { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Context = await Fixture.NewBrowserContextAsync();
        await Context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true });
        Page = await Context.NewPageAsync();
        Page.Console += (_, message) =>
        {
            // The identity provider serves pages with a policy of its own.
            if (message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase)
                && Page.Url.StartsWith(Fixture.WebAddress.ToString(), StringComparison.Ordinal))
            {
                PolicyViolations.Add(message.Text);
            }
        };
    }

    public async ValueTask DisposeAsync()
    {
        var failed = TestContext.Current.TestState?.Result == TestResult.Failed;
        var trace = Path.Combine(AppContext.BaseDirectory, "traces", $"{TestContext.Current.Test?.UniqueID}.zip");

        await Context.Tracing.StopAsync(new() { Path = failed ? trace : null });
        await Context.DisposeAsync();
        GC.SuppressFinalize(this);

        Assert.True(PolicyViolations.Count == 0, string.Join(Environment.NewLine, PolicyViolations));
    }

    protected Task SignInAsync(string userName) => SignInAsync(Page, userName);

    protected static async Task SignInAsync(IPage page, string userName)
    {
        await page.GotoAsync("/login?redirectUri=/profile");
        await page.Locator("#username").FillAsync(userName);
        await page.Locator("#password").FillAsync($"{userName}-dev-password");
        await page.Locator("#kc-login").ClickAsync();

        await Expect(page.GetByRole(AriaRole.Main).GetByText($"{userName}@skycamp.example")).ToBeVisibleAsync();
    }

    protected async Task SelectWorkspaceAsync(string name)
    {
        await Page.GotoAsync("/preferences");

        var switcher = Page.GetByRole(AriaRole.Button, new() { Name = "Switch workspace" });
        await switcher.ClickAsync();
        await Page.GetByRole(AriaRole.Menuitemradio, new() { Name = name }).ClickAsync();

        await Expect(switcher).ToContainTextAsync(name);
    }

    protected async Task<HttpClient> CreateApiClientAsync(string userName, CancellationToken cancellationToken)
    {
        var api = Fixture.CreateApiClient();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await Fixture.Keycloak.GetUserTokenAsync(userName, cancellationToken));

        return api;
    }

    // Creates a project in Product Studio that no other test uses.
    protected static async Task<string> CreateProjectAsync(HttpClient api, string name, CancellationToken cancellationToken)
    {
        using var response = await api.PostAsJsonAsync(
            $"/projectmanagement/workspaces/{ProductStudioId}/projects/v1",
            new { name, isAllAccess = false },
            cancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken))!["id"]!.GetValue<string>();
    }

    protected static async Task CreateTodoAsync(HttpClient api, string projectId, object todo, CancellationToken cancellationToken)
    {
        using var response = await api.PostAsJsonAsync($"/todomanagement/projects/{projectId}/todos/v1", todo, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
