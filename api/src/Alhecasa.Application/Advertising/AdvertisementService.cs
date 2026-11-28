using Alhecasa.Application.Abstractions;
using Alhecasa.Application.Common;
using Alhecasa.Application.Properties;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;
using FluentValidation;

namespace Alhecasa.Application.Advertising;

public interface IAdvertisementService
{
    Task<PagedResult<AdvertisementDto>> GetPagedAsync(AdvertisementListQuery query, CancellationToken cancellationToken = default);

    Task<AdvertisementDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdvertisementDto> CreateAsync(SaveAdvertisementRequest request, CancellationToken cancellationToken = default);

    Task<AdvertisementDto> UpdateAsync(Guid id, SaveAdvertisementRequest request, CancellationToken cancellationToken = default);

    /// <summary>Eliminación lógica. Se conserva el archivo de la imagen y las cifras, pero el anuncio deja de mostrarse.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Sube o reemplaza la imagen (JPEG, PNG o WebP de hasta 5 MB).</summary>
    Task<AdvertisementDto> SetImageAsync(Guid id, ImageUpload upload, CancellationToken cancellationToken = default);

    /// <summary>Quita la imagen. Si no tenía, no hace nada.</summary>
    Task<AdvertisementDto> RemoveImageAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Administración de los anuncios de la barra lateral. Solo el administrador de plataforma: los anuncios son de la plataforma,
/// no de una inmobiliaria. La «hoy» de la vigencia es la fecha UTC.
/// </summary>
public sealed class AdvertisementService(
    IAdvertisementRepository advertisements,
    IUnitOfWork unitOfWork,
    IImageStorage imageStorage,
    ICurrentUser currentUser,
    IValidator<SaveAdvertisementRequest> validator,
    TimeProvider timeProvider) : IAdvertisementService
{
    public async Task<PagedResult<AdvertisementDto>> GetPagedAsync(AdvertisementListQuery query, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        query = query.Normalize();

        var page = await advertisements.GetPagedAsync(query.Search, query.Page, query.PageSize, cancellationToken);
        var today = Today();
        return page.Map(a => ToDto(a, today));
    }

    public async Task<AdvertisementDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        return ToDto(await FindAsync(id, cancellationToken), Today());
    }

    public async Task<AdvertisementDto> CreateAsync(SaveAdvertisementRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var advertisement = new Advertisement(request.ToData());
        await advertisements.AddAsync(advertisement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(advertisement, Today());
    }

    public async Task<AdvertisementDto> UpdateAsync(Guid id, SaveAdvertisementRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var advertisement = await FindAsync(id, cancellationToken);
        advertisement.Update(request.ToData());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(advertisement, Today());
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();

        var advertisement = await FindAsync(id, cancellationToken);
        advertisement.MarkAsDeleted(timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<AdvertisementDto> SetImageAsync(Guid id, ImageUpload upload, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        var advertisement = await FindAsync(id, cancellationToken);

        // Se valida antes de tocar el almacenamiento, para no dejar archivos a medias.
        var format = PropertyImageRules.Validate(upload);

        var key = $"{Guid.CreateVersion7():N}.{format.Extension}";
        upload.Content.Position = 0;
        await imageStorage.SaveAsync(key, upload.Content, cancellationToken);

        string? previous;
        try
        {
            previous = advertisement.SetImage(key, format.ContentType);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Si no se pudo guardar en la base, el archivo nuevo no tiene dueño.
            await imageStorage.DeleteAsync(key, CancellationToken.None);
            throw;
        }

        // La base ya quedó guardada: un archivo viejo que no se pueda borrar queda huérfano, pero no invalida la operación.
        if (previous is not null)
        {
            await imageStorage.DeleteAsync(previous, cancellationToken);
        }

        return ToDto(advertisement, Today());
    }

    public async Task<AdvertisementDto> RemoveImageAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsurePlatformAdmin();
        var advertisement = await FindAsync(id, cancellationToken);

        var previous = advertisement.RemoveImage();
        if (previous is not null)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await imageStorage.DeleteAsync(previous, cancellationToken);
        }

        return ToDto(advertisement, Today());
    }

    private async Task<Advertisement> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await advertisements.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException("Advertisement not found.");

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private void EnsurePlatformAdmin()
    {
        if (!currentUser.IsPlatformAdmin)
        {
            throw new ForbiddenException("Only the platform administrator manages advertisements.");
        }
    }

    internal static AdvertisementDto ToDto(Advertisement a, DateOnly today) => new(
        a.Id,
        a.Title,
        a.Text,
        a.ButtonLabel,
        a.TargetUrl,
        SplitPlacements(a.Placements),
        a.SortOrder,
        a.StartsOn,
        a.EndsOn,
        a.IsActive,
        a.StatusOn(today),
        a.HasImage,
        a.ViewCount,
        a.ClickCount,
        a.CreatedAt,
        a.UpdatedAt);

    /// <summary>Cada página activada, en un orden estable.</summary>
    internal static IReadOnlyList<AdPlacement> SplitPlacements(AdPlacement placements) =>
        Enum.GetValues<AdPlacement>().Where(p => p != AdPlacement.None && placements.HasFlag(p)).ToList();
}
