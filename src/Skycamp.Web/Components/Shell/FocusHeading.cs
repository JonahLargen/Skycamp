using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Skycamp.Web.Components.Shell;

// Tells screen readers about a new page. FocusOnNavigate also moves the focus when a page is first loaded, past the skip
// link and the navigation.
public sealed class FocusHeading(IJSRuntime jsRuntime) : ComponentBase
{
    private Type? _pageType;
    private bool _navigated;

    [Parameter, EditorRequired]
    public Microsoft.AspNetCore.Components.RouteData RouteData { get; set; } = null!;

    protected override void OnParametersSet()
    {
        _navigated = _pageType is not null && _pageType != RouteData.PageType;
        _pageType = RouteData.PageType;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_navigated)
        {
            _navigated = false;
            await jsRuntime.InvokeVoidAsync("skycamp.focusHeading");
        }
    }
}
