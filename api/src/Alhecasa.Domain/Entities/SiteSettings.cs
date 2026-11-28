using Alhecasa.Domain.Common;

namespace Alhecasa.Domain.Entities;

/// <summary>
/// Datos editables de la configuración del sitio. Todos son opcionales salvo el nombre de la empresa: lo que quede vacío no se
/// muestra en el pie de página.
/// </summary>
/// <param name="CompanyName">Razón social que aparece en el © del pie de página.</param>
/// <param name="ContactEmail">Correo general de contacto.</param>
/// <param name="PrivacyEmail">Correo para ejercer los derechos ARCO. Si se omite, se usa el de contacto.</param>
/// <param name="WhatsAppNumber">Solo dígitos, con la clave del país (por ejemplo 5215512345678).</param>
/// <param name="SupportHours">Horario de atención, en texto libre.</param>
/// <param name="Address">Domicilio de la empresa.</param>
public sealed record SiteSettingsData(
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

/// <summary>Longitudes de la configuración del sitio. Las usan la validación de la API y el esquema de la base.</summary>
public static class SiteSettingsLimits
{
    public const int CompanyName = 150;
    public const int Email = 254;
    public const int SupportHours = 150;
    public const int Address = 250;
    public const int SocialUrl = 300;
    public const int WhatsAppMinDigits = 10;
    public const int WhatsAppMaxDigits = 15;
}

/// <summary>
/// La configuración del sitio: los datos de la empresa que se muestran en el pie de página (razón social, contacto, horario, redes).
/// Es de la plataforma (no de una inmobiliaria) y hay una sola: solo el administrador de plataforma la edita.
/// </summary>
public class SiteSettings : BaseEntity
{
    private SiteSettings()
    {
    }

    public SiteSettings(SiteSettingsData data) => Apply(data);

    public string CompanyName { get; private set; } = string.Empty;

    public string? ContactEmail { get; private set; }

    public string? PrivacyEmail { get; private set; }

    public string? WhatsAppNumber { get; private set; }

    public string? SupportHours { get; private set; }

    public string? Address { get; private set; }

    public string? FacebookUrl { get; private set; }

    public string? InstagramUrl { get; private set; }

    public string? XUrl { get; private set; }

    public string? YouTubeUrl { get; private set; }

    public void Update(SiteSettingsData data) => Apply(data);

    private void Apply(SiteSettingsData data)
    {
        if (string.IsNullOrWhiteSpace(data.CompanyName))
        {
            throw new ArgumentException("The company name is required.", nameof(data));
        }

        CompanyName = data.CompanyName.Trim();
        ContactEmail = Clean(data.ContactEmail);
        PrivacyEmail = Clean(data.PrivacyEmail);
        WhatsAppNumber = Clean(data.WhatsAppNumber);
        SupportHours = Clean(data.SupportHours);
        Address = Clean(data.Address);
        FacebookUrl = Clean(data.FacebookUrl);
        InstagramUrl = Clean(data.InstagramUrl);
        XUrl = Clean(data.XUrl);
        YouTubeUrl = Clean(data.YouTubeUrl);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
