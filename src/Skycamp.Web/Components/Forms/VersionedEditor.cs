using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api;
using Skycamp.Web.Components.Common;

namespace Skycamp.Web.Components.Forms;

public sealed record Versioned<T>(T Value, string Version);

// Edits a copy of something that others may change meanwhile. When they did, the user sees both versions and picks one.
public abstract class VersionedEditor<TModel> : CancellableComponent
    where TModel : class
{
    private string? _version;
    private Versioned<TModel>? _latest;

    [CascadingParameter]
    public FluentDialog Dialog { get; set; } = null!;

    protected TModel Model { get; private set; } = null!;

    protected EditContext EditContext { get; private set; } = null!;

    protected string? Error { get; private set; }

    protected IReadOnlyList<ConflictField>? Conflict { get; private set; }

    protected bool Saving { get; private set; }

    protected abstract Task<ApiResult> SaveAsync(TModel model, string? version, CancellationToken cancellationToken);

    protected abstract Task<ApiResult<Versioned<TModel>>> LoadLatestAsync(CancellationToken cancellationToken);

    protected abstract IReadOnlyList<ConflictField> Compare(TModel theirs, TModel mine);

    // The version is null for something new.
    protected void Start(TModel model, string? version)
    {
        Model = model;
        EditContext = new EditContext(model);
        _version = version;
    }

    protected Task CancelAsync() => Dialog.CancelAsync();

    protected async Task SubmitAsync()
    {
        Saving = true;
        Error = null;

        try
        {
            var result = await SaveAsync(Model, _version, Disposed);

            if (result.IsSuccess)
            {
                await Dialog.CloseAsync();
            }
            else if (result.Error.Kind == ApiErrorKind.Stale)
            {
                await ShowConflictAsync();
            }
            else
            {
                Error = result.Error.Message;
            }
        }
        finally
        {
            Saving = false;
        }
    }

    protected async Task ResolveAsync(ConflictChoice choice)
    {
        var latest = _latest!;
        _latest = null;
        Conflict = null;

        switch (choice)
        {
            case ConflictChoice.UseTheirs:
                Start(latest.Value, latest.Version);
                break;
            case ConflictChoice.KeepMine:
                _version = latest.Version;
                await SubmitAsync();
                break;
        }
    }

    private async Task ShowConflictAsync()
    {
        var latest = await LoadLatestAsync(Disposed);

        if (latest.IsSuccess)
        {
            _latest = latest.Data;
            Conflict = Compare(latest.Data.Value, Model);
        }
        else
        {
            Error = latest.Error.Message;
        }
    }
}
