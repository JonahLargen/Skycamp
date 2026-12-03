using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Components.Forms;
using Skycamp.Web.Components.Projects;
using Skycamp.Web.Tests.Support;
using System.Net;

namespace Skycamp.Web.Tests.Components;

public sealed class EditorTests : ComponentTest
{
    private static readonly Guid _workspaceId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000001");
    private static readonly Guid _projectId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000011");

    private readonly IRenderedComponent<FluentDialogProvider> _dialogs;
    private Task<bool> _closed = null!;

    public EditorTests()
    {
        _dialogs = Render<FluentDialogProvider>();
    }

    private static string ProjectPath => $"/projectmanagement/workspaces/{_workspaceId}/projects/{_projectId}/v1";

    [Fact]
    public async Task Missing_name_is_reported_at_the_field()
    {
        await ShowAsync(ProjectEditorContent.New(_workspaceId));

        _dialogs.Find("form").Submit();

        var input = _dialogs.Find("#project-name");
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("Enter a name.", _dialogs.Find($"#{input.GetAttribute("aria-describedby")}").TextContent.Trim());
        Assert.Single(JSInterop.Invocations["skycamp.focusInvalid"]);
        Assert.Empty(Api.Requests);
    }

    [Fact]
    public async Task Created_project_closes_the_dialog()
    {
        Api.On(HttpMethod.Post, $"/projectmanagement/workspaces/{_workspaceId}/projects/v1", new { id = _projectId });
        await ShowAsync(ProjectEditorContent.New(_workspaceId));

        _dialogs.Find("#project-name").Change(" Office Move ");
        _dialogs.Find("form").Submit();

        Assert.True(await _closed);
        Assert.Contains("\"Office Move\"", Assert.Single(Api.Requests).Body);
    }

    [Fact]
    public async Task Refused_save_keeps_the_dialog_open()
    {
        Api.On(HttpMethod.Put, ProjectPath, _ => FakeApi.Problem(HttpStatusCode.BadRequest, "Project is archived."));
        await ShowAsync(Existing());

        _dialogs.Find("form").Submit();

        Assert.Equal("Project is archived.", _dialogs.Find("[role=alert]").TextContent);
        Assert.False(_closed.IsCompleted);
    }

    [Fact]
    public async Task Cancel_closes_an_unchanged_form_without_asking()
    {
        await ShowAsync(Existing());

        Button("Cancel").Click();

        Assert.False(await _closed);
    }

    [Fact]
    public async Task Cancel_asks_before_it_discards_changes()
    {
        await ShowAsync(Existing());
        _dialogs.Find("#project-name").Change("Changed");

        Button("Cancel").Click();
        Assert.False(_closed.IsCompleted);

        Button("Keep editing").Click();
        Assert.Equal("Changed", _dialogs.Find("#project-name").GetAttribute("value"));

        Button("Cancel").Click();
        Button("Discard").Click();
        Assert.False(await _closed);
    }

    [Fact]
    public async Task Conflict_shows_both_versions_and_saves_mine_over_the_latest()
    {
        await ShowConflictAsync();

        Assert.Equal(["Theirs", "Mine"], _dialogs.FindAll("tr.differs td").Select(cell => cell.TextContent));

        Api.On(HttpMethod.Put, ProjectPath, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        Button("Save mine").Click();

        Assert.True(await _closed);
        Assert.Equal("\"AAAC\"", Assert.Single(Api.Requests[^1].Headers.IfMatch).Tag);
        Assert.Contains("\"Mine\"", Api.Requests[^1].Body);
    }

    [Fact]
    public async Task Conflict_can_take_over_their_version()
    {
        await ShowConflictAsync();

        Button("Use theirs").Click();
        Assert.Equal("Theirs", _dialogs.Find("#project-name").GetAttribute("value"));

        Api.On(HttpMethod.Put, ProjectPath, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        _dialogs.Find("form").Submit();

        Assert.True(await _closed);
        Assert.Equal("\"AAAC\"", Assert.Single(Api.Requests[^1].Headers.IfMatch).Tag);
    }

    [Fact]
    public async Task Conflict_can_be_left_to_continue_editing()
    {
        await ShowConflictAsync();

        Button("Keep editing").Click();

        Assert.Equal("Mine", _dialogs.Find("#project-name").GetAttribute("value"));
        Assert.False(_closed.IsCompleted);
    }

    private static ProjectEditorContent Existing() => ProjectEditorContent.Edit(_workspaceId, new ProjectDetails
    {
        Id = _projectId,
        Version = "AAAB",
        Name = "Office Move",
        RoleName = "Owner"
    });

    private async Task ShowConflictAsync()
    {
        Api.On(HttpMethod.Put, ProjectPath, _ => new HttpResponseMessage(HttpStatusCode.PreconditionFailed));
        Api.On(HttpMethod.Get, ProjectPath, new { id = _projectId, version = "AAAC", name = "Theirs", roleName = "Owner" });
        await ShowAsync(Existing());

        _dialogs.Find("#project-name").Change("Mine");
        _dialogs.Find("form").Submit();
        _dialogs.WaitForElement(".conflict-table");
    }

    private async Task ShowAsync(ProjectEditorContent content)
    {
        var dialogs = Services.GetRequiredService<IDialogService>();

        await _dialogs.InvokeAsync(() => { _closed = dialogs.ShowAsync<ProjectEditor>(content, "Project"); });
        _dialogs.WaitForElement("form");
    }

    private IElement Button(string text) => _dialogs.FindAll("button").Single(button => button.TextContent.Trim() == text);
}
