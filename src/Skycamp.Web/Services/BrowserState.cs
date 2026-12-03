using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace Skycamp.Web.Services;

// What the browser sends in cookies. A circuit has no request to read them from, so prerendering hands them over.
public sealed class BrowserState
{
    private const string TimeZoneCookie = "skycamp.timezone";
    private const string WorkspaceCookie = "skycamp.workspace";

    [PersistentState]
    public string? TimeZoneId { get; set; }

    [PersistentState]
    public Guid? WorkspaceId { get; set; }

    public void Read(IRequestCookieCollection cookies)
    {
        TimeZoneId = cookies[TimeZoneCookie];
        WorkspaceId = Guid.TryParse(cookies[WorkspaceCookie], CultureInfo.InvariantCulture, out var id) ? id : null;
    }
}
