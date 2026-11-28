using System.Net;
using System.Net.Http.Json;
using Alhecasa.Application.Advertising;
using Alhecasa.Application.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;
using Alhecasa.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Alhecasa.IntegrationTests;

/// <summary>Anuncios de la barra lateral: los administra solo el administrador de plataforma y los ve cualquiera.</summary>
public sealed class AdvertisementEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string AdminUrl = "/api/advertisements";
    private const string PublicUrl = "/api/public/ads";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 1, 2];

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    // Las pruebas de una clase corren una tras otra y comparten la base: cada una empieza sin anuncios.
    private async Task<HttpClient> StartAsync()
    {
        await factory.WithDbAsync(db => db.Advertisements.ExecuteDeleteAsync());
        return await PlatformAdminAsync();
    }

    private async Task<HttpClient> PlatformAdminAsync() =>
        factory.CreateClientFor(await factory.AddUserAsync(UserRole.PlatformAdmin, null));

    private static SaveAdvertisementRequest Request(
        string title = "Hipoteca sin comisión",
        IReadOnlyList<AdPlacement>? placements = null,
        string url = "https://banco.example/credito",
        int order = 0,
        DateOnly? startsOn = null,
        DateOnly? endsOn = null,
        bool isActive = true) =>
        new(title, "Solicita tu crédito.", "Más información", url, placements ?? [AdPlacement.Landing], order, startsOn, endsOn, isActive);

    private static async Task<AdvertisementDto> CreateAsync(HttpClient admin, SaveAdvertisementRequest request)
    {
        var response = await admin.PostAsJsonAsync(AdminUrl, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<AdvertisementDto>();
    }

    private static MultipartFormDataContent ImageForm(byte[] bytes, string type = "image/png", string name = "banner.png")
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new(type);
        form.Add(content, "file", name);
        return form;
    }

    private async Task<List<PublicAdvertisementDto>> PublicListAsync(string placement) =>
        await (await factory.CreateClient().GetAsync($"{PublicUrl}?placement={placement}")).ReadAsync<List<PublicAdvertisementDto>>();

    // ---- Quién puede administrar ----

    [Fact]
    public async Task Administration_RequiresASession()
    {
        var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(AdminUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(AdminUrl, Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync($"{AdminUrl}/{Guid.NewGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.AgencyAdmin)]
    [InlineData(UserRole.Supervisor)]
    [InlineData(UserRole.Seller)]
    [InlineData(UserRole.Client)]
    public async Task Administration_IsForbidden_ForEveryRoleButThePlatformAdministrator(UserRole role)
    {
        var admin = await StartAsync();
        var existing = await CreateAsync(admin, Request());
        var agency = await factory.AddAgencyAsync();
        var client = factory.CreateClientFor(await factory.AddUserAsync(role, role == UserRole.Client ? null : agency.Id));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(AdminUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{AdminUrl}/{existing.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(AdminUrl, Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{AdminUrl}/{existing.Id}", Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"{AdminUrl}/{existing.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync($"{AdminUrl}/{existing.Id}/image", ImageForm(Png))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"{AdminUrl}/{existing.Id}/image")).StatusCode);
    }

    // ---- Alta, edición y baja ----

    [Fact]
    public async Task Create_ReturnsTheAdvertisement_WithItsStatusAndNoFigures()
    {
        var admin = await StartAsync();

        var created = await CreateAsync(admin, Request(placements: [AdPlacement.Landing, AdPlacement.PropertyDetail], order: 3));

        Assert.Equal("Hipoteca sin comisión", created.Title);
        Assert.Equal([AdPlacement.Landing, AdPlacement.PropertyDetail], created.Placements);
        Assert.Equal(3, created.SortOrder);
        Assert.Equal(AdStatus.Active, created.Status);
        Assert.False(created.HasImage);
        Assert.Equal(0, created.ViewCount);
        Assert.Equal(0, created.ClickCount);

        var fetched = await (await admin.GetAsync($"{AdminUrl}/{created.Id}")).ReadAsync<AdvertisementDto>();
        Assert.Equal(created.Id, fetched.Id);
    }

    [Fact]
    public async Task Create_WithInvalidData_Is400()
    {
        var admin = await StartAsync();

        var responses = new[]
        {
            await admin.PostAsJsonAsync(AdminUrl, Request(title: " ")),
            await admin.PostAsJsonAsync(AdminUrl, Request(url: "javascript:alert(1)")),
            await admin.PostAsJsonAsync(AdminUrl, Request(url: "https://")),
            await admin.PostAsJsonAsync(AdminUrl, Request(placements: [])),
            await admin.PostAsJsonAsync(AdminUrl, Request(order: 100_000)),
            await admin.PostAsJsonAsync(AdminUrl, Request(startsOn: Today.AddDays(2), endsOn: Today.AddDays(1))),
            await admin.PostAsJsonAsync(AdminUrl, Request(title: new string('x', AdvertisementLimits.Title + 1)))
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Empty((await (await admin.GetAsync(AdminUrl)).ReadAsync<PagedResult<AdvertisementDto>>()).Items);
    }

    [Fact]
    public async Task Create_WithAnUnknownPageName_Is400()
    {
        var admin = await StartAsync();
        var json = """{"title":"X","buttonLabel":"Ver","targetUrl":"https://a.example","placements":["Nowhere"],"sortOrder":0,"isActive":true}""";

        var response = await admin.PostAsync(AdminUrl, new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_ChangesTheAdvertisement_AndAnUnknownOneIs404()
    {
        var admin = await StartAsync();
        var created = await CreateAsync(admin, Request());

        var response = await admin.PutAsJsonAsync($"{AdminUrl}/{created.Id}", Request(title: "Nuevo título", isActive: false, placements: [AdPlacement.Zones]));
        var updated = await response.ReadAsync<AdvertisementDto>();

        Assert.Equal("Nuevo título", updated.Title);
        Assert.Equal(AdStatus.Inactive, updated.Status);
        Assert.Equal([AdPlacement.Zones], updated.Placements);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{AdminUrl}/{Guid.NewGuid()}", Request())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{AdminUrl}/{created.Id}", Request(url: "data:text/html,x"))).StatusCode);
    }

    [Fact]
    public async Task Delete_IsLogical_ItDisappearsFromTheListAndFromThePublicSidebar()
    {
        var admin = await StartAsync();
        var created = await CreateAsync(admin, Request());

        var response = await admin.DeleteAsync($"{AdminUrl}/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{AdminUrl}/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"{AdminUrl}/{created.Id}")).StatusCode);
        Assert.Empty((await (await admin.GetAsync(AdminUrl)).ReadAsync<PagedResult<AdvertisementDto>>()).Items);
        Assert.Empty(await PublicListAsync("Landing"));
        await factory.WithDbAsync(async db => Assert.True((await db.Advertisements.SingleAsync(a => a.Id == created.Id)).IsDeleted));
    }

    // ---- Lista ----

    [Fact]
    public async Task List_IsPaged_Searchable_AndShowsEveryStatus()
    {
        var admin = await StartAsync();
        await CreateAsync(admin, Request(title: "Tercero", order: 3));
        await CreateAsync(admin, Request(title: "Primero", order: 1, isActive: false));
        await CreateAsync(admin, Request(title: "Segundo (vencido)", order: 2, endsOn: Today.AddDays(-1)));
        await CreateAsync(admin, Request(title: "Cuarto (programado)", order: 4, startsOn: Today.AddDays(5)));

        var all = await (await admin.GetAsync($"{AdminUrl}?pageSize=3")).ReadAsync<PagedResult<AdvertisementDto>>();
        var second = await (await admin.GetAsync($"{AdminUrl}?pageSize=3&page=2")).ReadAsync<PagedResult<AdvertisementDto>>();
        var search = await (await admin.GetAsync($"{AdminUrl}?search=venc")).ReadAsync<PagedResult<AdvertisementDto>>();

        Assert.Equal(4, all.TotalCount);
        Assert.Equal(["Primero", "Segundo (vencido)", "Tercero"], all.Items.Select(a => a.Title));
        Assert.Equal([AdStatus.Inactive, AdStatus.Expired, AdStatus.Active], all.Items.Select(a => a.Status));
        Assert.Equal(["Cuarto (programado)"], second.Items.Select(a => a.Title));
        Assert.Equal(AdStatus.Scheduled, second.Items.Single().Status);
        Assert.Equal(["Segundo (vencido)"], search.Items.Select(a => a.Title));
    }

    [Fact]
    public async Task List_SearchTreatsWildcardsAsPlainText()
    {
        var admin = await StartAsync();
        await CreateAsync(admin, Request(title: "Oferta 100%"));
        await CreateAsync(admin, Request(title: "Otra oferta"));

        var result = await (await admin.GetAsync($"{AdminUrl}?search=100%25")).ReadAsync<PagedResult<AdvertisementDto>>();

        Assert.Equal(["Oferta 100%"], result.Items.Select(a => a.Title));
    }

    // ---- Imagen ----

    [Fact]
    public async Task Image_CanBeUploadedReplacedAndRemoved_AndIsServedPublicly()
    {
        var admin = await StartAsync();
        var created = await CreateAsync(admin, Request());
        var anonymous = factory.CreateClient();

        var uploaded = await (await admin.PutAsync($"{AdminUrl}/{created.Id}/image", ImageForm(Png))).ReadAsync<AdvertisementDto>();
        Assert.True(uploaded.HasImage);

        var served = await anonymous.GetAsync($"{PublicUrl}/{created.Id}/image");
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/png", served.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await served.Content.ReadAsByteArrayAsync());
        Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
        var etag = served.Headers.ETag;
        Assert.NotNull(etag);

        // Con el mismo ETag, el navegador recibe 304.
        var revalidation = new HttpRequestMessage(HttpMethod.Get, $"{PublicUrl}/{created.Id}/image");
        revalidation.Headers.IfNoneMatch.Add(etag);
        Assert.Equal(HttpStatusCode.NotModified, (await anonymous.SendAsync(revalidation)).StatusCode);

        // Reemplazarla cambia el ETag.
        await admin.PutAsync($"{AdminUrl}/{created.Id}/image", ImageForm(ApiFactory.JpegBytes, "image/jpeg", "b.jpg"));
        var replaced = await anonymous.GetAsync($"{PublicUrl}/{created.Id}/image");
        Assert.Equal("image/jpeg", replaced.Content.Headers.ContentType?.MediaType);
        Assert.NotEqual(etag, replaced.Headers.ETag);

        var removed = await (await admin.DeleteAsync($"{AdminUrl}/{created.Id}/image")).ReadAsync<AdvertisementDto>();
        Assert.False(removed.HasImage);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{PublicUrl}/{created.Id}/image")).StatusCode);
    }

    [Fact]
    public async Task Image_RejectsWhatIsNotAnImage_AndAMissingFile()
    {
        var admin = await StartAsync();
        var created = await CreateAsync(admin, Request());

        var svg = await admin.PutAsync($"{AdminUrl}/{created.Id}/image", ImageForm("<svg onload=alert(1)></svg>"u8.ToArray(), "image/png", "x.png"));
        var none = await admin.PutAsync($"{AdminUrl}/{created.Id}/image", new MultipartFormDataContent());
        var unknown = await admin.PutAsync($"{AdminUrl}/{Guid.NewGuid()}/image", ImageForm(Png));

        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.False((await (await admin.GetAsync($"{AdminUrl}/{created.Id}")).ReadAsync<AdvertisementDto>()).HasImage);
    }

    [Fact]
    public async Task Image_IsStillServed_WhenTheAdvertisementIsOff_ButNotOnceDeleted()
    {
        var admin = await StartAsync();
        var created = await CreateAsync(admin, Request());
        await admin.PutAsync($"{AdminUrl}/{created.Id}/image", ImageForm(Png));

        await admin.PutAsJsonAsync($"{AdminUrl}/{created.Id}", Request(isActive: false));

        // Apagado, el administrador puede seguir viendo su imagen al editarlo.
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync($"{PublicUrl}/{created.Id}/image")).StatusCode);

        await admin.DeleteAsync($"{AdminUrl}/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"{PublicUrl}/{created.Id}/image")).StatusCode);
    }

    // ---- Lo que ve el visitante ----

    [Fact]
    public async Task Public_ListsWithoutASession_OnlyWhatShowsOnThatPage_InOrder()
    {
        var admin = await StartAsync();
        await CreateAsync(admin, Request(title: "B segundo", order: 2, placements: [AdPlacement.Landing]));
        await CreateAsync(admin, Request(title: "A primero", order: 1, placements: [AdPlacement.Landing, AdPlacement.Zones]));
        await CreateAsync(admin, Request(title: "Solo detalle", placements: [AdPlacement.PropertyDetail]));
        await CreateAsync(admin, Request(title: "Apagado", isActive: false));
        await CreateAsync(admin, Request(title: "Futuro", startsOn: Today.AddDays(1)));
        await CreateAsync(admin, Request(title: "Vencido", endsOn: Today.AddDays(-1)));
        await CreateAsync(admin, Request(title: "Hoy es el último", order: 3, endsOn: Today));
        await CreateAsync(admin, Request(title: "Desde hoy", order: 4, startsOn: Today));

        var landing = await PublicListAsync("Landing");
        var zones = await PublicListAsync("Zones");
        var detail = await PublicListAsync("PropertyDetail");
        var agency = await PublicListAsync("AgencyPage");

        Assert.Equal(["A primero", "B segundo", "Hoy es el último", "Desde hoy"], landing.Select(a => a.Title));
        Assert.Equal(["A primero"], zones.Select(a => a.Title));
        Assert.Equal(["Solo detalle"], detail.Select(a => a.Title));
        Assert.Empty(agency);
    }

    [Fact]
    public async Task Public_ShowsOnlyWhatAVisitorNeeds()
    {
        var admin = await StartAsync();
        var created = await CreateAsync(admin, Request());
        await admin.PutAsync($"{AdminUrl}/{created.Id}/image", ImageForm(Png));

        var response = await factory.CreateClient().GetAsync($"{PublicUrl}?placement=Landing");
        var json = await response.Content.ReadAsStringAsync();
        var ad = (await PublicListAsync("Landing")).Single();

        Assert.Equal("https://banco.example/credito", ad.TargetUrl);
        Assert.True(ad.HasImage);
        Assert.DoesNotContain("clickCount", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("viewCount", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("placements", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("startsOn", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Public_ShowsAtMostSixAdvertisements()
    {
        var admin = await StartAsync();
        for (var i = 0; i < 8; i++)
        {
            await CreateAsync(admin, Request(title: $"Anuncio {i}", order: i));
        }

        var landing = await PublicListAsync("Landing");

        Assert.Equal(PublicAdvertisementService.MaxPerSidebar, landing.Count);
        Assert.Equal("Anuncio 0", landing[0].Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?placement=")]
    [InlineData("?placement=None")]
    [InlineData("?placement=Nowhere")]
    [InlineData("?placement=Landing,Zones")]
    [InlineData("?placement=99")]
    public async Task Public_RequiresOneValidPage(string query)
    {
        var response = await factory.CreateClient().GetAsync($"{PublicUrl}{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Vistas y clics ----

    [Fact]
    public async Task Views_AndClicks_AreCounted_AndVisibleToTheAdministrator()
    {
        var admin = await StartAsync();
        var shown = await CreateAsync(admin, Request(title: "Visible"));
        var off = await CreateAsync(admin, Request(title: "Apagado", isActive: false));
        var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync($"{PublicUrl}/views", new RegisterViewsRequest([shown.Id, shown.Id, off.Id, Guid.NewGuid()]))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync($"{PublicUrl}/views", new RegisterViewsRequest([shown.Id]))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsync($"{PublicUrl}/{shown.Id}/click", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostAsync($"{PublicUrl}/{off.Id}/click", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostAsync($"{PublicUrl}/{Guid.NewGuid()}/click", null)).StatusCode);

        var visible = await (await admin.GetAsync($"{AdminUrl}/{shown.Id}")).ReadAsync<AdvertisementDto>();
        var hidden = await (await admin.GetAsync($"{AdminUrl}/{off.Id}")).ReadAsync<AdvertisementDto>();
        Assert.Equal(2, visible.ViewCount);
        Assert.Equal(1, visible.ClickCount);
        Assert.Equal(0, hidden.ViewCount);
        Assert.Equal(0, hidden.ClickCount);
    }

    [Fact]
    public async Task Views_RejectTooManyAtOnce()
    {
        await StartAsync();
        var ids = Enumerable.Range(0, PublicAdvertisementService.MaxViewsPerRequest + 1).Select(_ => Guid.NewGuid()).ToList();

        var response = await factory.CreateClient().PostAsJsonAsync($"{PublicUrl}/views", new RegisterViewsRequest(ids));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Editing_KeepsTheFigures()
    {
        var admin = await StartAsync();
        var created = await CreateAsync(admin, Request());
        await factory.CreateClient().PostAsync($"{PublicUrl}/{created.Id}/click", null);

        var updated = await (await admin.PutAsJsonAsync($"{AdminUrl}/{created.Id}", Request(title: "Editado"))).ReadAsync<AdvertisementDto>();

        Assert.Equal(1, updated.ClickCount);
    }
}
