using FastEndpoints;
using Microsoft.AspNetCore.Http.Headers;
using Microsoft.Net.Http.Headers;
using Skycamp.ApiService.Common.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Skycamp.ApiService.Common.Endpoints;

// Answers 304 when the client already holds the representation. Runs after the query, so access is always checked.
public abstract class ConditionalGetEndpoint<TRequest, TResponse, TMessage, TResult> : MessageEndpoint<TRequest, TResponse, TMessage, TResult>
    where TRequest : notnull
    where TMessage : FastEndpoints.ICommand<TResult>
{
    protected virtual string VersionOf(TResponse response) => "";

    public override async Task HandleAsync(TRequest req, CancellationToken ct)
    {
        var response = MapFromResult(await MapToMessage(req).ExecuteAsync(ct));
        var hash = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(response)).AsSpan(0, 16));
        var tag = new EntityTagHeaderValue(EntityVersion.FormatETag(VersionOf(response), hash));
        var headers = HttpContext.Response.GetTypedHeaders();

        headers.ETag = tag;
        headers.CacheControl = new CacheControlHeaderValue { Private = true, NoCache = true };
        headers.Append(HeaderNames.Vary, HeaderNames.Authorization);

        if (IsHeld(HttpContext.Request.GetTypedHeaders(), tag))
        {
            await Send.ResultAsync(Results.StatusCode(StatusCodes.Status304NotModified));
            return;
        }

        await Send.OkAsync(response, ct);
    }

    private static bool IsHeld(RequestHeaders request, EntityTagHeaderValue tag) =>
        request.IfNoneMatch.Any(t => t.Equals(EntityTagHeaderValue.Any) || t.Compare(tag, useStrongComparison: false));
}
