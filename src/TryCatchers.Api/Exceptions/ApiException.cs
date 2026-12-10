using Microsoft.AspNetCore.Http;

namespace TryCatchers.Api.Exceptions;

/// <summary>
/// Base domain and application exception mapped directly to a standard HTTP error response.
/// </summary>
public class ApiException(
    int statusCode,
    string code,
    string message,
    object? details = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public object? Details { get; } = details;
}

public sealed class BadRequestException(string code, string message, object? details = null)
    : ApiException(StatusCodes.Status400BadRequest, code, message, details);

public sealed class UnauthorizedException(string code, string message, object? details = null)
    : ApiException(StatusCodes.Status401Unauthorized, code, message, details);

public sealed class ForbiddenException(string code, string message, object? details = null)
    : ApiException(StatusCodes.Status403Forbidden, code, message, details);

public sealed class NotFoundException(string code, string message, object? details = null)
    : ApiException(StatusCodes.Status404NotFound, code, message, details);

public sealed class ConflictException(string code, string message, object? details = null)
    : ApiException(StatusCodes.Status409Conflict, code, message, details);
