using Microsoft.Playwright;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using static Microsoft.Playwright.Assertions;

namespace Skycamp.EndToEndTests;

[Collection("Skycamp")]
[Trait("Category", "EndToEnd")]
public sealed class BoardTests(SkycampFixture fixture) : BrowserTest(fixture)
{
    [Fact]
    public async Task Dragged_card_appears_in_its_new_column_for_everyone()
    {
        await OpenBoardAsync("Order the paint");
        var other = await Context.NewPageAsync();
        await other.GotoAsync(Page.Url);
        await Expect(Card(other, "Order the paint")).ToBeVisibleAsync();

        await Card(Page, "Order the paint").DragToAsync(Column(Page, "In progress"));

        await Expect(Card(Column(Page, "In progress"), "Order the paint")).ToBeVisibleAsync();
        await Expect(Card(Column(other, "In progress"), "Order the paint")).ToBeVisibleAsync(new() { Timeout = 30_000 });
    }

    [Fact]
    public async Task Card_is_moved_with_the_keyboard()
    {
        var (api, projectId) = await OpenBoardAsync("Order the paint");

        var trigger = Page.GetByRole(AriaRole.Button, new() { Name = "Move or change Order the paint" });
        await Expect(trigger).ToBeEnabledAsync();
        await trigger.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to In progress" })).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Card(Column(Page, "Done"), "Order the paint")).ToBeVisibleAsync();
        await Expect(trigger).ToBeFocusedAsync();
        await Expect(Page.GetByRole(AriaRole.Status).GetByText("Order the paint moved to Done, position 1 of 1.")).ToHaveCountAsync(1);

        await WaitUntilAsync(async () =>
        {
            var todos = await api.GetFromJsonAsync<JsonObject>($"/todomanagement/projects/{projectId}/todos/v1", TestContext.Current.CancellationToken);
            return todos!["todos"]![0]!["isCompleted"]!.GetValue<bool>();
        });
    }

    [Fact]
    public async Task Move_of_a_card_changed_elsewhere_is_taken_back()
    {
        var (api, projectId) = await OpenBoardAsync("Order the paint");
        var cancellationToken = TestContext.Current.CancellationToken;

        // Holds back the update from the feed by changing the todo right before the move.
        var trigger = Page.GetByRole(AriaRole.Button, new() { Name = "Move or change Order the paint" });
        await trigger.ClickAsync();

        var todos = await api.GetFromJsonAsync<JsonObject>($"/todomanagement/projects/{projectId}/todos/v1", cancellationToken);
        var stored = todos!["todos"]![0]!;
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/todomanagement/todos/{stored["id"]}/v1")
        {
            // Notes are not announced in the feed, so the page keeps the old version.
            Content = JsonContent.Create(new { text = "Order the paint", notes = "Changed elsewhere" })
        };
        request.Headers.TryAddWithoutValidation("If-Match", $"\"{stored["version"]}\"");
        using var response = await api.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to In progress" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Status).GetByText("Order the paint was not moved.")).ToHaveCountAsync(1);
        await Expect(Card(Column(Page, "To do"), "Order the paint")).ToBeVisibleAsync();
        await Expect(Card(Column(Page, "In progress"), "Order the paint")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Columns_are_added_limited_reordered_and_deleted()
    {
        await OpenBoardAsync("Order the paint");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Add column" }).ClickAsync();
        await Expect(Page.GetByLabel("Name", new() { Exact = true })).ToBeFocusedAsync();
        await Page.GetByLabel("Name", new() { Exact = true }).FillAsync("Review");
        await Page.GetByLabel("Limit").FillAsync("1");
        await Page.Locator("fluent-dialog").GetByRole(AriaRole.Button, new() { Name = "Add column" }).ClickAsync();
        await Expect(Column(Page, "Review")).ToContainTextAsync("0 / 1");

        await ColumnActionAsync("Review", "Move left");
        await Expect(Page.Locator("[data-column-id] h2")).ToHaveTextAsync(["To do", "Review", "In progress", "Done"]);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Move or change Order the paint" }).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Review" }).ClickAsync();
        await Expect(Column(Page, "Review")).ToContainTextAsync("1 / 1");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Add todo to Review" })).ToHaveCountAsync(0);

        await ColumnActionAsync("Review", "Delete");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete column" }).ClickAsync();
        await Expect(Page.Locator("[data-column-id] h2")).ToHaveTextAsync(["To do", "In progress", "Done"]);
        await Expect(Card(Column(Page, "To do"), "Order the paint")).ToBeVisibleAsync();
    }

    private static ILocator Column(IPage page, string name) =>
        page.Locator("[data-column-id]", new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = name }) });

    private static ILocator Card(IPage page, string text) => page.Locator("[data-card-id]", new() { HasText = text });

    private static ILocator Card(ILocator column, string text) => column.Locator("[data-card-id]", new() { HasText = text });

    private async Task ColumnActionAsync(string column, string action)
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = $"Actions for column {column}" }).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = action }).ClickAsync();
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        while (!await condition())
        {
            await Task.Delay(100, timeout.Token);
        }
    }

    private async Task<(HttpClient Api, string ProjectId)> OpenBoardAsync(string todo)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var api = await CreateApiClientAsync("alice", cancellationToken);
        var projectId = await CreateProjectAsync(api, $"Project {Guid.NewGuid():N}", cancellationToken);
        await CreateTodoAsync(api, projectId, new { text = todo }, cancellationToken);

        await SignInAsync("alice");
        await Page.GotoAsync($"/projects/{projectId}/board");
        // The circuit enables the menus and then the dragging.
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = $"Move or change {todo}" })).ToBeEnabledAsync();
        await Expect(Page.Locator(".board[data-ready]")).ToHaveCountAsync(1);

        return (api, projectId);
    }
}
