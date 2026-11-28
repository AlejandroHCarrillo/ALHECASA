using Alhecasa.Application.Abstractions;
using Alhecasa.Application.Common;
using Alhecasa.Domain.Entities;
using FluentValidation;

namespace Alhecasa.Application.Settings;

public interface ISiteSettingsService
{
    /// <summary>La configuración guardada (o los valores de partida si todavía no se ha capturado).</summary>
    Task<SiteSettingsDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Guarda la configuración. La primera vez la crea.</summary>
    Task<SiteSettingsDto> UpdateAsync(SaveSiteSettingsRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Configuración del sitio: los datos de la empresa que se muestran en el pie de página. Solo el administrador de plataforma
/// la consulta y la edita; los visitantes leen una versión pública (<see cref="IPublicSiteSettingsService"/>).
/// </summary>
public sealed class SiteSettingsService(
    ISiteSettingsRepository settings,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<SaveSiteSettingsRequest> validator) : ISiteSettingsService
{
    public async Task<SiteSettingsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        var saved = await settings.GetAsync(cancellationToken);
        return saved is null ? Empty() : ToDto(saved);
    }

    public async Task<SiteSettingsDto> UpdateAsync(SaveSiteSettingsRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var saved = await settings.GetAsync(cancellationToken);
        if (saved is null)
        {
            saved = new SiteSettings(request.ToData());
            await settings.AddAsync(saved, cancellationToken);
        }
        else
        {
            saved.Update(request.ToData());
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(saved);
    }

    private void EnsurePlatformAdmin()
    {
        if (!currentUser.IsPlatformAdmin)
        {
            throw new ForbiddenException("Only the platform administrator manages the site settings.");
        }
    }

    private static SiteSettingsDto Empty() => new(SiteSettingsRules.DefaultCompanyName, null, null, null, null, null, null, null, null, null, null);

    private static SiteSettingsDto ToDto(SiteSettings s) => new(
        s.CompanyName,
        s.ContactEmail,
        s.PrivacyEmail,
        s.WhatsAppNumber,
        s.SupportHours,
        s.Address,
        s.FacebookUrl,
        s.InstagramUrl,
        s.XUrl,
        s.YouTubeUrl,
        s.UpdatedAt);
}

public interface IPublicSiteSettingsService
{
    /// <summary>Los datos del pie de página. Sin configuración guardada, solo lleva el nombre de la plataforma.</summary>
    Task<PublicSiteSettingsDto> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>Lo que ve un visitante: no depende de la sesión.</summary>
public sealed class PublicSiteSettingsService(ISiteSettingsRepository settings) : IPublicSiteSettingsService
{
    public async Task<PublicSiteSettingsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var s = await settings.GetAsync(cancellationToken);
        if (s is null)
        {
            return new PublicSiteSettingsDto(SiteSettingsRules.DefaultCompanyName, null, null, null, null, null, null, null, null, null);
        }

        return new PublicSiteSettingsDto(
            s.CompanyName,
            s.ContactEmail,
            s.PrivacyEmail ?? s.ContactEmail,
            s.WhatsAppNumber,
            s.SupportHours,
            s.Address,
            s.FacebookUrl,
            s.InstagramUrl,
            s.XUrl,
            s.YouTubeUrl);
    }
}
