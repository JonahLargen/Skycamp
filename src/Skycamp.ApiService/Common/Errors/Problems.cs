using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using System.Diagnostics;
using System.Text.Json;

namespace Skycamp.ApiService.Common.Errors;

public static class Problems
{
    public const string ContentType = "application/problem+json";

    public static ProblemDetails Create(int status, string code, string? detail = null) => Describe(new ProblemDetails(), status, code, detail);

    public static ProblemDetails Validation(IEnumerable<ValidationFailure> failures, int status = StatusCodes.Status400BadRequest)
    {
        var errors = failures
            .GroupBy(f => JsonNamingPolicy.CamelCase.ConvertName(f.PropertyName), f => f.ErrorMessage)
            .ToDictionary(g => g.Key, g => g.Distinct().ToArray());

        return Describe(new HttpValidationProblemDetails(errors), status, "validation-failed", "One or more fields are invalid.");
    }

    // Fills in what the framework leaves out of the problems it creates, such as those for 401 and 404.
    public static void Complete(HttpContext httpContext, ProblemDetails problem)
    {
        var status = problem.Status ?? httpContext.Response.StatusCode;

        if (!problem.Extensions.ContainsKey("code"))
        {
            Describe(problem, status, CodeFor(status), problem.Detail);
        }

        problem.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
    }

    private static ProblemDetails Describe(ProblemDetails problem, int status, string code, string? detail)
    {
        problem.Type = $"urn:skycamp:error:{code}";
        problem.Title = ReasonPhrases.GetReasonPhrase(status);
        problem.Status = status;
        problem.Detail = detail;
        problem.Extensions["code"] = code;

        return problem;
    }

    private static string CodeFor(int status)
    {
        var reason = ReasonPhrases.GetReasonPhrase(status);

        return reason.Length == 0 ? $"http-{status}" : JsonNamingPolicy.KebabCaseLower.ConvertName(reason);
    }
}
