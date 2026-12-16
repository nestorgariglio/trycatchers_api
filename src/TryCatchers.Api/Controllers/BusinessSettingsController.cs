using Microsoft.AspNetCore.Mvc;
using TryCatchers.Api.DTOs;
using TryCatchers.Api.Services;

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
    public async Task<IActionResult> Get()
    {
        var settings = await _service.GetAsync();

        if (settings is null)
        {
            return NotFound(new
            {
                message = "No se encontró la configuración del negocio."
            });
        }

        return Ok(settings);
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        [FromBody] UpdateBusinessSettingsRequest request)
    {
        var errors = await _service.UpdateAsync(request);

        if (errors.Count > 0)
        {
            return BadRequest(new
            {
                message = "La configuración contiene errores.",
                errors
            });
        }

        return NoContent();
    }
}
