using Microsoft.AspNetCore.Components;

namespace Skycamp.Web.Components.Common;

// Cancels outstanding requests when the component leaves the page.
public abstract class CancellableComponent : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _disposed = new();

    protected CancellationToken Disposed { get; }

    protected CancellableComponent()
    {
        Disposed = _disposed.Token;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing && !_disposed.IsCancellationRequested)
        {
            _disposed.Cancel();
            _disposed.Dispose();
        }
    }
}
