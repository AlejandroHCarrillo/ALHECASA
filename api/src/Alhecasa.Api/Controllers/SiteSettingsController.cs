using Alhecasa.Application.Auth;
using Alhecasa.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Alhecasa.Api.Controllers;

/// <summary>Configuración del sitio (razón social, contacto, horario y redes del pie de página). Solo el administrador de plataforma.</summary>
[ApiController]
[Route("api/settings")]
[Authorize(Roles = RoleNames.PlatformAdmin)]
public sealed class SiteSettingsController(ISiteSettingsService siteSettings) : ControllerBase
{
    /// <summary>La configuración guardada, o los valores de partida si todavía no se ha capturado.</summary>
    [HttpGet]
    [ProducesResponseType<SiteSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SiteSettingsDto>> Get(CancellationToken cancellationToken) =>
        Ok(await siteSettings.GetAsync(cancellationToken));

    /// <summary>Guarda la configuración completa. Lo que se deje vacío no se muestra en el pie de página.</summary>
    [HttpPut]
    [ProducesResponseType<SiteSettingsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SiteSettingsDto>> Update(SaveSiteSettingsRequest request, CancellationToken cancellationToken) =>
        Ok(await siteSettings.UpdateAsync(request, cancellationToken));
}
