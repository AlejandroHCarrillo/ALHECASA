using Alhecasa.Application.Abstractions;
using Alhecasa.Domain.Entities;

namespace Alhecasa.UnitTests.Support;

internal sealed class FakeSiteSettingsRepository : ISiteSettingsRepository
{
    public List<SiteSettings> Items { get; } = [];

    public SiteSettings Add(SiteSettingsData data)
    {
        var settings = new SiteSettings(data);
        Items.Add(settings);
        return settings;
    }

    public Task<SiteSettings?> GetAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(s => !s.IsDeleted));

    public Task AddAsync(SiteSettings settings, CancellationToken cancellationToken = default)
    {
        Items.Add(settings);
        return Task.CompletedTask;
    }
}
