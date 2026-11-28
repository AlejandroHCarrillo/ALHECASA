using Alhecasa.Application.Abstractions;
using Alhecasa.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Alhecasa.Infrastructure.Persistence.Repositories;

internal sealed class SiteSettingsRepository(AlhecasaDbContext db) : ISiteSettingsRepository
{
    public Task<SiteSettings?> GetAsync(CancellationToken cancellationToken = default) =>
        db.SiteSettings.Where(s => !s.IsDeleted).OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task AddAsync(SiteSettings settings, CancellationToken cancellationToken = default) =>
        await db.SiteSettings.AddAsync(settings, cancellationToken);
}
