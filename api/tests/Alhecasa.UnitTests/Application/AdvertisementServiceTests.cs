using Alhecasa.Application.Abstractions;
using Alhecasa.Application.Advertising;
using Alhecasa.Application.Common;
using Alhecasa.Application.Properties;
using Alhecasa.Domain.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;
using Alhecasa.UnitTests.Domain;
using Alhecasa.UnitTests.Support;
using FluentValidation;

namespace Alhecasa.UnitTests.Application;

public sealed class AdvertisementServiceTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1];

    private readonly FakeAdvertisementRepository _ads = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeImageStorage _storage = new();
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    private AdvertisementService CreateService(ICurrentUser? user = null) =>
        new(_ads, _unitOfWork, _storage, user ?? FakeCurrentUser.PlatformAdmin(), new SaveAdvertisementRequestValidator(), _clock);

    private PublicAdvertisementService CreatePublic() => new(_ads, _storage, _clock);

    private static SaveAdvertisementRequest Request(
        string title = "Hipoteca sin comisión",
        IReadOnlyList<AdPlacement>? placements = null,
        string url = "https://banco.example/credito",
        int order = 0,
        DateOnly? startsOn = null,
        DateOnly? endsOn = null,
        bool isActive = true) =>
        new(title, "Solicita tu crédito.", "Más información", url, placements ?? [AdPlacement.Landing], order, startsOn, endsOn, isActive);

    private static ImageUpload Upload(byte[]? bytes = null) =>
        new(new MemoryStream(bytes ?? Jpeg), (bytes ?? Jpeg).Length);

    // ---- Administración ----

    [Fact]
    public async Task OnlyThePlatformAdministrator_ManagesAdvertisements()
    {
        var existing = _ads.Add(AdvertisementTests.Data());
        var agencyAdmin = CreateService(FakeCurrentUser.AgencyAdmin(Guid.CreateVersion7()));
        var client = CreateService(FakeCurrentUser.Client());

        foreach (var service in new[] { agencyAdmin, client })
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => service.GetPagedAsync(new AdvertisementListQuery()));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.GetByIdAsync(existing.Id));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateAsync(Request()));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateAsync(existing.Id, Request()));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.DeleteAsync(existing.Id));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.SetImageAsync(existing.Id, Upload()));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.RemoveImageAsync(existing.Id));
        }
    }

    [Fact]
    public async Task Create_SavesTheAdvertisement_AndReportsItsStatus()
    {
        var created = await CreateService().CreateAsync(Request(
            placements: [AdPlacement.Landing, AdPlacement.Zones],
            startsOn: new DateOnly(2026, 7, 1)));

        Assert.Equal("Hipoteca sin comisión", created.Title);
        Assert.Equal([AdPlacement.Landing, AdPlacement.Zones], created.Placements);
        Assert.Equal(AdStatus.Scheduled, created.Status);
        Assert.False(created.HasImage);
        Assert.Equal(0, created.ViewCount);
        Assert.Single(_ads.Items);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_RejectsInvalidData_AndSavesNothing()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(Request(title: "")));
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(Request(url: "javascript:alert(1)")));
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(Request(placements: [])));
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(Request(placements: [AdPlacement.None])));
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(Request(placements: [AdPlacement.Landing | AdPlacement.Zones])));
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(Request(order: -1)));
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(Request(title: new string('x', AdvertisementLimits.Title + 1))));
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(Request(startsOn: new DateOnly(2026, 7, 2), endsOn: new DateOnly(2026, 7, 1))));

        Assert.Empty(_ads.Items);
    }

    [Fact]
    public async Task Update_ChangesTheData()
    {
        var existing = _ads.Add(AdvertisementTests.Data());

        var updated = await CreateService().UpdateAsync(existing.Id, Request(title: "Otro", placements: [AdPlacement.Workspace], isActive: false));

        Assert.Equal("Otro", updated.Title);
        Assert.Equal([AdPlacement.Workspace], updated.Placements);
        Assert.Equal(AdStatus.Inactive, updated.Status);
    }

    [Fact]
    public async Task UnknownOrDeletedAdvertisement_Is404()
    {
        var service = CreateService();
        var deleted = _ads.Add(AdvertisementTests.Data());
        deleted.MarkAsDeleted(_clock.GetUtcNow());

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(deleted.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateAsync(deleted.Id, Request()));
        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Delete_IsLogical_AndTheAdvertisementStopsShowing()
    {
        var existing = _ads.Add(AdvertisementTests.Data());

        await CreateService().DeleteAsync(existing.Id);

        Assert.True(existing.IsDeleted);
        Assert.Empty(await CreatePublic().ListAsync(AdPlacement.Landing));
        Assert.Empty((await CreateService().GetPagedAsync(new AdvertisementListQuery())).Items);
    }

    [Fact]
    public async Task List_NormalizesThePaging()
    {
        for (var i = 0; i < 3; i++)
        {
            _ads.Add(AdvertisementTests.Data(title: $"Anuncio {i}"));
        }

        var page = await CreateService().GetPagedAsync(new AdvertisementListQuery(Search: "  Anuncio 1 ", Page: -4, PageSize: 5000));

        Assert.Equal(1, page.Page);
        Assert.Equal(AdvertisementListQuery.MaxPageSize, page.PageSize);
        Assert.Equal(["Anuncio 1"], page.Items.Select(a => a.Title));
    }

    // ---- Imagen ----

    [Fact]
    public async Task SetImage_StoresTheFile_AndReplacingDeletesTheOldOne()
    {
        var existing = _ads.Add(AdvertisementTests.Data());
        var service = CreateService();

        var first = await service.SetImageAsync(existing.Id, Upload());
        var firstKey = existing.ImageStorageKey!;
        var second = await service.SetImageAsync(existing.Id, Upload());

        Assert.True(first.HasImage);
        Assert.True(second.HasImage);
        Assert.Equal("image/jpeg", existing.ImageContentType);
        Assert.NotEqual(firstKey, existing.ImageStorageKey);
        Assert.False(_storage.Files.ContainsKey(firstKey));
        Assert.True(_storage.Files.ContainsKey(existing.ImageStorageKey!));
    }

    [Fact]
    public async Task SetImage_RejectsWhatIsNotAnImage_WithoutTouchingStorage()
    {
        var existing = _ads.Add(AdvertisementTests.Data());
        var service = CreateService();

        await Assert.ThrowsAsync<DomainException>(() => service.SetImageAsync(existing.Id, Upload("<svg onload=alert(1)>"u8.ToArray())));
        await Assert.ThrowsAsync<DomainException>(() => service.SetImageAsync(existing.Id, new ImageUpload(new MemoryStream(), 0)));
        await Assert.ThrowsAsync<DomainException>(() =>
            service.SetImageAsync(existing.Id, new ImageUpload(new MemoryStream(Jpeg), PropertyImageRules.MaxBytes + 1)));

        Assert.Empty(_storage.Files);
        Assert.False(existing.HasImage);
    }

    [Fact]
    public async Task RemoveImage_DeletesTheFile_AndDoingItTwiceIsHarmless()
    {
        var existing = _ads.Add(AdvertisementTests.Data());
        var service = CreateService();
        await service.SetImageAsync(existing.Id, Upload());

        var removed = await service.RemoveImageAsync(existing.Id);
        var again = await service.RemoveImageAsync(existing.Id);

        Assert.False(removed.HasImage);
        Assert.False(again.HasImage);
        Assert.Empty(_storage.Files);
    }

    // ---- Lo que ve el visitante ----

    [Fact]
    public async Task Public_ShowsOnlyActiveAdvertisementsInWindow_ForThePage_InOrder()
    {
        var today = new DateOnly(2026, 6, 15);
        _ads.Add(AdvertisementTests.Data(title: "Segundo", order: 2, placements: AdPlacement.Landing));
        _ads.Add(AdvertisementTests.Data(title: "Primero", order: 1, placements: AdPlacement.Landing | AdPlacement.Zones));
        _ads.Add(AdvertisementTests.Data(title: "Otra página", placements: AdPlacement.Workspace));
        _ads.Add(AdvertisementTests.Data(title: "Apagado", isActive: false));
        _ads.Add(AdvertisementTests.Data(title: "Futuro", startsOn: today.AddDays(1)));
        _ads.Add(AdvertisementTests.Data(title: "Vencido", endsOn: today.AddDays(-1)));
        _ads.Add(AdvertisementTests.Data(title: "Último día", order: 3, endsOn: today));

        var landing = await CreatePublic().ListAsync(AdPlacement.Landing);
        var zones = await CreatePublic().ListAsync(AdPlacement.Zones);

        Assert.Equal(["Primero", "Segundo", "Último día"], landing.Select(a => a.Title));
        Assert.Equal(["Primero"], zones.Select(a => a.Title));
    }

    [Fact]
    public async Task Public_LimitsTheSidebar()
    {
        for (var i = 0; i < PublicAdvertisementService.MaxPerSidebar + 3; i++)
        {
            _ads.Add(AdvertisementTests.Data(title: $"A{i}", order: i));
        }

        Assert.Equal(PublicAdvertisementService.MaxPerSidebar, (await CreatePublic().ListAsync(AdPlacement.Landing)).Count);
    }

    [Theory]
    [InlineData(AdPlacement.None)]
    [InlineData(AdPlacement.Landing | AdPlacement.Zones)]
    [InlineData((AdPlacement)64)]
    public async Task Public_RequiresExactlyOneKnownPage(AdPlacement placement) =>
        await Assert.ThrowsAsync<DomainException>(() => CreatePublic().ListAsync(placement));

    [Fact]
    public async Task Public_DoesNotExposeTheAdminFigures()
    {
        _ads.Add(AdvertisementTests.Data());

        var dto = Assert.Single(await CreatePublic().ListAsync(AdPlacement.Landing));

        Assert.Equal(["Id", "Title", "Text", "ButtonLabel", "TargetUrl", "HasImage"], dto.GetType().GetProperties().Select(p => p.Name));
    }

    [Fact]
    public async Task Public_ImageIsServed_EvenWhenNotShowing_ButNotOnceDeleted()
    {
        var ad = _ads.Add(AdvertisementTests.Data());
        await CreateService().SetImageAsync(ad.Id, Upload());
        var publicService = CreatePublic();

        var image = await publicService.OpenImageAsync(ad.Id);
        Assert.NotNull(image);
        Assert.Equal("image/jpeg", image.ContentType);
        Assert.Equal(ad.ImageStorageKey, image.ETag);

        // Apagado: el administrador sigue viendo la imagen al editarlo.
        await CreateService().UpdateAsync(ad.Id, Request(isActive: false));
        Assert.NotNull(await publicService.OpenImageAsync(ad.Id));

        await CreateService().DeleteAsync(ad.Id);
        Assert.Null(await publicService.OpenImageAsync(ad.Id));
        Assert.Null(await publicService.OpenImageAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Public_ImageIsNull_WhenTheAdvertisementHasNone()
    {
        var ad = _ads.Add(AdvertisementTests.Data());

        Assert.Null(await CreatePublic().OpenImageAsync(ad.Id));
    }

    [Fact]
    public async Task Views_AreCountedOncePerAdvertisement_AndOnlyForVisibleOnes()
    {
        var visible = _ads.Add(AdvertisementTests.Data());
        var off = _ads.Add(AdvertisementTests.Data(isActive: false));

        await CreatePublic().RegisterViewsAsync([visible.Id, visible.Id, off.Id, Guid.NewGuid()]);

        Assert.Equal(1, _ads.Counts[visible.Id].Views);
        Assert.False(_ads.Counts.ContainsKey(off.Id));
    }

    [Fact]
    public async Task Views_RejectTooManyAtOnce_AndAnEmptyListIsHarmless()
    {
        await CreatePublic().RegisterViewsAsync([]);

        var tooMany = Enumerable.Range(0, PublicAdvertisementService.MaxViewsPerRequest + 1).Select(_ => Guid.NewGuid()).ToList();
        await Assert.ThrowsAsync<DomainException>(() => CreatePublic().RegisterViewsAsync(tooMany));
    }

    [Fact]
    public async Task Click_IsCounted_ForAVisibleAdvertisement_AndNotOtherwise()
    {
        var visible = _ads.Add(AdvertisementTests.Data());
        var off = _ads.Add(AdvertisementTests.Data(isActive: false));

        Assert.True(await CreatePublic().RegisterClickAsync(visible.Id));
        Assert.True(await CreatePublic().RegisterClickAsync(visible.Id));
        Assert.False(await CreatePublic().RegisterClickAsync(off.Id));
        Assert.False(await CreatePublic().RegisterClickAsync(Guid.NewGuid()));

        Assert.Equal(2, _ads.Counts[visible.Id].Clicks);
    }
}
