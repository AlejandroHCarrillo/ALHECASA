using Alhecasa.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Alhecasa.Api.Controllers;

/// <summary>Los datos del pie de página que ve un visitante. No requiere sesión.</summary>
[ApiController]
[Route("api/public/settings")]
[AllowAnonymous]
[EnableRateLimiting("public")]
public sealed class PublicSiteSettingsController(IPublicSiteSettingsService publicSiteSettings) : ControllerBase
{
    /// <summary>Razón social, contacto, horario, domicilio y redes. Lo que no esté capturado viene vacío.</summary>
    [HttpGet]
    [ProducesResponseType<PublicSiteSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PublicSiteSettingsDto>> Get(CancellationToken cancellationToken) =>
        Ok(await publicSiteSettings.GetAsync(cancellationToken));
}
