using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using OrderManagement.Application.Common.Results;
using System.Diagnostics;

namespace OrderManagement.Api.Common.Results;

public static class ResultExtensions
{
    public static IResult ToHttpFailure(
        this Result result,
        HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(httpContext);

        if (result.IsSuccess)
        {
            throw new InvalidOperationException(
                "A successful Application result cannot be mapped to an HTTP failure.");
        }

        var error = result.Error;

        // Authentication failures must be delegated to the configured scheme.
        // They do not guarantee a Problem Details response body.
        return error.Type switch
        {
            ErrorType.Validation => CreateProblem(
                error, StatusCodes.Status400BadRequest, httpContext),

            ErrorType.NotFound => CreateProblem(
                error, StatusCodes.Status404NotFound, httpContext),

            ErrorType.Conflict => CreateProblem(
                error, StatusCodes.Status409Conflict, httpContext),

            ErrorType.Unauthorized => TypedResults.Challenge(),

            ErrorType.Forbidden => TypedResults.Forbid(),

            ErrorType.Failure => CreateProblem(
                error, StatusCodes.Status500InternalServerError, httpContext),

            _ => throw new InvalidOperationException(
                "The Application result contains an unsupported failure classification.")
        };
    }

    private static ProblemHttpResult CreateProblem(
        Error error,
        int statusCode,
        HttpContext httpContext)
    {
        var isInternalFailure =
            statusCode == StatusCodes.Status500InternalServerError;

        // Validation, NotFound and Conflict errors are explicitly public
        // Application errors. Their codes and descriptions must be safe for clients.
        // General failures are not assumed to be public, so redact both fields.
        var problem = new ProblemDetails
        {
            Type = "about:blank",
            Title = ReasonPhrases.GetReasonPhrase(statusCode),
            Status = statusCode,
            Detail = isInternalFailure
                ? "An unexpected error occurred while processing the request."
                : error.Description
        };

        problem.Extensions["code"] = isInternalFailure
            ? "General.Failure"
            : error.Code;

        problem.Extensions["traceId"] = Activity.Current?.Id
            ?? httpContext.TraceIdentifier;

        return TypedResults.Problem(problem);
    }
}
