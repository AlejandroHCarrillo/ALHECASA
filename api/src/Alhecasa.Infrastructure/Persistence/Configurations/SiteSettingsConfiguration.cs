using Alhecasa.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Alhecasa.Infrastructure.Persistence.Configurations;

internal sealed class SiteSettingsConfiguration : IEntityTypeConfiguration<SiteSettings>
{
    public void Configure(EntityTypeBuilder<SiteSettings> builder)
    {
        builder.ToTable("SiteSettings");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        // Los límites vienen de SiteSettingsLimits, los mismos que usa la validación.
        builder.Property(s => s.CompanyName).IsRequired().HasMaxLength(SiteSettingsLimits.CompanyName);
        builder.Property(s => s.ContactEmail).HasMaxLength(SiteSettingsLimits.Email);
        builder.Property(s => s.PrivacyEmail).HasMaxLength(SiteSettingsLimits.Email);
        builder.Property(s => s.WhatsAppNumber).HasMaxLength(SiteSettingsLimits.WhatsAppMaxDigits);
        builder.Property(s => s.SupportHours).HasMaxLength(SiteSettingsLimits.SupportHours);
        builder.Property(s => s.Address).HasMaxLength(SiteSettingsLimits.Address);
        builder.Property(s => s.FacebookUrl).HasMaxLength(SiteSettingsLimits.SocialUrl);
        builder.Property(s => s.InstagramUrl).HasMaxLength(SiteSettingsLimits.SocialUrl);
        builder.Property(s => s.XUrl).HasMaxLength(SiteSettingsLimits.SocialUrl);
        builder.Property(s => s.YouTubeUrl).HasMaxLength(SiteSettingsLimits.SocialUrl);
        builder.Property(s => s.CreatedAt).IsRequired();
    }
}
