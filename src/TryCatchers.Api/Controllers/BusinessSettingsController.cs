using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TryCatchers.Application.Auth;
using TryCatchers.Application.BusinessSettings.DTOs;
using TryCatchers.Application.BusinessSettings.Interfaces;
using TryCatchers.Application.Exceptions;

namespace TryCatchers.Api.Controllers;

[ApiController]
[Route("api/business-settings")]
public class BusinessSettingsController : ControllerBase
{
    private readonly IBusinessSettingsService _service;

    public BusinessSettingsController(IBusinessSettingsService service)
    {
        _service = service;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(
        CancellationToken cancellationToken)
    {
        var settings = await _service.GetAsync(cancellationToken);

        if (settings is null)
        {
            throw new NotFoundException(
                "BUSINESS_SETTINGS_NOT_FOUND",
                "No se encontró la configuración del negocio.");
        }

        return Ok(settings);
    }

    [HttpPut]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public async Task<IActionResult> Update(
        [FromBody] UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var updatedSettings = await _service.UpdateAsync(
            request,
            cancellationToken);

        return Ok(updatedSettings);
    }
}