using Alhecasa.Domain.Common;
using Alhecasa.Domain.Enums;

namespace Alhecasa.Domain.Entities;

/// <summary>Datos editables de un anuncio.</summary>
/// <param name="Placements">Páginas donde se muestra. Debe haber al menos una.</param>
/// <param name="SortOrder">Orden de aparición en la barra: el menor primero.</param>
/// <param name="StartsOn">Primer día (incluido) en que se muestra. Nulo = desde ya.</param>
/// <param name="EndsOn">Último día (incluido) en que se muestra. Nulo = sin fin.</param>
public sealed record AdvertisementData(
    string Title,
    string? Text,
    string ButtonLabel,
    string TargetUrl,
    AdPlacement Placements,
    int SortOrder,
    DateOnly? StartsOn,
    DateOnly? EndsOn,
    bool IsActive = true);

/// <summary>Longitudes y topes de los anuncios. Los usan la validación de la API y el esquema de la base.</summary>
public static class AdvertisementLimits
{
    public const int Title = 100;
    public const int Text = 300;
    public const int ButtonLabel = 40;
    public const int TargetUrl = 500;
    public const int MaxSortOrder = 9999;

    /// <summary>Todas las páginas donde puede ir un anuncio.</summary>
    public const AdPlacement AllPlacements =
        AdPlacement.Landing | AdPlacement.Zones | AdPlacement.PropertyDetail | AdPlacement.AgencyPage | AdPlacement.Workspace;
}

/// <summary>
/// Un anuncio de la barra lateral derecha. Es del catálogo de la plataforma (no pertenece a una inmobiliaria): solo el administrador
/// de plataforma lo administra. Es una tarjeta con imagen opcional, título, texto corto y un botón con enlace. Se muestra solo si
/// está activo, dentro de su vigencia y en una de las páginas elegidas; lleva el conteo de vistas y de clics.
/// </summary>
public class Advertisement : BaseEntity
{
    private Advertisement()
    {
    }

    public Advertisement(AdvertisementData data) => Apply(data);

    public string Title { get; private set; } = string.Empty;

    public string? Text { get; private set; }

    public string ButtonLabel { get; private set; } = string.Empty;

    /// <summary>Siempre una dirección http o https absoluta.</summary>
    public string TargetUrl { get; private set; } = string.Empty;

    public AdPlacement Placements { get; private set; }

    public int SortOrder { get; private set; }

    public DateOnly? StartsOn { get; private set; }

    public DateOnly? EndsOn { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>Clave del archivo de la imagen en el almacenamiento, o null si no tiene.</summary>
    public string? ImageStorageKey { get; private set; }

    public string? ImageContentType { get; private set; }

    public bool HasImage => ImageStorageKey is not null;

    /// <summary>Veces que se mostró en una página. El conteo lo suma el repositorio con una sola instrucción, no esta entidad.</summary>
    public long ViewCount { get; private set; }

    /// <summary>Veces que alguien pulsó su botón o su imagen.</summary>
    public long ClickCount { get; private set; }

    public void Update(AdvertisementData data) => Apply(data);

    /// <summary>Si el anuncio se muestra en el día indicado (activo y dentro de su vigencia).</summary>
    public bool IsVisibleOn(DateOnly today) => StatusOn(today) == AdStatus.Active;

    public AdStatus StatusOn(DateOnly today)
    {
        if (!IsActive)
        {
            return AdStatus.Inactive;
        }

        if (StartsOn is { } start && today < start)
        {
            return AdStatus.Scheduled;
        }

        return EndsOn is { } end && today > end ? AdStatus.Expired : AdStatus.Active;
    }

    /// <summary>Fija la imagen nueva y devuelve la clave de la anterior (para borrar su archivo), o null si no había.</summary>
    public string? SetImage(string storageKey, string contentType)
    {
        var previous = ImageStorageKey;
        ImageStorageKey = storageKey;
        ImageContentType = contentType;
        return previous;
    }

    /// <summary>Quita la imagen y devuelve la clave del archivo que tenía, o null si no había.</summary>
    public string? RemoveImage()
    {
        var previous = ImageStorageKey;
        ImageStorageKey = null;
        ImageContentType = null;
        return previous;
    }

    private void Apply(AdvertisementData data)
    {
        if (string.IsNullOrWhiteSpace(data.Title))
        {
            throw new DomainException("The advertisement title is required.");
        }

        if (string.IsNullOrWhiteSpace(data.ButtonLabel))
        {
            throw new DomainException("The button label is required.");
        }

        if (!IsWebAddress(data.TargetUrl))
        {
            throw new DomainException("The target address must start with http:// or https://.");
        }

        if (data.Placements == AdPlacement.None || (data.Placements & ~AdvertisementLimits.AllPlacements) != 0)
        {
            throw new DomainException("Choose at least one valid page for the advertisement.");
        }

        if (data.SortOrder is < 0 or > AdvertisementLimits.MaxSortOrder)
        {
            throw new DomainException($"The order must be between 0 and {AdvertisementLimits.MaxSortOrder}.");
        }

        if (data.StartsOn is { } start && data.EndsOn is { } end && end < start)
        {
            throw new DomainException("The end date cannot be before the start date.");
        }

        Title = data.Title.Trim();
        Text = string.IsNullOrWhiteSpace(data.Text) ? null : data.Text.Trim();
        ButtonLabel = data.ButtonLabel.Trim();
        TargetUrl = data.TargetUrl.Trim();
        Placements = data.Placements;
        SortOrder = data.SortOrder;
        StartsOn = data.StartsOn;
        EndsOn = data.EndsOn;
        IsActive = data.IsActive;
    }

    /// <summary>Solo se admiten http y https: el enlace se publica y no puede ser <c>javascript:</c>, <c>data:</c>, etc.</summary>
    private static bool IsWebAddress(string? value) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host);
}
