using Microsoft.AspNetCore.WebUtilities;
using Polly;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Skycamp.Web.Api;

public abstract class ApiClient(HttpClient httpClient)
{
    private static readonly ApiError _unavailable = new(ApiErrorKind.Unavailable, "Skycamp could not be reached. Try again in a moment.");
    private static readonly ApiError _unreadable = new(ApiErrorKind.Unexpected, "The answer of the server could not be read.");

    protected Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken cancellationToken) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, url), cancellationToken);

    // Follows the cursors of a paged listing to its end.
    protected async Task<ApiResult<List<TItem>>> GetAllAsync<TPage, TItem>(
        string url,
        Func<TPage, (List<TItem> Items, string? NextCursor)> read,
        CancellationToken cancellationToken)
    {
        var items = new List<TItem>();
        string? cursor = null;

        do
        {
            var page = await GetAsync<TPage>(QueryHelpers.AddQueryString(url, new Dictionary<string, string?> { ["cursor"] = cursor }), cancellationToken);

            if (!page.IsSuccess)
            {
                return page.Error;
            }

            var (pageItems, nextCursor) = read(page.Data);
            items.AddRange(pageItems);
            cursor = nextCursor;
        }
        while (cursor is not null);

        return items;
    }

    protected Task<ApiResult> PostAsync(string url, object? body, CancellationToken cancellationToken) =>
        SendAsync(CreateRequest(HttpMethod.Post, url, body), cancellationToken);

    protected Task<ApiResult> PutAsync(string url, object body, CancellationToken cancellationToken) =>
        SendAsync(CreateRequest(HttpMethod.Put, url, body), cancellationToken);

    protected Task<ApiResult> DeleteAsync(string url, CancellationToken cancellationToken) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Delete, url), cancellationToken);

    // The resilience handler resends the same message, so the API recognizes a create that already went through.
    protected Task<ApiResult<T>> CreateAsync<T>(string url, object body, CancellationToken cancellationToken)
    {
        var request = CreateRequest(HttpMethod.Post, url, body);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        return SendAsync<T>(request, cancellationToken);
    }

    // Fails with ApiErrorKind.Stale when the stored version is a different one.
    protected Task<ApiResult> ChangeAsync(HttpMethod method, string url, string version, object? body, CancellationToken cancellationToken) =>
        SendAsync(CreateVersionedRequest(method, url, version, body), cancellationToken);

    protected Task<ApiResult<T>> ChangeAsync<T>(HttpMethod method, string url, string version, object? body, CancellationToken cancellationToken) =>
        SendAsync<T>(CreateVersionedRequest(method, url, version, body), cancellationToken);

    protected async Task<ApiResult> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        await SendAsync<bool>(request, _ => Task.FromResult<ApiResult<bool>>(true), cancellationToken);

    protected Task<ApiResult<T>> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken) =>
        SendAsync<T>(
            request,
            async response => await response.Content.ReadFromJsonAsync<T>(cancellationToken) is { } data ? data : _unreadable,
            cancellationToken);

    private async Task<ApiResult<T>> SendAsync<T>(
        HttpRequestMessage request,
        Func<HttpResponseMessage, Task<ApiResult<T>>> read,
        CancellationToken cancellationToken)
    {
        try
        {
            using (request)
            using (var response = await httpClient.SendAsync(request, cancellationToken))
            {
                return response.IsSuccessStatusCode ? await read(response) : await ReadErrorAsync(response, cancellationToken);
            }
        }
        catch (JsonException)
        {
            return _unreadable;
        }
        catch (Exception exception) when (exception is HttpRequestException or ExecutionRejectedException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return _unavailable;
        }
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string url, object? body) => new(method, url)
    {
        Content = body is null ? null : JsonContent.Create(body, body.GetType())
    };

    private static HttpRequestMessage CreateVersionedRequest(HttpMethod method, string url, string version, object? body)
    {
        var request = CreateRequest(method, url, body);
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));

        return request;
    }

    private static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var kind = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => ApiErrorKind.Unauthorized,
            HttpStatusCode.Forbidden => ApiErrorKind.Forbidden,
            HttpStatusCode.NotFound => ApiErrorKind.NotFound,
            HttpStatusCode.PreconditionFailed => ApiErrorKind.Stale,
            HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity => ApiErrorKind.Invalid,
            HttpStatusCode.TooManyRequests => ApiErrorKind.Unavailable,
            >= HttpStatusCode.InternalServerError => ApiErrorKind.Unavailable,
            _ => ApiErrorKind.Unexpected
        };

        if (kind == ApiErrorKind.Unavailable)
        {
            return _unavailable;
        }

        if (kind == ApiErrorKind.Stale)
        {
            return new ApiError(kind, "It was changed by someone else. Reload and try again.");
        }

        return new ApiError(kind, await ReadMessageAsync(response, cancellationToken));
    }

    private static async Task<string> ReadMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var fallback = response.ReasonPhrase is { Length: > 0 } reason ? reason : $"The request failed with status {(int)response.StatusCode}.";

        if (!IsProblem(response.Content.Headers.ContentType))
        {
            return fallback;
        }

        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(cancellationToken);
            var fieldErrors = problem?.Errors?.Values.SelectMany(messages => messages).Distinct().ToList() ?? [];

            return fieldErrors.Count > 0
                ? string.Join(" ", fieldErrors)
                : problem?.Detail ?? problem?.Title ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }

    private static bool IsProblem(MediaTypeHeaderValue? contentType) =>
        contentType?.MediaType?.Equals("application/problem+json", StringComparison.OrdinalIgnoreCase) == true;

    private sealed record ProblemResponse
    {
        public string? Title { get; init; }
        public string? Detail { get; init; }
        public Dictionary<string, string[]>? Errors { get; init; }
    }
}
