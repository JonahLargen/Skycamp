using FastEndpoints;
using FluentValidation;
using System.Text.Json;

namespace Skycamp.ApiService.Common.Cqrs;

public sealed class ValidationMiddleware<TMessage, TResult>(IEnumerable<IValidator<TMessage>> validators) : ICommandMiddleware<TMessage, TResult>
    where TMessage : FastEndpoints.ICommand<TResult>
{
    public async Task<TResult> ExecuteAsync(TMessage command, CommandDelegate<TResult> next, CancellationToken ct)
    {
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(command, ct);

            if (!result.IsValid)
            {
                // Messages use the property names of their requests, which clients know in camel case.
                foreach (var failure in result.Errors)
                {
                    failure.PropertyName = JsonNamingPolicy.CamelCase.ConvertName(failure.PropertyName);
                    ValidationContext.Instance.AddError(failure);
                }

                ValidationContext.Instance.ThrowIfAnyErrors();
            }
        }

        return await next();
    }
}
