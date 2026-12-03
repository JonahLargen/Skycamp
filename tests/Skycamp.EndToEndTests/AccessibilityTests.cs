using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace Skycamp.EndToEndTests;

[Collection("Skycamp")]
[Trait("Category", "EndToEnd")]
public sealed partial class AccessibilityTests(SkycampFixture fixture) : BrowserTest(fixture)
{
    private static readonly AxeRunOptions _options = new()
    {
        RunOnly = new RunOnlyOptions { Type = "tag", Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa", "best-practice"] }
    };

    // The dialog role is inside the shadow root of fluent-dialog, where the region rule does not look for it.
    private static readonly AxeRunOptions _dialogOptions = new()
    {
        RunOnly = _options.RunOnly,
        Rules = new Dictionary<string, RuleOptions> { ["region"] = new() { Enabled = false } }
    };

    public static TheoryData<string, ColorScheme, int> Variants => new()
    {
        { "light", ColorScheme.Light, 1440 },
        { "dark", ColorScheme.Dark, 1440 },
        { "phone", ColorScheme.Light, 390 }
    };

    [Theory]
    [MemberData(nameof(Variants))]
    public async Task Pages_have_no_detectable_violations(string variant, ColorScheme colorScheme, int width)
    {
        await SetUpAsync(colorScheme, width);
        await CheckAsync("/", $"landing {variant}");
        await CheckAsync("/no-such-page", $"not found {variant}");

        await SignInAsync("alice");
        await SelectProductStudioAsync();

        using var api = await CreateApiClientAsync("alice", TestContext.Current.CancellationToken);
        var project = $"/projects/{await CreateSampleProjectAsync(api)}";

        foreach (var path in new[]
        {
            "/",
            "/projects",
            "/projects?q=no-project-has-this-name",
            "/workspaces",
            $"/workspaces/{ProductStudioId}/members",
            "/feed",
            "/profile",
            "/preferences",
            project,
            $"{project}/todos",
            $"{project}/board",
            $"{project}/activity",
            $"{project}/people"
        })
        {
            await CheckAsync(path, $"{path} {variant}");
        }
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public async Task Dialogs_and_menus_have_no_detectable_violations(string variant, ColorScheme colorScheme, int width)
    {
        await SetUpAsync(colorScheme, width);
        await SignInAsync("alice");

        using var api = await CreateApiClientAsync("alice", TestContext.Current.CancellationToken);
        var project = $"/projects/{await CreateSampleProjectAsync(api)}";

        await OpenAsync(project, "Update progress");
        await AssertNoViolationsAsync($"progress {variant}");

        await OpenAsync(project, "Edit dates");
        await AssertNoViolationsAsync($"dates {variant}");

        await OpenAsync($"{project}/todos", "Add todo");
        await Page.Locator("fluent-dialog").GetByRole(AriaRole.Button, new() { Name = "Add todo" }).ClickAsync();
        await Expect(Page.GetByText("Enter what needs to be done.")).ToBeVisibleAsync();
        await AssertNoViolationsAsync($"invalid todo {variant}");

        await Page.GotoAsync($"{project}/todos");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Actions for Overdue" }).ClickAsync();
        await AssertNoViolationsAsync($"menu {variant}");

        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Delete todo" })).ToBeVisibleAsync();
        await AssertNoViolationsAsync($"confirmation {variant}");

        await OpenAsync($"{project}/todos", "Comments on Overdue");
        await AssertNoViolationsAsync($"comments {variant}");

        await Page.GotoAsync("/profile");
        await Page.Locator("[popovertarget='notifications']:visible").ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Dialog, new() { Name = "Notifications" })).ToBeVisibleAsync();
        await AssertNoViolationsAsync($"notifications {variant}");

        await OpenAsync($"/workspaces/{ProductStudioId}/members", "Add member");
        await AssertNoViolationsAsync($"add member {variant}");
    }

