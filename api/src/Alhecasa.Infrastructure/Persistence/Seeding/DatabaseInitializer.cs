using Alhecasa.Application.Abstractions;
using Alhecasa.Application.Common;
using Alhecasa.Application.Locations;
using Alhecasa.Application.Properties;
using Alhecasa.Domain.Common;
using Alhecasa.Domain.Entities;
using Alhecasa.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Alhecasa.Infrastructure.Persistence.Seeding;

public static class DatabaseInitializer
{
    /// <summary>Aplica las migraciones pendientes.</summary>
    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AlhecasaDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        await LinkLocationsAsync(scope.ServiceProvider, cancellationToken);
    }

    /// <summary>
    /// Enlaza con el catálogo de ubicaciones las propiedades que todavía no lo están (las anteriores al catálogo y las de ejemplo),
    /// y da de alta los 32 estados de México. Es idempotente: sin propiedades por enlazar no hace nada.
    /// </summary>
    public static async Task LinkLocationsAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var db = services.GetRequiredService<AlhecasaDbContext>();
        var resolver = services.GetRequiredService<ILocationResolver>();
        var properties = services.GetRequiredService<IPropertyRepository>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");

        var existing = (await db.GeoStates.Select(s => s.Slug).ToListAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);
        var missing = MexicanStates.Names.Where(name => !existing.Contains(Slug.From(name))).ToList();
        if (missing.Count > 0)
        {
            db.GeoStates.AddRange(missing.Select(name => new GeoState(name)));
            await db.SaveChangesAsync(cancellationToken);
        }

        var pending = await properties.ListWithoutLocationAsync(cancellationToken);
        var linked = 0;
        foreach (var property in pending)
        {
            try
            {
                var location = await resolver.ResolveAsync(property.State, property.City, property.Neighborhood, cancellationToken);
                property.SetLocation(location.StateId, location.StateName, location.CityId, location.CityName, location.NeighborhoodId, location.NeighborhoodName);
                linked++;
            }
            catch (DomainException exception)
            {
                logger.LogWarning("Property {PropertyId} could not be linked to the location catalog: {Message}", property.Id, exception.Message);
            }
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        if (linked > 0)
        {
            logger.LogInformation("Linked {Count} properties to the location catalog.", linked);
        }
    }

    /// <summary>Crea el administrador de plataforma y la inmobiliaria demo si están configurados y no existen.</summary>
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        var options = sp.GetRequiredService<IOptions<SeedOptions>>().Value;
        var db = sp.GetRequiredService<AlhecasaDbContext>();
        var hasher = sp.GetRequiredService<IPasswordHasher>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");

        await EnsurePlansAsync(db, logger, cancellationToken);
        await EnsureSiteSettingsAsync(db, logger, cancellationToken);

        if (options.PlatformAdmin is { IsConfigured: true } admin)
        {
            await EnsureUserAsync(db, hasher, logger, admin, UserRole.PlatformAdmin, null, cancellationToken);
        }

        if (options.DemoAgency is { } demo && !string.IsNullOrWhiteSpace(demo.Name) && !string.IsNullOrWhiteSpace(demo.Email))
        {
            var agencyEmail = EmailNormalizer.Normalize(demo.Email);
            var agency = await db.Agencies.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => !a.IsDeleted && a.Email == agencyEmail, cancellationToken);

            if (agency is null)
            {
                agency = new Agency(demo.Name.Trim(), agencyEmail, demo.Phone);
                db.Agencies.Add(agency);
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Seeded demo agency {Agency}.", agency.Name);
            }

            if (demo.Admin is { IsConfigured: true } agencyAdmin)
            {
                await EnsureUserAsync(db, hasher, logger, agencyAdmin, UserRole.AgencyAdmin, agency.Id, cancellationToken);
            }

            if (demo.SampleProperties)
            {
                await EnsureSamplePropertiesAsync(db, logger, agency.Id, cancellationToken);
                await EnsureSampleCoordinatesAsync(db, logger, agency.Id, cancellationToken);
                await EnsureAdvancedDetailsAsync(db, logger, agency.Id, SampleProperties.All, cancellationToken);

                if (!string.IsNullOrWhiteSpace(demo.SampleImagesPath))
                {
                    var folder = Path.GetFullPath(Path.IsPathRooted(demo.SampleImagesPath)
                        ? demo.SampleImagesPath
                        : Path.Combine(sp.GetRequiredService<IHostEnvironment>().ContentRootPath, demo.SampleImagesPath));
                    await EnsureSampleImagesAsync(db, sp.GetRequiredService<IImageStorage>(), logger, agency.Id, folder, cancellationToken);
                }
            }
        }

        if (options.DemoAgency is { SampleProperties: true } sampleDemo)
        {
            var contentRoot = sp.GetRequiredService<IHostEnvironment>().ContentRootPath;
            var imagesFolder = string.IsNullOrWhiteSpace(sampleDemo.SampleImagesPath)
                ? null
                : Path.GetFullPath(Path.IsPathRooted(sampleDemo.SampleImagesPath)
                    ? sampleDemo.SampleImagesPath
                    : Path.Combine(contentRoot, sampleDemo.SampleImagesPath));
            await EnsureSampleAdvertisementsAsync(db, sp.GetRequiredService<IImageStorage>(), sp.GetRequiredService<TimeProvider>(),
                logger, imagesFolder, cancellationToken);
        }

        if (options.DemoCatalog is { IsConfigured: true } catalog)
        {
            await EnsureDemoCatalogAsync(db, hasher, sp.GetRequiredService<IImageStorage>(), logger, catalog,
                sp.GetRequiredService<IHostEnvironment>().ContentRootPath, cancellationToken);
        }

        // Las propiedades de ejemplo se crean sin pasar por el servicio: se enlazan al catálogo de ubicaciones aquí.
        await LinkLocationsAsync(sp, cancellationToken);
    }

    /// <summary>
    /// Siembra el catálogo de planes la primera vez (cuando no existe ninguno): el plan gratuito de los particulares y unos planes de
    /// ejemplo con precios ilustrativos, que el administrador de plataforma debe revisar o cambiar. Después no vuelve a tocar el catálogo,
    /// así que lo que el administrador edite o elimine se respeta.
    /// </summary>
    private static async Task EnsurePlansAsync(AlhecasaDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        if (await db.Plans.AnyAsync(cancellationToken))
        {
            return;
        }

        const int unlimited = 0;
        var plans = new List<PlanData>
        {
            new("Gratuito", "Para particulares: hasta 3 anuncios sin costo.", PlanKind.Listings, PlanAudience.Individual, 3, null, 0m, CurrencyCode.MXN)
        };

        (int Limit, decimal Price)[] listings = [(100, 799m), (200, 1_399m), (300, 1_899m), (500, 2_799m), (unlimited, 4_999m)];
        plans.AddRange(listings.Select(l => new PlanData(
            l.Limit == unlimited ? "Premium ilimitado" : $"Inmobiliaria {l.Limit}",
            l.Limit == unlimited ? "Publicaciones ilimitadas, por mes." : $"Hasta {l.Limit} publicaciones, por mes.",
            PlanKind.Listings,
            PlanAudience.Company,
            l.Limit == unlimited ? null : l.Limit,
            BillingPeriod.Month,
            l.Price,
            CurrencyCode.MXN)));

        (int Limit, BillingPeriod Period, decimal Price)[] featured =
        [
            (1, BillingPeriod.Week, 79m), (3, BillingPeriod.Week, 199m), (5, BillingPeriod.Month, 499m),
            (10, BillingPeriod.Month, 899m), (50, BillingPeriod.Month, 3_499m), (unlimited, BillingPeriod.Year, 29_999m)
        ];
        var periodLabel = new Dictionary<BillingPeriod, string>
        {
            [BillingPeriod.Day] = "día", [BillingPeriod.Week] = "semana", [BillingPeriod.Month] = "mes", [BillingPeriod.Year] = "año"
        };
        plans.AddRange(featured.Select(f => new PlanData(
            f.Limit == unlimited ? $"Destacados ilimitados ({periodLabel[f.Period]})" : $"{f.Limit} {(f.Limit == 1 ? "destacado" : "destacados")} ({periodLabel[f.Period]})",
            f.Limit == unlimited ? $"Todos los anuncios que quieras destacados, por {periodLabel[f.Period]}." : $"{f.Limit} anuncios destacados a la vez, por {periodLabel[f.Period]}.",
            PlanKind.Featured,
            PlanAudience.Any,
            f.Limit == unlimited ? null : f.Limit,
            f.Period,
            f.Price,
            CurrencyCode.MXN)));

        db.Plans.AddRange(plans.Select(p => new Plan(p)));
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded the plan catalog with {Count} plans (free plan and examples).", plans.Count);
    }
    /// <summary>
    /// Siembra la configuración del sitio la primera vez (cuando no existe) con datos de ejemplo, para que el pie de página se vea
    /// completo. Son datos ficticios: el administrador de plataforma debe cambiarlos en «Configuración». Después no vuelve a tocarlos.
    /// </summary>
    private static async Task EnsureSiteSettingsAsync(AlhecasaDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        if (await db.SiteSettings.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        db.SiteSettings.Add(new SiteSettings(new SiteSettingsData(
            CompanyName: "ALHECASA Plataforma Inmobiliaria, S.A. de C.V.",
            ContactEmail: "contacto@alhecasa.example",
            PrivacyEmail: "privacidad@alhecasa.example",
            WhatsAppNumber: "5215512345678",
            SupportHours: "Lunes a sábado de 9:00 a 19:00 h",
            Address: "Av. Ejemplo 123, Col. Centro, C.P. 44100, Guadalajara, Jal.",
            FacebookUrl: "https://www.facebook.com/alhecasa",
            InstagramUrl: "https://www.instagram.com/alhecasa",
            XUrl: "https://x.com/alhecasa",
            YouTubeUrl: "https://www.youtube.com/@alhecasa")));
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded the site settings with example data (change them in Configuración).");
    }

    /// <summary>
    /// Pone la ubicación a las propiedades de ejemplo que se sembraron antes de que existieran las coordenadas.
    /// Solo toca las que no tienen ninguna; en desarrollo, una propiedad de ejemplo a la que se le quite la ubicación la recupera al reiniciar.
    /// </summary>
    private static async Task EnsureSampleCoordinatesAsync(
        AlhecasaDbContext db,
        ILogger logger,
        Guid agencyId,
        CancellationToken cancellationToken)
    {
        var updated = 0;
        foreach (var sample in SampleProperties.All.Where(s => s.Latitude is not null))
        {
            var title = sample.Title;
            var property = await db.Properties.IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.AgencyId == agencyId && !p.IsDeleted && p.Title == title, cancellationToken);
            if (property is null || property.Latitude is not null || property.Longitude is not null)
            {
                continue;
            }

            property.SetCoordinates(sample.Latitude, sample.Longitude);
            updated++;
        }

        if (updated > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded the location of {Count} sample properties.", updated);
        }
    }

    /// <summary>
    /// Completa estacionamientos, mascotas, amueblado y amenidades de las propiedades de ejemplo que se sembraron antes de
    /// que existieran esos datos. Solo toca las que no tienen ninguno capturado (ver <see cref="Property.CompleteAdvancedDetails"/>).
    /// </summary>
    private static async Task EnsureAdvancedDetailsAsync(
        AlhecasaDbContext db,
        ILogger logger,
        Guid agencyId,
        IReadOnlyList<PropertyData> samples,
        CancellationToken cancellationToken)
    {
        var updated = 0;
        foreach (var sample in samples)
        {
            if (sample.ParkingSpaces is null && !sample.PetsAllowed && !sample.Furnished && sample.Amenities == Amenity.None)
            {
                continue;
            }

            var title = sample.Title;
            var property = await db.Properties.IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.AgencyId == agencyId && !p.IsDeleted && p.Title == title, cancellationToken);
            if (property?.CompleteAdvancedDetails(sample.ParkingSpaces, sample.PetsAllowed, sample.Furnished, sample.Amenities) == true)
            {
                updated++;
            }
        }

        if (updated > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded the advanced details of {Count} sample properties.", updated);
        }
    }

    /// <summary>
    /// Asigna fotos a las propiedades de ejemplo que no tienen ninguna (nunca toca las que ya tienen imágenes).
    /// Cada archivo se valida por su contenido, igual que una subida real.
    /// </summary>
    /// <summary>
    /// Siembra unos anuncios de ejemplo para la barra lateral (solo desarrollo): distintas páginas, con y sin imagen, uno
    /// programado y uno apagado. Solo se crean si la tabla está vacía (sin contar los borrados), así que lo que el
    /// administrador edite o elimine se respeta. Si ya hay anuncios, solo se pone la foto a los de ejemplo que no tengan.
    /// </summary>
    private static async Task EnsureSampleAdvertisementsAsync(
        AlhecasaDbContext db,
        IImageStorage storage,
        TimeProvider timeProvider,
        ILogger logger,
        string? imagesFolder,
        CancellationToken cancellationToken)
    {
        // Sin contar los borrados: lo que el administrador elimine no se vuelve a crear.
        var alreadySeeded = await db.Advertisements.IgnoreQueryFilters().AnyAsync(cancellationToken);
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        const AdPlacement Home = AdPlacement.Landing | AdPlacement.Zones | AdPlacement.PropertyDetail;
        const AdPlacement Business = AdPlacement.AgencyPage | AdPlacement.Workspace | AdPlacement.Zones;

        // Las imágenes salen de las carpetas de propiedades de ejemplo (01, 02…); sin carpeta, el anuncio va solo con texto.
        var samples = new (AdvertisementData Data, string? ImageFolder)[]
        {
            (new AdvertisementData("Crédito hipotecario con tasa preferente", "Compara opciones para tu primera casa. La simulación no tiene costo ni compromiso.",
                "Cotizar ahora", "https://example.com/credito-hipotecario", Home, 0, null, null), "01"),
            (new AdvertisementData("Seguro de hogar desde $199 al mes", "Protege tu casa contra incendios, robo y daños por agua.",
                "Ver planes", "https://example.com/seguro-hogar", AdPlacement.Landing | AdPlacement.AgencyPage, 1, null, null), "02"),
            (new AdvertisementData("Mudanzas en tu colonia", "Cotiza sin costo y recibe respuesta el mismo día.",
                "Pedir cotización", "https://example.com/mudanzas", Business | AdPlacement.PropertyDetail, 2, null, null), "03"),
            (new AdvertisementData("Remodelación y pintura", "Renueva tu propiedad antes de venderla o rentarla.",
                "Conocer más", "https://example.com/remodelacion", AdPlacement.Workspace | AdPlacement.AgencyPage, 3, null, null), "05"),
            (new AdvertisementData("Avalúos certificados", "Conoce el valor real de tu propiedad con un perito registrado.",
                "Solicitar avalúo", "https://example.com/avaluos", AdPlacement.Landing, 4, today.AddDays(30), null), "04"),
            (new AdvertisementData("Promoción de invierno", "Descuento en destacados por temporada.",
                "Ver promoción", "https://example.com/promocion", AdPlacement.Landing, 5, null, null, IsActive: false), "06"),
        };

        if (alreadySeeded)
        {
            // Ya hay anuncios: a un ejemplo que todavía no tenga foto se le pone la de su carpeta (como las propiedades de ejemplo).
            var assigned = 0;
            foreach (var (data, imageFolder) in samples)
            {
                if (imagesFolder is null || imageFolder is null)
                {
                    continue;
                }

                var advertisement = await db.Advertisements.FirstOrDefaultAsync(a => a.Title == data.Title, cancellationToken);
                if (advertisement is null || advertisement.HasImage)
                {
                    continue;
                }

                if (await SaveFirstImageAsync(Path.Combine(imagesFolder, imageFolder), storage, cancellationToken) is { } image)
                {
                    advertisement.SetImage(image.Key, image.ContentType);
                    assigned++;
                }
            }

            if (assigned > 0)
            {
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Seeded images for {Count} sample advertisements.", assigned);
            }

            return;
        }

        foreach (var (data, imageFolder) in samples)
        {
            var advertisement = new Advertisement(data);
            if (imagesFolder is not null && imageFolder is not null &&
                await SaveFirstImageAsync(Path.Combine(imagesFolder, imageFolder), storage, cancellationToken) is { } image)
            {
                advertisement.SetImage(image.Key, image.ContentType);
            }

            db.Advertisements.Add(advertisement);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} sample advertisements.", samples.Length);
    }

    /// <summary>Guarda la primera foto válida de una carpeta y devuelve su clave y su tipo, o null si no hay ninguna.</summary>
    private static async Task<(string Key, string ContentType)?> SaveFirstImageAsync(string directory, IImageStorage storage, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        foreach (var path in Directory.EnumerateFiles(directory).Order(StringComparer.OrdinalIgnoreCase))
        {
            var info = new FileInfo(path);
            if (info.Length is 0 or > PropertyImageRules.MaxBytes)
            {
                continue;
            }

            var header = new byte[PropertyImageRules.HeaderLength];
            await using (var probe = info.OpenRead())
            {
                await probe.ReadAtLeastAsync(header, 1, throwOnEndOfStream: false, cancellationToken);
            }

            if (PropertyImageRules.Detect(header) is not { } format)
            {
                continue;
            }

            var key = $"{Guid.CreateVersion7():N}.{format.Extension}";
            await using (var content = info.OpenRead())
            {
                await storage.SaveAsync(key, content, cancellationToken);
            }

            return (key, format.ContentType);
        }

        return null;
    }

    private static async Task EnsureSampleImagesAsync(
        AlhecasaDbContext db,
        IImageStorage storage,
        ILogger logger,
        Guid agencyId,
        string folder,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(folder))
        {
            logger.LogWarning("Sample images folder {Folder} does not exist; run api/scripts/download-sample-images.ps1.", folder);
            return;
        }

        var assigned = 0;
        for (var index = 0; index < SampleProperties.All.Count; index++)
        {
            var directory = Path.Combine(folder, $"{index + 1:00}");
            if (!Directory.Exists(directory))
            {
                continue;
            }

            var title = SampleProperties.All[index].Title;
            var property = await db.Properties.IgnoreQueryFilters().Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.AgencyId == agencyId && !p.IsDeleted && p.Title == title, cancellationToken);
            if (property is null || property.Images.Count > 0)
            {
                continue;
            }

            await AddImagesFromFolderAsync(property, directory, storage, cancellationToken);

            await db.SaveChangesAsync(cancellationToken);
            assigned++;
        }

        if (assigned > 0)
        {
            logger.LogInformation("Seeded images for {Count} sample properties.", assigned);
        }
    }

    /// <summary>Guarda las fotos de una carpeta (validadas por su contenido, como una subida real) y las agrega a la propiedad.</summary>
    private static async Task AddImagesFromFolderAsync(
        Property property,
        string directory,
        IImageStorage storage,
        CancellationToken cancellationToken)
    {
            foreach (var path in Directory.EnumerateFiles(directory).Order(StringComparer.OrdinalIgnoreCase).Take(Property.MaxImages))
            {
                var info = new FileInfo(path);
                if (info.Length is 0 or > PropertyImageRules.MaxBytes)
                {
                    continue;
                }

                var header = new byte[PropertyImageRules.HeaderLength];
                await using (var probe = info.OpenRead())
                {
                    await probe.ReadAtLeastAsync(header, 1, throwOnEndOfStream: false, cancellationToken);
                }

                if (PropertyImageRules.Detect(header) is not { } format)
                {
                    continue;
                }

                var key = $"{Guid.CreateVersion7():N}.{format.Extension}";
                await using (var content = info.OpenRead())
                {
                    await storage.SaveAsync(key, content, cancellationToken);
                }

                property.AddImage(key, format.ContentType, info.Length);
            }


    }

    /// <summary>
    /// Siembra el catálogo de demostración: inmobiliarias, su personal y sus anuncios con fotos.
    /// Idempotente por correo y por título; lo que ya exista (o se haya borrado) no se vuelve a crear ni a resucitar.
    /// </summary>
    private static async Task EnsureDemoCatalogAsync(
        AlhecasaDbContext db,
        IPasswordHasher hasher,
        IImageStorage storage,
        ILogger logger,
        SeedDemoCatalog catalog,
        string contentRoot,
        CancellationToken cancellationToken)
    {
        var folder = Path.GetFullPath(Path.IsPathRooted(catalog.ImagesPath)
            ? catalog.ImagesPath
            : Path.Combine(contentRoot, catalog.ImagesPath));
        if (!Directory.Exists(folder))
        {
            logger.LogWarning("Demo catalog images folder {Folder} does not exist; listings will have no photos.", folder);
        }

        foreach (var data in DemoCatalog.Agencies)
        {
            var agencyEmail = EmailNormalizer.Normalize(data.Email);
            var agency = await db.Agencies.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => !a.IsDeleted && a.Email == agencyEmail, cancellationToken);
            if (agency is null)
            {
                agency = new Agency(data.Name, agencyEmail, data.Phone);
                db.Agencies.Add(agency);
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Seeded demo agency {Agency}.", agency.Name);
            }

            foreach (var user in data.Users)
            {
                await EnsureUserAsync(
                    db,
                    hasher,
                    logger,
                    new SeedUser { FirstName = user.FirstName, LastName = user.LastName, Email = user.Email, Password = catalog.Password },
                    user.Role,
                    agency.Id,
                    cancellationToken);
            }

            await EnsureAdvancedDetailsAsync(db, logger, agency.Id, data.Properties, cancellationToken);

            for (var index = 0; index < data.Properties.Count; index++)
            {
                var property = data.Properties[index];
                var title = property.Title;
                if (await db.Properties.IgnoreQueryFilters().AnyAsync(p => p.AgencyId == agency.Id && p.Title == title, cancellationToken))
                {
                    continue;
                }

                var entity = new Property(agency.Id, property);
                var directory = Path.Combine(folder, $"{data.FirstImageFolder + index:00}");
                if (Directory.Exists(directory))
                {
                    await AddImagesFromFolderAsync(entity, directory, storage, cancellationToken);
                }

                db.Properties.Add(entity);
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Seeded demo listing {Title} ({Images} photos).", title, entity.Images.Count);
            }
        }
    }
    /// <summary>Solo siembra si la inmobiliaria no tiene ninguna propiedad (aunque esté borrada), para no duplicar ni resucitar datos.</summary>
    private static async Task EnsureSamplePropertiesAsync(
        AlhecasaDbContext db,
        ILogger logger,
        Guid agencyId,
        CancellationToken cancellationToken)
    {
        if (await db.Properties.IgnoreQueryFilters().AnyAsync(p => p.AgencyId == agencyId, cancellationToken))
        {
            return;
        }

        db.Properties.AddRange(SampleProperties.All.Select(data => new Property(agencyId, data)));
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} sample properties.", SampleProperties.All.Count);
    }

    private static async Task EnsureUserAsync(
        AlhecasaDbContext db,
        IPasswordHasher hasher,
        ILogger logger,
        SeedUser seed,
        UserRole role,
        Guid? agencyId,
        CancellationToken cancellationToken)
    {
        var email = EmailNormalizer.Normalize(seed.Email);

        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => !u.IsDeleted && u.Email == email, cancellationToken))
        {
            return;
        }

        db.Users.Add(new User(
            string.IsNullOrWhiteSpace(seed.FirstName) ? role.ToString() : seed.FirstName.Trim(),
            string.IsNullOrWhiteSpace(seed.LastName) ? "Seed" : seed.LastName.Trim(),
            email,
            hasher.Hash(seed.Password),
            role,
            agencyId));

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Role} user {Email}.", role, email);
    }
}
