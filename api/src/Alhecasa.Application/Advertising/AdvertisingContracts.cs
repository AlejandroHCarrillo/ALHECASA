using System.Numerics;
using Alhecasa.Application.Agencies;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;
using FluentValidation;

namespace Alhecasa.Application.Advertising;

/// <summary>Un anuncio tal como lo ve el administrador de plataforma.</summary>
/// <param name="Placements">Cada página donde se muestra, por separado.</param>
/// <param name="Status">Su situación hoy: activo, programado, vencido o desactivado.</param>
public sealed record AdvertisementDto(
    Guid Id,
    string Title,
    string? Text,
    string ButtonLabel,
    string TargetUrl,
    IReadOnlyList<AdPlacement> Placements,
    int SortOrder,
    DateOnly? StartsOn,
    DateOnly? EndsOn,
    bool IsActive,
    AdStatus Status,
    bool HasImage,
    long ViewCount,
    long ClickCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>Datos de un anuncio. La imagen se sube aparte.</summary>
public sealed record SaveAdvertisementRequest(
    string Title,
    string? Text,
    string ButtonLabel,
    string TargetUrl,
    IReadOnlyList<AdPlacement> Placements,
    int SortOrder,
    DateOnly? StartsOn,
    DateOnly? EndsOn,
    bool IsActive = true)
{
    internal AdvertisementData ToData() => new(
        Title,
        Text,
        ButtonLabel,
        TargetUrl,
        Placements.Aggregate(AdPlacement.None, (all, one) => all | one),
        SortOrder,
        StartsOn,
        EndsOn,
        IsActive);
}

public sealed record AdvertisementListQuery(string? Search = null, int Page = 1, int PageSize = 10)
{
    public const int MaxPageSize = 100;

    public AdvertisementListQuery Normalize() => this with
    {
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, MaxPageSize)
    };
}

/// <summary>Lo que un visitante ve de un anuncio. No incluye las cifras, las fechas ni dónde se muestra.</summary>
public sealed record PublicAdvertisementDto(Guid Id, string Title, string? Text, string ButtonLabel, string TargetUrl, bool HasImage);

/// <summary>Las vistas que una página acaba de mostrar.</summary>
public sealed record RegisterViewsRequest(IReadOnlyList<Guid> Ids);

/// <summary>Imagen lista para enviarse; <paramref name="ETag"/> cambia cuando cambia la imagen.</summary>
public sealed record AdvertisementImage(Stream Content, string ContentType, string ETag);

public sealed class SaveAdvertisementRequestValidator : AbstractValidator<SaveAdvertisementRequest>
{
    public SaveAdvertisementRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(AdvertisementLimits.Title);
        RuleFor(x => x.Text).MaximumLength(AdvertisementLimits.Text);
        RuleFor(x => x.ButtonLabel).NotEmpty().MaximumLength(AdvertisementLimits.ButtonLabel);

        // El enlace se publica: solo http o https (nunca javascript:, data:, etc.).
        RuleFor(x => x.TargetUrl)
            .NotEmpty()
            .MaximumLength(AdvertisementLimits.TargetUrl)
            .Must(value => AgencyRules.IsWebAddress(value))
            .WithMessage("'{PropertyName}' must be a web address that starts with http:// or https://.")
            .When(x => !string.IsNullOrWhiteSpace(x.TargetUrl));

        RuleFor(x => x.Placements).NotEmpty().WithMessage("Choose at least one page for the advertisement.");
        RuleForEach(x => x.Placements)
            .Must(IsSinglePlacement)
            .WithMessage("'{PropertyValue}' is not a valid page for an advertisement.");

        RuleFor(x => x.SortOrder).InclusiveBetween(0, AdvertisementLimits.MaxSortOrder);
        RuleFor(x => x.EndsOn)
            .GreaterThanOrEqualTo(x => x.StartsOn)
            .When(x => x.StartsOn is not null && x.EndsOn is not null)
            .WithMessage("The end date cannot be before the start date.");
    }

    private static bool IsSinglePlacement(AdPlacement placement) =>
        placement != AdPlacement.None
        && (placement & ~AdvertisementLimits.AllPlacements) == 0
        && BitOperations.PopCount((uint)placement) == 1;
}
