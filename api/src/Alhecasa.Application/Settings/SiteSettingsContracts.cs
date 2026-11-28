using System.Text.RegularExpressions;
using Alhecasa.Application.Agencies;
using Alhecasa.Domain.Entities;
using FluentValidation;

namespace Alhecasa.Application.Settings;

/// <summary>La configuración del sitio tal como la edita el administrador de plataforma.</summary>
public sealed record SiteSettingsDto(
    string CompanyName,
    string? ContactEmail,
    string? PrivacyEmail,
    string? WhatsAppNumber,
    string? SupportHours,
    string? Address,
    string? FacebookUrl,
    string? InstagramUrl,
    string? XUrl,
    string? YouTubeUrl,
    DateTimeOffset? UpdatedAt);

/// <summary>Los datos de la configuración. Lo que se deje vacío no se muestra en el pie de página.</summary>
public sealed record SaveSiteSettingsRequest(
    string CompanyName,
    string? ContactEmail,
    string? PrivacyEmail,
    string? WhatsAppNumber,
    string? SupportHours,
    string? Address,
    string? FacebookUrl,
    string? InstagramUrl,
    string? XUrl,
    string? YouTubeUrl)
{
    internal SiteSettingsData ToData() => new(
        CompanyName,
        ContactEmail,
        PrivacyEmail,
        SiteSettingsRules.NormalizeWhatsApp(WhatsAppNumber),
        SupportHours,
        Address,
        FacebookUrl,
        InstagramUrl,
        XUrl,
        YouTubeUrl);
}

/// <summary>
/// Lo que ve un visitante para armar el pie de página. No requiere sesión. <paramref name="PrivacyEmail"/> ya viene resuelto:
/// si no se capturó uno aparte, es el correo de contacto.
/// </summary>
public sealed record PublicSiteSettingsDto(
    string CompanyName,
    string? ContactEmail,
    string? PrivacyEmail,
    string? WhatsAppNumber,
    string? SupportHours,
    string? Address,
    string? FacebookUrl,
    string? InstagramUrl,
    string? XUrl,
    string? YouTubeUrl);

public static partial class SiteSettingsRules
{
    /// <summary>Nombre que se muestra mientras el administrador no capture la razón social.</summary>
    public const string DefaultCompanyName = "ALHECASA";

    [GeneratedRegex(@"^[\d\s+\-()]+$")]
    private static partial Regex WhatsAppCharacters();

    /// <summary>Deja solo los dígitos (quita +, espacios, guiones y paréntesis). Devuelve null si no hay nada.</summary>
    public static string? NormalizeWhatsApp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    internal static bool IsWhatsApp(string value) =>
        WhatsAppCharacters().IsMatch(value.Trim())
        && NormalizeWhatsApp(value) is { Length: >= SiteSettingsLimits.WhatsAppMinDigits and <= SiteSettingsLimits.WhatsAppMaxDigits };
}

public sealed class SaveSiteSettingsRequestValidator : AbstractValidator<SaveSiteSettingsRequest>
{
    public SaveSiteSettingsRequestValidator()
    {
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(SiteSettingsLimits.CompanyName);

        RuleFor(x => x.ContactEmail).MaximumLength(SiteSettingsLimits.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.ContactEmail));
        RuleFor(x => x.PrivacyEmail).MaximumLength(SiteSettingsLimits.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.PrivacyEmail));

        RuleFor(x => x.WhatsAppNumber)
            .Must(value => string.IsNullOrWhiteSpace(value) || SiteSettingsRules.IsWhatsApp(value))
            .WithMessage($"'{{PropertyName}}' must have between {SiteSettingsLimits.WhatsAppMinDigits} and {SiteSettingsLimits.WhatsAppMaxDigits} digits, including the country code.");

        RuleFor(x => x.SupportHours).MaximumLength(SiteSettingsLimits.SupportHours);
        RuleFor(x => x.Address).MaximumLength(SiteSettingsLimits.Address);

        // Los enlaces se publican en el pie de página: solo http o https (nunca javascript:, data:, etc.).
        RuleFor(x => x.FacebookUrl).SocialUrl();
        RuleFor(x => x.InstagramUrl).SocialUrl();
        RuleFor(x => x.XUrl).SocialUrl();
        RuleFor(x => x.YouTubeUrl).SocialUrl();
    }
}

internal static class SiteSettingsValidationExtensions
{
    public static IRuleBuilderOptions<T, string?> SocialUrl<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(SiteSettingsLimits.SocialUrl)
            .Must(value => string.IsNullOrWhiteSpace(value) || AgencyRules.IsWebAddress(value))
            .WithMessage("'{PropertyName}' must be a web address that starts with http:// or https://.");
}