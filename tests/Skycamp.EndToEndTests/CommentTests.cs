using Microsoft.Playwright;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace Skycamp.EndToEndTests;

[Collection("Skycamp")]
[Trait("Category", "EndToEnd")]
public sealed partial class CommentTests(SkycampFixture fixture) : BrowserTest(fixture)
{
    private const string BobId = "3b1f7e526d0c4c1e9a530f6f4f6b0a02";

    [Fact]
    public async Task Mentioned_person_is_notified_and_answers_live()
    {
        var todo = $"Todo {Guid.NewGuid():N}";
        var projectId = await CreateSharedProjectAsync(todo);

        await SignInAsync("alice");
        await Page.GotoAsync($"/projects/{projectId}/todos");
        await Page.GetByRole(AriaRole.Button, new() { Name = $"Comments on {todo}" }).ClickAsync();

        await using var bobContext = await Fixture.NewBrowserContextAsync();
        var bob = await bobContext.NewPageAsync();
        await SignInAsync(bob, "bob");
        var bell = bob.GetByRole(AriaRole.Button, new() { NameRegex = Notifications() });
        await Expect(bell).ToBeEnabledAsync();

        await Page.GetByLabel("Write a comment").PressSequentiallyAsync("Please check ");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Mention someone" }).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Bob Bennett" }).ClickAsync();
        await Expect(Page.GetByLabel("Write a comment")).ToHaveValueAsync("Please check @Bob Bennett ");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Comment", Exact = true }).ClickAsync();
        await Expect(Page.Locator(".mention", new() { HasText = "@Bob Bennett" })).ToBeVisibleAsync();

        await Expect(bell).ToHaveAccessibleNameAsync(Unread(), new() { Timeout = 30_000 });
        await bell.ClickAsync();
        await bob.GetByRole(AriaRole.Link, new() { Name = $"mentioned you on “{todo}”" }).ClickAsync();
        await Expect(bob.GetByRole(AriaRole.Heading, new() { Name = todo })).ToBeVisibleAsync();

        await bob.GetByLabel("Write a comment").FillAsync("Done");
        await bob.GetByRole(AriaRole.Button, new() { Name = "Comment", Exact = true }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Article, new() { Name = "Comment by Bob Bennett" })).ToContainTextAsync("Done", new() { Timeout = 30_000 });
    }

    [Fact]
    public async Task Comment_is_edited_and_deleted_by_its_author()
    {
        var projectId = await CreateSharedProjectAsync("Order the paint");

        await SignInAsync("alice");
        await Page.GotoAsync($"/projects/{projectId}/todos");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Comments on Order the paint" }).ClickAsync();
        await Page.GetByLabel("Write a comment").FillAsync("First version");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Comment", Exact = true }).ClickAsync();

        var comment = Page.GetByRole(AriaRole.Article, new() { Name = "Comment by Alice Archer" });
        await comment.GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
        await Expect(Page.GetByLabel("Edit comment")).ToBeFocusedAsync();
        await Page.GetByLabel("Edit comment").FillAsync("Second version");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Expect(comment).ToContainTextAsync("Second version");

        await comment.GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();
        await comment.GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();
        await Expect(comment).ToContainTextAsync("This comment was deleted.");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("fluent-dialog")).ToHaveCountAsync(0);
    }

    [GeneratedRegex("^Notifications")]
    private static partial Regex Notifications();

    [GeneratedRegex("^Notifications, \\d+ unread$")]
    private static partial Regex Unread();

    private async Task<string> CreateSharedProjectAsync(string todo)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var api = await CreateApiClientAsync("alice", cancellationToken);
        var projectId = await CreateProjectAsync(api, $"Project {Guid.NewGuid():N}", cancellationToken);

        using var response = await api.PostAsJsonAsync(
            $"/projectmanagement/workspaces/{ProductStudioId}/projects/{projectId}/users/v1",
            new { userId = BobId, roleName = "Member" },
            cancellationToken);
        response.EnsureSuccessStatusCode();
        await CreateTodoAsync(api, projectId, new { text = todo }, cancellationToken);

        return projectId;
    }
}
