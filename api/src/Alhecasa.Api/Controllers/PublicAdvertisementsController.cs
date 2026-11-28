using Alhecasa.Application.Advertising;
using Alhecasa.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;

namespace Alhecasa.Api.Controllers;

/// <summary>Los anuncios de la barra lateral que ve un visitante. No requiere sesión.</summary>
[ApiController]
[Route("api/public/ads")]
[AllowAnonymous]
[EnableRateLimiting("public")]
public sealed class PublicAdvertisementsController(IPublicAdvertisementService publicAdvertisements) : ControllerBase
{
    /// <summary>
    /// Los anuncios que se muestran hoy en una página (<c>placement</c>: <c>Landing</c>, <c>Zones</c>, <c>PropertyDetail</c>,
    /// <c>AgencyPage</c> o <c>Workspace</c>), por orden de aparición. Solo activos y dentro de su vigencia.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PublicAdvertisementDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<PublicAdvertisementDto>>> List([FromQuery] AdPlacement placement, CancellationToken cancellationToken) =>
        Ok(await publicAdvertisements.ListAsync(placement, cancellationToken));

    /// <summary>Imagen de un anuncio. 404 si no existe, está eliminado o no tiene imagen. Se sirve aunque el anuncio no se esté mostrando.</summary>
    [HttpGet("{id:guid}/image")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetImage(Guid id, CancellationToken cancellationToken)
    {
        var image = await publicAdvertisements.OpenImageAsync(id, cancellationToken);
        if (image is null)
        {
            return NotFound();
        }

        // La imagen puede cambiar en la misma dirección: el navegador la revalida con el ETag (sale 304 si no cambió).
        Response.Headers[HeaderNames.CacheControl] = "public, no-cache";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        return File(image.Content, image.ContentType, lastModified: null, entityTag: new EntityTagHeaderValue($"\"{image.ETag}\""));
    }

    /// <summary>Suma una vista a cada anuncio de la lista (los que no estén visibles se ignoran). Máximo 20 por solicitud.</summary>
    [HttpPost("views")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterViews(RegisterViewsRequest request, CancellationToken cancellationToken)
    {
        await publicAdvertisements.RegisterViewsAsync(request.Ids ?? [], cancellationToken);
        return NoContent();
    }

    /// <summary>Suma un clic al anuncio. 404 si no existe o no está visible.</summary>
    [HttpPost("{id:guid}/click")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RegisterClick(Guid id, CancellationToken cancellationToken) =>
        await publicAdvertisements.RegisterClickAsync(id, cancellationToken) ? NoContent() : NotFound();
}
