using System.Net;
using System.Net.Http.Json;
using Alhecasa.Application.Settings;
using Alhecasa.Domain.Enums;
using Alhecasa.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Alhecasa.IntegrationTests;

/// <summary>Configuración del sitio: la edita solo el administrador de plataforma y la lee cualquiera (versión pública).</summary>
public sealed class SiteSettingsEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string AdminUrl = "/api/settings";
    private const string PublicUrl = "/api/public/settings";

    // Las pruebas de una clase corren una tras otra y comparten la base: cada una empieza sin configuración guardada.
    private async Task<HttpClient> StartAsync()
    {
        await factory.WithDbAsync(db => db.SiteSettings.ExecuteDeleteAsync());
        return factory.CreateClientFor(await factory.AddUserAsync(UserRole.PlatformAdmin, null));
    }

    private async Task<int> CountAsync()
    {
        var count = 0;
        await factory.WithDbAsync(async db => count = await db.SiteSettings.CountAsync());
        return count;
    }

    private static SaveSiteSettingsRequest Request(string company = "Mi empresa, S.A. de C.V.", string? whatsApp = "+52 1 55 1234 5678") =>
        new(company, "contacto@empresa.example", null, whatsApp, "Lunes a viernes de 9 a 18 h", "Av. Ejemplo 1",
            "https://facebook.com/empresa", "https://instagram.com/empresa", null, null);

    [Fact]
    public async Task Administration_RequiresASession()
    {
        var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(AdminUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync(AdminUrl, Request())).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.AgencyAdmin)]
    [InlineData(UserRole.Supervisor)]
    [InlineData(UserRole.Seller)]
    [InlineData(UserRole.Client)]
    public async Task Administration_IsForbidden_ForEveryRoleButThePlatformAdministrator(UserRole role)
    {
        var agency = await factory.AddAgencyAsync();
        var client = factory.CreateClientFor(await factory.AddUserAsync(role, role == UserRole.Client ? null : agency.Id));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(AdminUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(AdminUrl, Request())).StatusCode);
    }

    [Fact]
    public async Task Get_ReturnsStartingValues_BeforeAnythingIsSaved()
    {
        var admin = await StartAsync();

        var settings = await (await admin.GetAsync(AdminUrl)).ReadAsync<SiteSettingsDto>();

        Assert.Equal(SiteSettingsRules.DefaultCompanyName, settings.CompanyName);
        Assert.Null(settings.ContactEmail);
    }

    [Fact]
    public async Task Put_SavesTheSettings_AndTheyAreReadBack()
    {
        var admin = await StartAsync();

        var response = await admin.PutAsJsonAsync(AdminUrl, Request());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var saved = await (await admin.GetAsync(AdminUrl)).ReadAsync<SiteSettingsDto>();
        Assert.Equal("Mi empresa, S.A. de C.V.", saved.CompanyName);
        Assert.Equal("5215512345678", saved.WhatsAppNumber);
        Assert.Equal("https://facebook.com/empresa", saved.FacebookUrl);

        // Un segundo guardado actualiza la misma fila.
        await admin.PutAsJsonAsync(AdminUrl, Request(company: "Otra empresa"));
        Assert.Equal(1, await CountAsync());
        Assert.Equal("Otra empresa", (await (await admin.GetAsync(AdminUrl)).ReadAsync<SiteSettingsDto>()).CompanyName);
    }

    [Fact]
    public async Task Put_RejectsInvalidData()
    {
        var admin = await StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(AdminUrl, Request(company: ""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(AdminUrl, Request(whatsApp: "123"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync(AdminUrl, Request() with { FacebookUrl = "javascript:alert(1)" })).StatusCode);
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task Public_NeedsNoSession_AndShowsTheSavedSettings()
    {
        var admin = await StartAsync();
        await admin.PutAsJsonAsync(AdminUrl, Request());

        var response = await factory.CreateClient().GetAsync(PublicUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var settings = await response.ReadAsync<PublicSiteSettingsDto>();
        Assert.Equal("Mi empresa, S.A. de C.V.", settings.CompanyName);
        Assert.Equal("contacto@empresa.example", settings.PrivacyEmail);
        Assert.Equal("5215512345678", settings.WhatsAppNumber);
    }

    [Fact]
    public async Task Public_WorksBeforeAnythingIsSaved()
    {
        await StartAsync();

        var settings = await (await factory.CreateClient().GetAsync(PublicUrl)).ReadAsync<PublicSiteSettingsDto>();

        Assert.Equal(SiteSettingsRules.DefaultCompanyName, settings.CompanyName);
        Assert.Null(settings.ContactEmail);
    }
}
