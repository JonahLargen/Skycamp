using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Skycamp.Web.Api;

public abstract class BaseApiClient
{
    protected static async Task<ApiResult> CreateApiResultAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return new ApiResult { IsSuccess = true };
        }

        return new ApiResult { IsSuccess = false, ErrorMessage = await ReadErrorAsync(response) };
    }

    protected static async Task<ApiDataResult<T>> CreateApiDataResultAsync<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            return new ApiDataResult<T> { IsSuccess = false, ErrorMessage = await ReadErrorAsync(response) };
        }

        var data = await response.Content.ReadFromJsonAsync<T>();

        if (data == null)
        {
            return new ApiDataResult<T> { IsSuccess = false, ErrorMessage = "Failed to deserialize response data." };
        }

        return new ApiDataResult<T> { IsSuccess = true, Data = data };
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.PreconditionFailed)
        {
            return "It was changed by someone else. Reload and try again.";
        }

        var fallback = response.ReasonPhrase is { Length: > 0 } reason ? reason : $"The request failed with status {(int)response.StatusCode}.";

        if (!IsProblem(response.Content.Headers.ContentType))
        {
            return fallback;
        }

        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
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
