using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api;

namespace Skycamp.Web.Components.Forms;

public static class DialogServiceExtensions
{
    // True when the dialog was completed rather than cancelled.
    public static async Task<bool> ShowAsync<TDialog>(this IDialogService dialogs, object content, string title, string width = "32rem")
        where TDialog : IDialogContentComponent
    {
        var dialog = await dialogs.ShowDialogAsync<TDialog>(content, Parameters(title, width));
        var result = await dialog.Result;

        return !result.Cancelled;
    }

    public static Task<bool> ConfirmAsync(
        this IDialogService dialogs,
        string title,
        string message,
        string confirmText,
        Func<CancellationToken, Task<ApiResult>> action) =>
        dialogs.ShowAsync<ConfirmDialog>(new ConfirmModel(title, message, confirmText, action), title, "26rem");

    private static DialogParameters Parameters(string title, string width) => new()
    {
        AriaLabel = title,
        // The content brings its own heading and buttons.
        ShowTitle = false,
        ShowDismiss = false,
        PrimaryAction = null,
        SecondaryAction = null,
        Modal = true,
        TrapFocus = true,
        // Also keeps Escape from closing the dialog, so that forms can ask about unsaved changes first.
        PreventDismissOnOverlayClick = true,
        Width = $"min({width}, calc(100vw - 2rem))",
        Height = "auto"
    };
}
