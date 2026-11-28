using Alhecasa.Application.Common;
using Alhecasa.Application.Settings;
using Alhecasa.Domain.Entities;
using Alhecasa.UnitTests.Support;
using FluentValidation;

namespace Alhecasa.UnitTests.Application;

public sealed class SiteSettingsServiceTests
{
    private readonly FakeSiteSettingsRepository _settings = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private SiteSettingsService CreateService(Alhecasa.Application.Abstractions.ICurrentUser? user = null) =>
        new(_settings, _unitOfWork, user ?? FakeCurrentUser.PlatformAdmin(), new SaveSiteSettingsRequestValidator());

    private static SaveSiteSettingsRequest Request(
        string company = "Mi empresa, S.A. de C.V.",
        string? email = "contacto@empresa.example",
        string? privacyEmail = "privacidad@empresa.example",
        string? whatsApp = "+52 1 55 1234 5678",
        string? facebook = "https://facebook.com/empresa",
        string? hours = "Lunes a viernes de 9 a 18 h") =>
        new(company, email, privacyEmail, whatsApp, hours, "Av. Ejemplo 1", facebook, null, null, null);

    // ---- Administración ----

    [Fact]
    public async Task OnlyThePlatformAdministrator_ReadsAndEditsTheSettings()
    {
        foreach (var user in new[] { FakeCurrentUser.AgencyAdmin(Guid.CreateVersion7()), FakeCurrentUser.Client() })
        {
            var service = CreateService(user);
            await Assert.ThrowsAsync<ForbiddenException>(() => service.GetAsync());
            await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateAsync(Request()));
        }

        Assert.Empty(_settings.Items);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Get_ReturnsStartingValues_WhenNothingIsSavedYet()
    {
        var result = await CreateService().GetAsync();

        Assert.Equal(SiteSettingsRules.DefaultCompanyName, result.CompanyName);
        Assert.Null(result.ContactEmail);
        Assert.Null(result.UpdatedAt);
    }

    [Fact]
    public async Task Update_CreatesTheSettings_TheFirstTime_AndUpdatesTheSameRowAfter()
    {
        var service = CreateService();

        var first = await service.UpdateAsync(Request());
        var second = await service.UpdateAsync(Request(company: "Otra razón social"));

        Assert.Single(_settings.Items);
        Assert.Equal("Mi empresa, S.A. de C.V.", first.CompanyName);
        Assert.Equal("Otra razón social", second.CompanyName);
        Assert.Equal(2, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_KeepsOnlyTheDigitsOfTheWhatsAppNumber_AndClearsBlankFields()
    {
        var saved = await CreateService().UpdateAsync(Request(whatsApp: " +52 (1) 55-1234-5678 ", email: "  ", hours: ""));

        Assert.Equal("5215512345678", saved.WhatsAppNumber);
        Assert.Null(saved.ContactEmail);
        Assert.Null(saved.SupportHours);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_RequiresTheCompanyName(string company) =>
        await Assert.ThrowsAsync<ValidationException>(() => CreateService().UpdateAsync(Request(company: company)));

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@")]
    public async Task Update_RejectsInvalidEmails(string email)
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ValidationException>(() => service.UpdateAsync(Request(email: email)));
        await Assert.ThrowsAsync<ValidationException>(() => service.UpdateAsync(Request(privacyEmail: email)));
        Assert.Empty(_settings.Items);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abcdefghijk")]
    [InlineData("1234567890123456")]
    [InlineData("55-1234-5678 ext 3")]
    public async Task Update_RejectsInvalidWhatsAppNumbers(string number) =>
        await Assert.ThrowsAsync<ValidationException>(() => CreateService().UpdateAsync(Request(whatsApp: number)));

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hola")]
    [InlineData("facebook.com/empresa")]
    public async Task Update_RejectsSocialLinksThatAreNotWebAddresses(string url) =>
        await Assert.ThrowsAsync<ValidationException>(() => CreateService().UpdateAsync(Request(facebook: url)));

    [Fact]
    public async Task Update_RejectsTooLongValues()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ValidationException>(() => service.UpdateAsync(Request(company: new string('x', SiteSettingsLimits.CompanyName + 1))));
        await Assert.ThrowsAsync<ValidationException>(() => service.UpdateAsync(Request(hours: new string('x', SiteSettingsLimits.SupportHours + 1))));
    }

    // ---- Lo que ve un visitante ----

    [Fact]
    public async Task Public_ShowsOnlyThePlatformName_WhenNothingIsSaved()
    {
        var result = await new PublicSiteSettingsService(_settings).GetAsync();

        Assert.Equal(SiteSettingsRules.DefaultCompanyName, result.CompanyName);
        Assert.Null(result.ContactEmail);
        Assert.Null(result.WhatsAppNumber);
    }

    [Fact]
    public async Task Public_UsesTheContactEmail_ForPrivacy_WhenNoOtherIsSet()
    {
        await CreateService().UpdateAsync(Request(privacyEmail: null));

        var result = await new PublicSiteSettingsService(_settings).GetAsync();

        Assert.Equal("contacto@empresa.example", result.PrivacyEmail);
    }

    [Fact]
    public async Task Public_ReturnsTheSavedSettings()
    {
        await CreateService().UpdateAsync(Request());

        var result = await new PublicSiteSettingsService(_settings).GetAsync();

        Assert.Equal("Mi empresa, S.A. de C.V.", result.CompanyName);
        Assert.Equal("privacidad@empresa.example", result.PrivacyEmail);
        Assert.Equal("5215512345678", result.WhatsAppNumber);
        Assert.Equal("https://facebook.com/empresa", result.FacebookUrl);
    }
}
