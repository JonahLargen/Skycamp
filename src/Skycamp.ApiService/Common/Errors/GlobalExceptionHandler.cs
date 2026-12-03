using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Common.Errors;

public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblem(httpContext, exception);

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(exception, httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem
        });
    }

    private static ProblemDetails ToProblem(HttpContext httpContext, Exception exception) => exception switch
    {
        DomainException { Error: var error } => Problems.Create(StatusFor(error.Kind), error.Code, error.Detail),
        ValidationException validation => Problems.Validation(validation.Errors),
        DbUpdateConcurrencyException when HasPrecondition(httpContext) => Problems.Create(
            StatusFor(VersionErrors.Mismatch.Kind), VersionErrors.Mismatch.Code, VersionErrors.Mismatch.Detail),
        // A foreign key fails when what the change refers to was deleted, or something now refers to what it deletes.
        DbUpdateException update when update is DbUpdateConcurrencyException || update.IsForeignKeyViolation() => Problems.Create(
            StatusCodes.Status409Conflict, "concurrency-conflict", "The data was changed by someone else. Reload and try again."),
        DbUpdateException update when update.IsUniqueViolation() => Problems.Create(
            StatusCodes.Status409Conflict, "already-exists", "The same data was already saved by another request."),
        BadHttpRequestException badRequest => Problems.Create(badRequest.StatusCode, "bad-request"),
        _ => Problems.Create(StatusCodes.Status500InternalServerError, "internal-server-error")
    };

    // Another request got in between reading the entity and saving it.
    private static bool HasPrecondition(HttpContext httpContext) =>
        httpContext.Request.Headers.IfMatch is { Count: > 0 } header && header != "*";

    private static int StatusFor(ErrorKind kind) => kind switch
    {
        ErrorKind.Invalid => StatusCodes.Status400BadRequest,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorKind.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
        ErrorKind.Unprocessable => StatusCodes.Status422UnprocessableEntity,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    // The middleware does not log exceptions that a handler turns into a response.
    [LoggerMessage(LogLevel.Error, "{Method} {Path} failed")]
    private partial void LogUnhandled(Exception exception, string method, string path);
}
