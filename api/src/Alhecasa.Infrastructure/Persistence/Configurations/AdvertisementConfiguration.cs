using Alhecasa.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Alhecasa.Infrastructure.Persistence.Configurations;

internal sealed class AdvertisementConfiguration : IEntityTypeConfiguration<Advertisement>
{
    public void Configure(EntityTypeBuilder<Advertisement> builder)
    {
        builder.ToTable("Advertisements");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        // Los límites vienen de AdvertisementLimits, los mismos que usa la validación.
        builder.Property(a => a.Title).IsRequired().HasMaxLength(AdvertisementLimits.Title);
        builder.Property(a => a.Text).HasMaxLength(AdvertisementLimits.Text);
        builder.Property(a => a.ButtonLabel).IsRequired().HasMaxLength(AdvertisementLimits.ButtonLabel);
        builder.Property(a => a.TargetUrl).IsRequired().HasMaxLength(AdvertisementLimits.TargetUrl);

        // Las páginas son banderas combinadas: se guardan como un entero.
        builder.Property(a => a.Placements).IsRequired();
        builder.Property(a => a.SortOrder).IsRequired();
        builder.Property(a => a.StartsOn);
        builder.Property(a => a.EndsOn);
        builder.Property(a => a.IsActive).IsRequired();
        builder.Property(a => a.ImageStorageKey).HasMaxLength(64);
        builder.Property(a => a.ImageContentType).HasMaxLength(50);
        builder.Property(a => a.ViewCount).IsRequired();
        builder.Property(a => a.ClickCount).IsRequired();
        builder.Property(a => a.CreatedAt).IsRequired();

        builder.Ignore(a => a.HasImage);

        // Lo que consulta la barra lateral: activos y no eliminados, por orden de aparición.
        builder.HasIndex(a => new { a.IsDeleted, a.IsActive, a.SortOrder });
    }
}
