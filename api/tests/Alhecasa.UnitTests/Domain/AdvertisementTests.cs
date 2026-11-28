using Alhecasa.Domain.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;

namespace Alhecasa.UnitTests.Domain;

public sealed class AdvertisementTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    internal static AdvertisementData Data(
        string title = "Hipoteca sin comisión",
        string? text = "Solicita tu crédito.",
        string buttonLabel = "Más información",
        string url = "https://banco.example/credito",
        AdPlacement placements = AdPlacement.Landing,
        int order = 0,
        DateOnly? startsOn = null,
        DateOnly? endsOn = null,
        bool isActive = true) =>
        new(title, text, buttonLabel, url, placements, order, startsOn, endsOn, isActive);

    [Fact]
    public void New_TrimsTheTextsAndSavesTheData()
    {
        var ad = new Advertisement(Data(title: "  Hipoteca ", text: "  Texto  ", buttonLabel: " Ver ", url: " https://banco.example/x "));

        Assert.Equal("Hipoteca", ad.Title);
        Assert.Equal("Texto", ad.Text);
        Assert.Equal("Ver", ad.ButtonLabel);
        Assert.Equal("https://banco.example/x", ad.TargetUrl);
        Assert.True(ad.IsActive);
        Assert.False(ad.HasImage);
        Assert.Equal(0, ad.ViewCount);
        Assert.Equal(0, ad.ClickCount);
    }

    [Fact]
    public void BlankText_IsStoredAsNoText() =>
        Assert.Null(new Advertisement(Data(text: "   ")).Text);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TitleAndButton_AreRequired(string blank)
    {
        Assert.Throws<DomainException>(() => new Advertisement(Data(title: blank)));
        Assert.Throws<DomainException>(() => new Advertisement(Data(buttonLabel: blank)));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html;base64,AAAA")]
    [InlineData("ftp://banco.example/x")]
    [InlineData("/relativa")]
    [InlineData("banco.example")]
    [InlineData("")]
    public void TheTargetAddress_MustBeHttpOrHttps(string url) =>
        Assert.Throws<DomainException>(() => new Advertisement(Data(url: url)));

    [Fact]
    public void AtLeastOnePage_IsRequired_AndOnlyKnownOnes()
    {
        Assert.Throws<DomainException>(() => new Advertisement(Data(placements: AdPlacement.None)));
        Assert.Throws<DomainException>(() => new Advertisement(Data(placements: (AdPlacement)64)));
        Assert.Equal(AdPlacement.Landing | AdPlacement.Zones, new Advertisement(Data(placements: AdPlacement.Landing | AdPlacement.Zones)).Placements);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(AdvertisementLimits.MaxSortOrder + 1)]
    public void TheOrder_MustBeInRange(int order) =>
        Assert.Throws<DomainException>(() => new Advertisement(Data(order: order)));

    [Fact]
    public void TheEndDate_CannotBeBeforeTheStartDate()
    {
        Assert.Throws<DomainException>(() => new Advertisement(Data(startsOn: Today, endsOn: Today.AddDays(-1))));

        // Un solo día de vigencia es válido.
        var oneDay = new Advertisement(Data(startsOn: Today, endsOn: Today));
        Assert.True(oneDay.IsVisibleOn(Today));
    }

    [Fact]
    public void Status_DependsOnTheSwitchAndTheDates()
    {
        Assert.Equal(AdStatus.Active, new Advertisement(Data()).StatusOn(Today));
        Assert.Equal(AdStatus.Inactive, new Advertisement(Data(isActive: false)).StatusOn(Today));
        Assert.Equal(AdStatus.Scheduled, new Advertisement(Data(startsOn: Today.AddDays(1))).StatusOn(Today));
        Assert.Equal(AdStatus.Expired, new Advertisement(Data(endsOn: Today.AddDays(-1))).StatusOn(Today));

        // Los dos extremos de la vigencia cuentan.
        var window = new Advertisement(Data(startsOn: Today, endsOn: Today.AddDays(3)));
        Assert.Equal(AdStatus.Active, window.StatusOn(Today));
        Assert.Equal(AdStatus.Active, window.StatusOn(Today.AddDays(3)));
        Assert.Equal(AdStatus.Expired, window.StatusOn(Today.AddDays(4)));

        // Desactivado manda sobre las fechas.
        Assert.Equal(AdStatus.Inactive, new Advertisement(Data(isActive: false, startsOn: Today.AddDays(5))).StatusOn(Today));
    }

    [Fact]
    public void Update_ReplacesTheData_AndKeepsTheImageAndTheCounts()
    {
        var ad = new Advertisement(Data());
        ad.SetImage("key.png", "image/png");

        ad.Update(Data(title: "Nuevo", placements: AdPlacement.Workspace, isActive: false));

        Assert.Equal("Nuevo", ad.Title);
        Assert.Equal(AdPlacement.Workspace, ad.Placements);
        Assert.False(ad.IsActive);
        Assert.Equal("key.png", ad.ImageStorageKey);
    }

    [Fact]
    public void Update_WithInvalidData_ChangesNothing()
    {
        var ad = new Advertisement(Data(title: "Original"));

        Assert.Throws<DomainException>(() => ad.Update(Data(title: "Otro", url: "javascript:x")));

        Assert.Equal("Original", ad.Title);
    }

    [Fact]
    public void Image_ReturnsThePreviousKey_WhenReplacedOrRemoved()
    {
        var ad = new Advertisement(Data());

        Assert.Null(ad.SetImage("a.png", "image/png"));
        Assert.True(ad.HasImage);
        Assert.Equal("a.png", ad.SetImage("b.jpg", "image/jpeg"));
        Assert.Equal("image/jpeg", ad.ImageContentType);
        Assert.Equal("b.jpg", ad.RemoveImage());
        Assert.False(ad.HasImage);
        Assert.Null(ad.ImageContentType);
        Assert.Null(ad.RemoveImage());
    }
}
