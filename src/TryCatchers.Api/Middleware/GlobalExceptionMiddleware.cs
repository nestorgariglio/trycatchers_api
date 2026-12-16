using TryCatchers.Api.Errors;
using TryCatchers.Application.Exceptions;

namespace TryCatchers.Api.Middleware;

/// <summary>
/// Converts thrown exceptions and empty framework error status codes into the standard
/// { code, message, details } JSON response.
/// </summary>
public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionMiddleware> logger,
    IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);

            if (!context.Response.HasStarted &&
                context.Response.StatusCode >= StatusCodes.Status400BadRequest &&
                string.IsNullOrEmpty(context.Response.ContentType) &&
                (context.Response.ContentLength is null or 0))
            {
                var (code, message) = ApiErrorMapper.MapStatusCode(context.Response.StatusCode);
                await ApiErrorMapper.WriteAsync(context, context.Response.StatusCode, code, message);
            }
        }
        catch (ApiException ex)
        {
            await ApiErrorMapper.WriteAsync(context, ex.StatusCode, ex.Code, ex.Message, ex.Details);
        }
        catch (BadHttpRequestException ex)
        {
            var (code, _) = ApiErrorMapper.MapStatusCode(ex.StatusCode);
            await ApiErrorMapper.WriteAsync(
                context,
                ex.StatusCode,
                code,
                "Invalid request payload.",
                environment.IsDevelopment() ? new { reason = ex.Message } : null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);

            var details = environment.IsDevelopment()
                ? new { exception = ex.GetType().Name, detail = ex.Message }
                : null;

            await ApiErrorMapper.WriteAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "INTERNAL_SERVER_ERROR",
                "An unexpected error occurred.",
                details);
        }
    }
}