    [Fact]
    public async Task Skip_link_moves_the_focus_to_the_content()
    {
        await Page.GotoAsync("/");
        await Page.Keyboard.PressAsync("Tab");

        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Skip to content" })).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Page.GetByRole(AriaRole.Main)).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Navigation_moves_the_focus_to_the_heading()
    {
        await SignInAsync("alice");

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Account of" })).ToBeEnabledAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Projects", Exact = true }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Projects", Level = 1 })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Menus_work_with_the_keyboard()
    {
        await SignInAsync("alice");

        var trigger = Page.GetByRole(AriaRole.Button, new() { Name = "Account of" });
        await Expect(trigger).ToBeEnabledAsync();
        await trigger.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Profile" })).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Sign out" })).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Escape");
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Dialogs_keep_the_focus_and_ask_before_discarding_changes()
    {
        await SignInAsync("alice");
        await Page.GotoAsync("/workspaces");
        await Page.GetByRole(AriaRole.Button, new() { Name = "New workspace" }).ClickAsync();

        var name = Page.GetByLabel("Name", new() { Exact = true });
        await Expect(name).ToBeFocusedAsync();
        await name.FillAsync("Unsaved");

        for (var i = 0; i < 8; i++)
        {
            await Page.Keyboard.PressAsync("Tab");
            Assert.True(await Page.EvaluateAsync<bool>("document.activeElement.closest('fluent-dialog') !== null"));
        }

        await Page.Keyboard.PressAsync("Escape");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Keep editing" }).ClickAsync();
        await Expect(name).ToHaveValueAsync("Unsaved");

        await name.FocusAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Discard" }).ClickAsync();
        await Expect(name).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Phones_navigate_through_the_drawer()
    {
        await SetUpAsync(ColorScheme.Light, 390);
        await SignInAsync("alice");

        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Feed" })).ToBeHiddenAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Open navigation" }).ClickAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Feed" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Feed", Level = 1 })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Feed" })).ToBeHiddenAsync();
    }

    [GeneratedRegex("Skycamp")]
    private static partial Regex TitlePattern();

    private static async Task<string> CreateSampleProjectAsync(HttpClient api)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var projectId = await CreateProjectAsync(api, $"Sample {Guid.NewGuid():N}", cancellationToken);

        await CreateTodoAsync(api, projectId, new { text = "Overdue", notes = "With notes.", dueDate = today.AddDays(-3) }, cancellationToken);
        await CreateTodoAsync(api, projectId, new { text = "Due later", dueDate = today.AddDays(30) }, cancellationToken);

        return projectId;
    }

    private async Task SetUpAsync(ColorScheme colorScheme, int width)
    {
        await Page.EmulateMediaAsync(new() { ColorScheme = colorScheme, ReducedMotion = ReducedMotion.Reduce });
        await Page.SetViewportSizeAsync(width, 900);
    }

    // The switcher is in the drawer on small screens.
    private Task SelectProductStudioAsync() => Context.AddCookiesAsync(
        [new Cookie { Name = "skycamp.workspace", Value = ProductStudioId, Url = Fixture.WebAddress.ToString() }]);

    private async Task OpenAsync(string path, string button)
    {
        await Page.GotoAsync(path);
        await Page.GetByRole(AriaRole.Button, new() { Name = button }).ClickAsync();
        await Expect(Page.Locator("fluent-dialog").GetByRole(AriaRole.Heading)).ToBeVisibleAsync();
    }

    private async Task CheckAsync(string path, string name)
    {
        await Page.GotoAsync(path);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Main).GetByText("Loading", new() { Exact = true })).ToHaveCountAsync(0);
        // Menus are enabled and the title is set again once the circuit has taken over the page.
        await Expect(Page.Locator("[popovertarget]:disabled")).ToHaveCountAsync(0);
        await Expect(Page).ToHaveTitleAsync(TitlePattern());

        Assert.True(
            await Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= window.innerWidth"),
            $"{name} scrolls sideways.");

        await AssertNoViolationsAsync(name);
    }

    private async Task AssertNoViolationsAsync(string name)
    {
        var hasDialog = await Page.Locator("fluent-dialog").CountAsync() > 0;
        var result = await Page.RunAxe(hasDialog ? _dialogOptions : _options);

        Assert.True(
            result.Violations.Length == 0,
            $"{name}: {string.Join("; ", result.Violations.Select(v => $"{v.Id} {string.Join(", ", v.Nodes.Select(n => n.Html))}"))}");
    }
}
