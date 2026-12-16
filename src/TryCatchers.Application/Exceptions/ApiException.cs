namespace TryCatchers.Application.Exceptions;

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
    : ApiException(400, code, message, details);

public sealed class UnauthorizedException(string code, string message, object? details = null)
    : ApiException(401, code, message, details);

public sealed class ForbiddenException(string code, string message, object? details = null)
    : ApiException(403, code, message, details);

public sealed class NotFoundException(string code, string message, object? details = null)
    : ApiException(404, code, message, details);

public sealed class ConflictException(string code, string message, object? details = null)
    : ApiException(409, code, message, details);
