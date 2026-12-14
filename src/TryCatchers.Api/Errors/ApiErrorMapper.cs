using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TryCatchers.Application.Exceptions;

namespace TryCatchers.Api.Errors;

/// <summary>
/// Centralizes creation and serialization of standard { code, message, details } API error responses.
/// </summary>
public static class ApiErrorMapper
{
    private const string DefaultValidationMessage = "One or more validation errors occurred.";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static ApiErrorResponse Create(string code, string message, object? details = null) =>
        new(code, message, details ?? new { });

    public static (string Code, string Message) MapStatusCode(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => ("INVALID_REQUEST", "Invalid request."),
        StatusCodes.Status401Unauthorized => ("UNAUTHORIZED", "Authentication is required."),
        StatusCodes.Status403Forbidden => ("FORBIDDEN", "You do not have permission to perform this action."),
        StatusCodes.Status404NotFound => ("NOT_FOUND", "The requested resource was not found."),
        StatusCodes.Status405MethodNotAllowed => ("METHOD_NOT_ALLOWED", "HTTP method not allowed for this route."),
        StatusCodes.Status413PayloadTooLarge => ("PAYLOAD_TOO_LARGE", "Request payload exceeds the allowed limit."),
        StatusCodes.Status415UnsupportedMediaType => ("UNSUPPORTED_MEDIA_TYPE", "Unsupported media type."),
        _ => ($"HTTP_{statusCode}", "Request failed.")
    };

    public static ApiErrorResponse FromValidationErrors(
        IDictionary<string, string[]> errors,
        string? message = null)
    {
        var normalized = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (key, messages) in errors)
        {
            var camelKey = ToCamelCasePath(key);
            if (normalized.TryGetValue(camelKey, out var existing))
            {
                normalized[camelKey] = [.. existing, .. messages];
            }
            else
            {
                normalized[camelKey] = messages;
            }
        }

        return Create(
            "VALIDATION_ERROR",
            string.IsNullOrWhiteSpace(message) ? DefaultValidationMessage : message,
            new { errors = normalized });
    }

    public static ApiErrorResponse FromModelState(ModelStateDictionary modelState)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (key, entry) in modelState)
        {
            if (entry.Errors.Count == 0)
            {
                continue;
            }

            var messages = entry.Errors
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Invalid value." : error.ErrorMessage)
                .ToArray();

            errors[key] = messages;
        }

        return FromValidationErrors(errors);
    }

    public static async Task WriteAsync(
        HttpContext context,
        int statusCode,
        string code,
        string message,
        object? details = null,
        CancellationToken cancellationToken = default)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var payload = Create(code, message, details);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions), cancellationToken);
    }

    private static string ToCamelCasePath(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return key;
        }

        return string.Join(
            '.',
            key.Split('.').Select(segment =>
                string.IsNullOrEmpty(segment) ? segment : JsonNamingPolicy.CamelCase.ConvertName(segment)));
    }
}
