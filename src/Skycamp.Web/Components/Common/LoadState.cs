using Skycamp.Web.Api;

namespace Skycamp.Web.Components.Common;

// What a page shows for data it has to fetch: nothing yet, the data, or why there is none.
public sealed record LoadState<T>
    where T : class
{
    public T? Data { get; init; }

    public ApiError? Error { get; init; }

    public bool IsLoading => Data is null && Error is null;
}

public static class LoadState
{
    public static LoadState<T> Loading<T>()
        where T : class => new();

    public static LoadState<T> Ready<T>(T data)
        where T : class => new() { Data = data };

    public static LoadState<T> Failed<T>(ApiError error)
        where T : class => new() { Error = error };

    public static LoadState<T> From<T>(ApiResult<T> result)
        where T : class => new() { Data = result.Data, Error = result.Error };
}
