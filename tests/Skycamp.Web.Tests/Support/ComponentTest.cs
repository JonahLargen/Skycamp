using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api.Activities;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Api.Workspaces;
using Skycamp.Web.Authentication;
using Skycamp.Web.Services;
using System.Security.Claims;

namespace Skycamp.Web.Tests.Support;

public abstract class ComponentTest : BunitContext
{
    protected const string UserId = "user-1";

    protected static readonly DateOnly Today = new(2026, 12, 3);

    protected ComponentTest()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddFluentUIComponents();
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero)));
        Services.AddSingleton<BrowserState>();
        Services.AddSingleton<TimeZoneService>();
        Services.AddSingleton<WorkspaceContext>();
        Services.AddTransient(_ => new WorkspacesApiClient(Api.CreateClient()));
        Services.AddTransient(_ => new WorkspaceMembersApiClient(Api.CreateClient()));
        Services.AddTransient(_ => new ProjectsApiClient(Api.CreateClient()));
        Services.AddTransient(_ => new ProjectMembersApiClient(Api.CreateClient()));
        Services.AddTransient(_ => new TodosApiClient(Api.CreateClient()));
        Services.AddTransient(_ => new ActivitiesApiClient(Api.CreateClient()));

        var authorization = AddAuthorization();
        authorization.SetAuthorized("Alice Archer");
        authorization.SetClaims(new Claim(SessionClaims.AppUserId, UserId));

        // Builds the service provider, so nothing can be registered after this.
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        Toasts.OnShow += (_, parameters, _) => ToastTitles.Add(parameters.Title);
    }

    protected FakeApi Api { get; } = new();

    protected List<string?> ToastTitles { get; } = [];

    private IToastService Toasts => Services.GetRequiredService<IToastService>();
}
