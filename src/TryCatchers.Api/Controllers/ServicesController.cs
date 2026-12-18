using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TryCatchers.Application.Auth;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Services.DTOs;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Domain.Users;

namespace TryCatchers.Api.Controllers;

[ApiController]
[Route("api/services")]
public sealed class ServicesController(IServiceService serviceService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<ServiceStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ServiceResponse>>> List(
        [FromQuery] string? search,
        [FromQuery] string? categoryId,
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (includeInactive)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                throw new UnauthorizedException("UNAUTHORIZED", "Authentication is required.");
            }

            if (!User.IsInRole(UserRoles.Admin))
            {
                throw new ForbiddenException("FORBIDDEN", "Only administrators can include inactive services.");
            }
        }

        var response = await serviceService.ListAsync(
            search,
            categoryId,
            includeInactive,
            cancellationToken);

        return Ok(response);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ServiceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] CreateServiceRequest request,
        CancellationToken cancellationToken)
    {
        var response = await serviceService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ServiceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceStatusResponse>> UpdateStatus(
        string id,
        [FromBody] UpdateServiceRequest request,
        CancellationToken cancellationToken)
    {
        var response = await serviceService.UpdateAsync(id, request, cancellationToken);
        return Ok(response);
    }

    [HttpPatch("{id}/status")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ServiceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceResponse>> UpdateStatus(
        string id,
        [FromBody] UpdateServiceStatusRequest request,
        CancellationToken cancellationToken)
    {
        var response = await serviceService.UpdateStatusAsync(
            id,
           request.IsActive!.Value,
            cancellationToken);

        return Ok(response);
    }
}
