namespace Alhecasa.Domain.Enums;

/// <summary>Las páginas donde puede mostrarse un anuncio de la barra lateral derecha. Se combinan (un anuncio puede ir en varias).</summary>
[Flags]
public enum AdPlacement
{
    None = 0,

    /// <summary>La portada pública.</summary>
    Landing = 1,

    /// <summary>Las páginas por zona (<c>/venta/...</c> y <c>/renta/...</c>).</summary>
    Zones = 2,

    /// <summary>El detalle público de una publicación.</summary>
    PropertyDetail = 4,

    /// <summary>Las publicaciones de una inmobiliaria.</summary>
    AgencyPage = 8,

    /// <summary>El área de trabajo (con sesión).</summary>
    Workspace = 16
}

/// <summary>En qué situación está un anuncio hoy, según si está activo y su vigencia.</summary>
public enum AdStatus
{
    /// <summary>El administrador lo desactivó.</summary>
    Inactive = 1,

    /// <summary>Está activo pero su vigencia aún no empieza.</summary>
    Scheduled = 2,

    /// <summary>Se está mostrando.</summary>
    Active = 3,

    /// <summary>Su vigencia ya terminó.</summary>
    Expired = 4
}
