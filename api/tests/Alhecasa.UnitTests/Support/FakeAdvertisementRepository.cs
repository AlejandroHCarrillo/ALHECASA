using Alhecasa.Application.Abstractions;
using Alhecasa.Application.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;

namespace Alhecasa.UnitTests.Support;

internal sealed class FakeAdvertisementRepository : IAdvertisementRepository
{
    public List<Advertisement> Items { get; } = [];

    public Dictionary<Guid, (long Views, long Clicks)> Counts { get; } = [];

    public Advertisement Add(AdvertisementData data)
    {
        var ad = new Advertisement(data);
        Items.Add(ad);
        return ad;
    }

    public Task<Advertisement?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(a => a.Id == id && !a.IsDeleted));

    public Task<PagedResult<Advertisement>> GetPagedAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var all = Items
            .Where(a => !a.IsDeleted && (search is null || a.Title.Contains(search, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Title)
            .ToList();
        return Task.FromResult(new PagedResult<Advertisement>(all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), page, pageSize, all.Count));
    }

    public Task<IReadOnlyList<Advertisement>> ListVisibleAsync(AdPlacement placement, DateOnly today, int limit, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Advertisement>>(Items
            .Where(a => !a.IsDeleted && a.IsVisibleOn(today) && a.Placements.HasFlag(placement))
            .OrderBy(a => a.SortOrder)
            .Take(limit)
            .ToList());

    public Task AddAsync(Advertisement advertisement, CancellationToken cancellationToken = default)
    {
        Items.Add(advertisement);
        return Task.CompletedTask;
    }

    public Task RegisterViewsAsync(IReadOnlyCollection<Guid> ids, DateOnly today, CancellationToken cancellationToken = default)
    {
        foreach (var ad in Items.Where(a => ids.Contains(a.Id) && !a.IsDeleted && a.IsVisibleOn(today)))
        {
            var current = Counts.GetValueOrDefault(ad.Id);
            Counts[ad.Id] = (current.Views + 1, current.Clicks);
        }

        return Task.CompletedTask;
    }

    public Task<bool> RegisterClickAsync(Guid id, DateOnly today, CancellationToken cancellationToken = default)
    {
        var ad = Items.FirstOrDefault(a => a.Id == id && !a.IsDeleted && a.IsVisibleOn(today));
        if (ad is null)
        {
            return Task.FromResult(false);
        }

        var current = Counts.GetValueOrDefault(id);
        Counts[id] = (current.Views, current.Clicks + 1);
        return Task.FromResult(true);
    }
}
