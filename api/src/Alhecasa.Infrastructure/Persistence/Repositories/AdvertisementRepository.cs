using Alhecasa.Application.Abstractions;
using Alhecasa.Application.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Alhecasa.Infrastructure.Persistence.Repositories;

internal sealed class AdvertisementRepository(AlhecasaDbContext db) : IAdvertisementRepository
{
    public Task<Advertisement?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Advertisements.FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, cancellationToken);

    public async Task<PagedResult<Advertisement>> GetPagedAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var source = db.Advertisements.AsNoTracking().Where(a => !a.IsDeleted);

        if (search is not null)
        {
            var pattern = $"%{EscapeLike(search)}%";
            source = source.Where(a =>
                EF.Functions.Like(a.Title, pattern, "\\")
                || (a.Text != null && EF.Functions.Like(a.Text, pattern, "\\")));
        }

        var total = await source.CountAsync(cancellationToken);

        var items = await source
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Title).ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Advertisement>(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<Advertisement>> ListVisibleAsync(AdPlacement placement, DateOnly today, int limit, CancellationToken cancellationToken = default) =>
        await VisibleOn(today)
            .Where(a => (a.Placements & placement) != 0)
            .AsNoTracking()
            .OrderBy(a => a.SortOrder).ThenBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Advertisement advertisement, CancellationToken cancellationToken = default) =>
        await db.Advertisements.AddAsync(advertisement, cancellationToken);

    // Las cifras se suman en la base con una sola instrucción: dos visitantes a la vez no se pisan.
    public async Task RegisterViewsAsync(IReadOnlyCollection<Guid> ids, DateOnly today, CancellationToken cancellationToken = default) =>
        await VisibleOn(today)
            .Where(a => ids.Contains(a.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ViewCount, a => a.ViewCount + 1), cancellationToken);

    public async Task<bool> RegisterClickAsync(Guid id, DateOnly today, CancellationToken cancellationToken = default) =>
        await VisibleOn(today)
            .Where(a => a.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ClickCount, a => a.ClickCount + 1), cancellationToken) > 0;

    /// <summary>Activos, no eliminados y dentro de su vigencia (los dos extremos incluidos).</summary>
    private IQueryable<Advertisement> VisibleOn(DateOnly today) =>
        db.Advertisements.Where(a =>
            !a.IsDeleted
            && a.IsActive
            && (a.StartsOn == null || a.StartsOn <= today)
            && (a.EndsOn == null || a.EndsOn >= today));

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}
