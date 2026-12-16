using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TryCatchers.Application.Auth;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Professionals.DTOs;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Domain.Users;

namespace TryCatchers.Api.Controllers;

[ApiController]
[Route("api/professionals")]
public sealed class ProfessionalsController(IProfessionalService professionalService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<ProfessionalResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ProfessionalResponse>>> List(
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
                throw new ForbiddenException("FORBIDDEN", "Only administrators can include inactive professionals.");
            }
        }

        var response = await professionalService.ListAsync(includeInactive, cancellationToken);
        return Ok(response);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ProfessionalResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] CreateProfessionalRequest request,
        CancellationToken cancellationToken)
    {
        var response = await professionalService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ProfessionalResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProfessionalResponse>> Update(
        string id,
        [FromBody] UpdateProfessionalRequest request,
        CancellationToken cancellationToken)
    {
        var response = await professionalService.UpdateAsync(id, request, cancellationToken);
        return Ok(response);
    }

    [HttpPatch("{id}/status")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ProfessionalStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProfessionalStatusResponse>> UpdateStatus(
        string id,
        [FromBody] UpdateProfessionalStatusRequest request,
        CancellationToken cancellationToken)
    {
        var response = await professionalService.UpdateStatusAsync(id, request, cancellationToken);
        return Ok(response);
    }
}
