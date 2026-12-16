namespace TryCatchers.Application.Services.DTOs;

public sealed record ServiceResponse(
    string Id,
    string CategoryId,
    string CategoryName,
    string Name,
    string Description,
    int DurationMinutes,
    decimal Price,
    bool IsActive);
