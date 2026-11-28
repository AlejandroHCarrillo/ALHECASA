using Alhecasa.Application.Advertising;
using Alhecasa.Application.Auth;
using Alhecasa.Application.Common;
using Alhecasa.Application.Properties;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Alhecasa.Api.Controllers;

/// <summary>Anuncios de la barra lateral derecha. Solo el administrador de plataforma.</summary>
[ApiController]
[Route("api/advertisements")]
[Authorize(Roles = RoleNames.PlatformAdmin)]
public sealed class AdvertisementsController(IAdvertisementService advertisementService) : ControllerBase
{
    // La imagen pesa hasta 5 MB más el sobrante del formato multipart.
    private const long ImageRequestBytes = PropertyImageRules.MaxBytes + (1024 * 1024);

    /// <summary>Lista los anuncios (activos, programados, vencidos y desactivados) con búsqueda por título o texto y paginación.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AdvertisementDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AdvertisementDto>>> GetPaged([FromQuery] AdvertisementListQuery query, CancellationToken cancellationToken) =>
        Ok(await advertisementService.GetPagedAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdvertisementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdvertisementDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await advertisementService.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType<AdvertisementDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdvertisementDto>> Create(SaveAdvertisementRequest request, CancellationToken cancellationToken)
    {
        var created = await advertisementService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdvertisementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdvertisementDto>> Update(Guid id, SaveAdvertisementRequest request, CancellationToken cancellationToken) =>
        Ok(await advertisementService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Eliminación lógica: el anuncio deja de mostrarse.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await advertisementService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Sube o reemplaza la imagen (campo <c>file</c>): JPEG, PNG o WebP de hasta 5 MB.</summary>
    [HttpPut("{id:guid}/image")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageRequestBytes)]
    [ProducesResponseType<AdvertisementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdvertisementDto>> SetImage(Guid id, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Business rule violated", Detail = "An image file is required." });
        }

        await using var stream = file.OpenReadStream();
        return Ok(await advertisementService.SetImageAsync(id, new ImageUpload(stream, file.Length), cancellationToken));
    }

    /// <summary>Quita la imagen del anuncio.</summary>
    [HttpDelete("{id:guid}/image")]
    [ProducesResponseType<AdvertisementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdvertisementDto>> RemoveImage(Guid id, CancellationToken cancellationToken) =>
        Ok(await advertisementService.RemoveImageAsync(id, cancellationToken));
}
