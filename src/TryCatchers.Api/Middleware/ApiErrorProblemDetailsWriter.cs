using Microsoft.AspNetCore.Mvc;
using TryCatchers.Api.Errors;
using TryCatchers.Application.Exceptions;

namespace TryCatchers.Api.Middleware;

/// <summary>
/// Writes ASP.NET Core ProblemDetails and ValidationProblem responses using the standard API error envelope.
/// </summary>
internal sealed class ApiErrorProblemDetailsWriter : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var httpContext = context.HttpContext;
        var problem = context.ProblemDetails;
        var statusCode = problem.Status ?? httpContext.Response.StatusCode;
        if (statusCode < StatusCodes.Status400BadRequest)
        {
            statusCode = StatusCodes.Status500InternalServerError;
        }

        ApiErrorResponse payload = problem switch
        {
            HttpValidationProblemDetails validation =>
                ApiErrorMapper.FromValidationErrors(validation.Errors, validation.Title),
            _ => BuildGenericProblemError(problem, statusCode)
        };

        return new ValueTask(ApiErrorMapper.WriteAsync(
            httpContext,
            statusCode,
            payload.Code,
            payload.Message,
            payload.Details,
            httpContext.RequestAborted));
    }

    private static ApiErrorResponse BuildGenericProblemError(ProblemDetails problem, int statusCode)
    {
        var (defaultCode, defaultMessage) = ApiErrorMapper.MapStatusCode(statusCode);
        var code = problem.Extensions.TryGetValue("code", out var rawCode) &&
                   rawCode is string customCode &&
                   !string.IsNullOrWhiteSpace(customCode)
            ? customCode
            : defaultCode;

        var message = string.IsNullOrWhiteSpace(problem.Title) ? defaultMessage : problem.Title;
        object? details = string.IsNullOrWhiteSpace(problem.Detail)
            ? null
            : new { detail = problem.Detail };

        return ApiErrorMapper.Create(code, message, details);
    }
}
