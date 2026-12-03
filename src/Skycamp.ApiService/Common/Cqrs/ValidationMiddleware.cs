using FastEndpoints;
using FluentValidation;

namespace Skycamp.ApiService.Common.Cqrs;

public sealed class ValidationMiddleware<TMessage, TResult>(IEnumerable<IValidator<TMessage>> validators) : ICommandMiddleware<TMessage, TResult>
    where TMessage : FastEndpoints.ICommand<TResult>
{
    public async Task<TResult> ExecuteAsync(TMessage command, CommandDelegate<TResult> next, CancellationToken ct)
    {
        foreach (var validator in validators)
        {
            await validator.ValidateAndThrowAsync(command, ct);
        }

        return await next();
    }
}
