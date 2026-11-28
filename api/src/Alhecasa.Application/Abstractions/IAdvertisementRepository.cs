using Alhecasa.Application.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;

namespace Alhecasa.Application.Abstractions;

/// <summary>
/// Anuncios de la barra lateral. Son del catálogo de la plataforma: no están aislados por inmobiliaria y los eliminados
/// se excluyen aquí, no con un filtro global (igual que los planes).
/// </summary>
public interface IAdvertisementRepository
{
    Task<Advertisement?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Todos los anuncios no eliminados (activos, inactivos, programados y vencidos), por orden de aparición.</summary>
    Task<PagedResult<Advertisement>> GetPagedAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Los anuncios que se muestran hoy en una página (activos, dentro de su vigencia), por orden de aparición.</summary>
    Task<IReadOnlyList<Advertisement>> ListVisibleAsync(AdPlacement placement, DateOnly today, int limit, CancellationToken cancellationToken = default);

    Task AddAsync(Advertisement advertisement, CancellationToken cancellationToken = default);

    /// <summary>Suma una vista a cada anuncio visible hoy de la lista. Los demás se ignoran. Es una sola instrucción, sin perder sumas simultáneas.</summary>
    Task RegisterViewsAsync(IReadOnlyCollection<Guid> ids, DateOnly today, CancellationToken cancellationToken = default);

    /// <summary>Suma un clic a un anuncio visible hoy. Devuelve false si no existe o no está visible.</summary>
    Task<bool> RegisterClickAsync(Guid id, DateOnly today, CancellationToken cancellationToken = default);
}
