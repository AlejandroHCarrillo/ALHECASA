using Alhecasa.Application.Abstractions;
using Alhecasa.Domain.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;

namespace Alhecasa.Application.Advertising;

public interface IPublicAdvertisementService
{
    /// <summary>Los anuncios que se muestran hoy en una página, por orden de aparición.</summary>
    Task<IReadOnlyList<PublicAdvertisementDto>> ListAsync(AdPlacement placement, CancellationToken cancellationToken = default);

    /// <summary>
    /// Abre la imagen de un anuncio, o devuelve null si no existe, está eliminado o no tiene imagen. Se sirve aunque el anuncio no se
    /// esté mostrando (apagado, programado o vencido) para que el administrador pueda verla al editarlo: la dirección lleva un
    /// identificador que solo conoce quien lo administra o quien ya lo vio en una página.
    /// </summary>
    Task<AdvertisementImage?> OpenImageAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Suma una vista a cada anuncio visible de la lista.</summary>
    Task RegisterViewsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Suma un clic. Devuelve false si el anuncio no existe o no está visible.</summary>
    Task<bool> RegisterClickAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Lo que ve un visitante: no depende de la sesión. Solo se muestran los anuncios activos dentro de su vigencia y en la página
/// pedida. Las vistas y los clics son conteos simples, sin filtrar robots ni repeticiones: son una cifra de referencia.
/// </summary>
public sealed class PublicAdvertisementService(IAdvertisementRepository advertisements, IImageStorage storage, TimeProvider timeProvider)
    : IPublicAdvertisementService
{
    /// <summary>Máximo de anuncios que se devuelven para una barra lateral.</summary>
    public const int MaxPerSidebar = 6;

    /// <summary>Máximo de vistas que se aceptan en una sola solicitud.</summary>
    public const int MaxViewsPerRequest = 20;

    public async Task<IReadOnlyList<PublicAdvertisementDto>> ListAsync(AdPlacement placement, CancellationToken cancellationToken = default)
    {
        // Debe ser exactamente una página (no «ninguna» ni una combinación).
        if (!Enum.IsDefined(placement) || placement == AdPlacement.None)
        {
            throw new DomainException("The page for the advertisements is not valid.");
        }

        var items = await advertisements.ListVisibleAsync(placement, Today(), MaxPerSidebar, cancellationToken);
        return items.Select(ToPublic).ToList();
    }

    public async Task<AdvertisementImage?> OpenImageAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var advertisement = await advertisements.GetByIdAsync(id, cancellationToken);
        if (advertisement is not { ImageStorageKey: { } key, ImageContentType: { } contentType })
        {
            return null;
        }

        var content = await storage.OpenReadAsync(key, cancellationToken);

        // La clave es única por archivo (se genera al subirlo), así que sirve como versión de la imagen.
        return content is null ? null : new AdvertisementImage(content, contentType, key);
    }

    public async Task RegisterViewsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
    {
        var distinct = ids.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return;
        }

        if (distinct.Count > MaxViewsPerRequest)
        {
            throw new DomainException($"At most {MaxViewsPerRequest} advertisements can be reported at once.");
        }

        await advertisements.RegisterViewsAsync(distinct, Today(), cancellationToken);
    }

    public Task<bool> RegisterClickAsync(Guid id, CancellationToken cancellationToken = default) =>
        advertisements.RegisterClickAsync(id, Today(), cancellationToken);

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private static PublicAdvertisementDto ToPublic(Advertisement a) => new(a.Id, a.Title, a.Text, a.ButtonLabel, a.TargetUrl, a.HasImage);
}
