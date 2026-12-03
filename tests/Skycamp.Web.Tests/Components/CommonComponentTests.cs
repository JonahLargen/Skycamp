using Bunit;
using Microsoft.AspNetCore.Components;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Components.Members;
using Skycamp.Web.Tests.Support;

namespace Skycamp.Web.Tests.Components;

public sealed class CommonComponentTests : ComponentTest
{
    [Fact]
    public void Load_view_announces_loading()
    {
        var view = RenderLoadView(LoadState.Loading<string>());

        Assert.Equal("Loading", view.Find("[role=status] .visually-hidden").TextContent);
    }

    [Fact]
    public void Load_view_shows_the_data()
    {
        Assert.Equal("Data: here", RenderLoadView(LoadState.Ready("here")).Find("p").TextContent);
    }

    [Theory]
    [InlineData(ApiErrorKind.NotFound, "Not found", false)]
    [InlineData(ApiErrorKind.Forbidden, "You do not have access", false)]
    [InlineData(ApiErrorKind.Unavailable, "This could not be loaded", true)]
    public void Load_view_explains_errors_and_offers_a_retry_where_it_can_help(ApiErrorKind kind, string title, bool canRetry)
    {
        var retries = 0;
        var view = RenderLoadView(LoadState.Failed<string>(new ApiError(kind, "Reason.")), () => retries++);

        Assert.Contains(title, view.Find("[role=alert]").TextContent);

        foreach (var button in view.FindAll("button"))
        {
            button.Click();
        }

        Assert.Equal(canRetry ? 1 : 0, retries);
    }

    [Fact]
    public void Buttons_and_menus_wait_for_the_circuit()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var button = Render<AppButton>(p => p.AddChildContent("Save"));
        var menu = Render<Menu>(p => p.Add(m => m.Label, "Actions").Add(m => m.Trigger, "").Add(m => m.ChildContent, ""));

        Assert.True(button.Find("button").HasAttribute("disabled"));
        Assert.True(menu.Find("button").HasAttribute("disabled"));
    }

    [Fact]
    public void Busy_button_ignores_clicks_but_keeps_the_focus()
    {
        var clicks = 0;
        var button = Render<AppButton>(p => p.Add(b => b.Busy, true).Add(b => b.OnClick, () => clicks++).AddChildContent("Save")).Find("button");

        button.Click();

        Assert.Equal(0, clicks);
        Assert.False(button.HasAttribute("disabled"));
        Assert.Equal("true", button.GetAttribute("aria-disabled"));
    }

    [Fact]
    public void Menu_trigger_names_the_menu_it_opens()
    {
        var menu = Render<Menu>(p => p.Add(m => m.Label, "Actions").Add(m => m.Trigger, "").Add(m => m.ChildContent, ""));

        var list = menu.Find("[role=menu]");
        var trigger = menu.Find("button");

        Assert.Equal(list.Id, trigger.GetAttribute("popovertarget"));
        Assert.Equal(trigger.Id, list.GetAttribute("aria-labelledby"));
    }

    [Theory]
    [InlineData("Alice Archer", "AA")]
    [InlineData("alice", "A")]
    [InlineData("Ana Maria Lopez", "AL")]
    [InlineData(" ", "?")]
    public void Avatar_without_a_picture_shows_initials(string name, string expected)
    {
        Assert.Equal(expected, Render<Avatar>(p => p.Add(a => a.Name, name)).Find(".avatar").TextContent.Trim());
    }

    [Theory]
    [InlineData(4, 4, 0)]
    [InlineData(5, 5, 0)]
    [InlineData(6, 4, 2)]
    public void Avatar_stack_never_hides_a_single_person(int people, int visible, int hidden)
    {
        var members = Enumerable.Range(1, people)
            .Select(i => new ProjectMember { Id = $"{i}", DisplayName = $"Person {i}", RoleName = Roles.Member })
            .ToList();

        var stack = Render<AvatarStack>(p => p.Add(s => s.People, members));

        Assert.Equal(visible, stack.FindAll(".avatar").Count);
        Assert.Equal(hidden > 0, stack.Markup.Contains($"+{hidden}"));
    }

    [Fact]
    public void Refused_role_change_puts_the_old_role_back()
    {
        var list = Render<MemberList>(p => p
            .Add(m => m.Members, [new MemberRow("user-2", "Bob Bennett", null, null, Roles.Member)])
            .Add(m => m.ActorRole, Roles.Owner)
            .Add(m => m.OnChangeRole, (_, _) => Task.FromResult<ApiResult>(new ApiError(ApiErrorKind.Invalid, "A project must have at least one Owner.")))
            .Add(m => m.OnRemove, _ => Task.CompletedTask));

        list.Find("select").Change(Roles.Viewer);

        Assert.Equal(Roles.Member, list.Find("option[selected]").GetAttribute("value"));
        Assert.Equal("A project must have at least one Owner.", Assert.Single(ToastTitles));
    }

    [Fact]
    public void Admins_cannot_change_owners()
    {
        var list = Render<MemberList>(p => p
            .Add(m => m.Members, [new MemberRow("user-2", "Bob Bennett", null, null, Roles.Owner)])
            .Add(m => m.ActorRole, Roles.Admin)
            .Add(m => m.OnChangeRole, (_, _) => Task.FromResult(ApiResult.Success))
            .Add(m => m.OnRemove, _ => Task.CompletedTask));

        Assert.Empty(list.FindAll("select, button"));
    }

    private IRenderedComponent<LoadView<string>> RenderLoadView(LoadState<string> state, Action? onRetry = null) => Render<LoadView<string>>(p => p
        .Add(v => v.State, state)
        .Add(v => v.OnRetry, () => onRetry?.Invoke())
        .Add<string>(v => v.ChildContent, data => $"<p>Data: {data}</p>"));
}
