using Alhecasa.Domain.Entities;

namespace Alhecasa.Application.Abstractions;

/// <summary>
/// La configuración del sitio. Es de la plataforma: no está aislada por inmobiliaria. Hay una sola fila; si todavía no existe,
/// el servicio la crea al primer guardado.
/// </summary>
public interface ISiteSettingsRepository
{
    /// <summary>La configuración guardada, o null si todavía no se ha capturado.</summary>
    Task<SiteSettings?> GetAsync(CancellationToken cancellationToken = default);

    Task AddAsync(SiteSettings settings, CancellationToken cancellationToken = default);
}
