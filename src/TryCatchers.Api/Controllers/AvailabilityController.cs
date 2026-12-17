using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Application.Exceptions;

namespace TryCatchers.Api.Controllers;

[ApiController]
[Route("api/availability")]
public sealed class AvailabilityController(IAvailabilityService availabilityService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<AvailabilityResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AvailabilityResponse>> Get(
        [FromQuery] string? professionalId,
        [FromQuery] string? serviceId,
        [FromQuery] string? date,
        CancellationToken cancellationToken)
    {
        var response = await availabilityService.GetAsync(
            professionalId ?? string.Empty,
            serviceId ?? string.Empty,
            date ?? string.Empty,
            cancellationToken);

        return Ok(response);
    }
}
