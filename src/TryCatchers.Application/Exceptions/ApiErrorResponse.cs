namespace TryCatchers.Application.Exceptions;

/// <summary>
/// Standard HTTP error payload agreed across API and frontend contracts.
/// </summary>
public sealed record ApiErrorResponse(string Code, string Message, object? Details = null);
