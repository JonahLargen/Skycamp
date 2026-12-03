using FastEndpoints;

namespace Skycamp.ApiService.Common.Endpoints;

public abstract class MessageEndpoint<TRequest, TResponse, TMessage, TResult> : Endpoint<TRequest, TResponse>
    where TRequest : notnull
    where TMessage : ICommand<TResult>
{
    public abstract TMessage MapToMessage(TRequest r);

    public abstract TResponse MapFromResult(TResult e);

    public override async Task HandleAsync(TRequest req, CancellationToken ct)
    {
        var result = await MapToMessage(req).ExecuteAsync(ct);

        await Send.OkAsync(MapFromResult(result), ct);
    }
}

public abstract class MessageEndpointWithoutRequest<TResponse, TMessage, TResult> : EndpointWithoutRequest<TResponse>
    where TMessage : ICommand<TResult>
{
    public abstract TMessage MapToMessage();

    public abstract TResponse MapFromResult(TResult e);

    public override async Task HandleAsync(CancellationToken ct)
    {
        var result = await MapToMessage().ExecuteAsync(ct);

        await Send.OkAsync(MapFromResult(result), ct);
    }
}

public abstract class MessageEndpointWithoutResponse<TRequest, TMessage> : Endpoint<TRequest>
    where TRequest : notnull
    where TMessage : ICommand
{
    public abstract TMessage MapToMessage(TRequest r);

    public override async Task HandleAsync(TRequest req, CancellationToken ct)
    {
        await MapToMessage(req).ExecuteAsync(ct);
        await Send.ResultAsync(Results.StatusCode(StatusCodes.Status200OK));
    }
}
