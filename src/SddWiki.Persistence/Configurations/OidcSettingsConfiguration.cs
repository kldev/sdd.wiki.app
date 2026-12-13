using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;

namespace SddWiki.Persistence.Configurations;

internal sealed class OidcSettingsConfiguration : IEntityTypeConfiguration<OidcSettings>
{
    public void Configure(EntityTypeBuilder<OidcSettings> builder)
    {
        builder.ToTable("oidc_settings", t => t.HasCheckConstraint("ck_oidc_settings_single_row", $"id = '{OidcSettings.SingletonId}'"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.DisplayName).HasMaxLength(OidcSettings.DisplayNameMaxLength);
        builder.Property(s => s.Authority).HasMaxLength(OidcSettings.AuthorityMaxLength);
        builder.Property(s => s.ClientId).HasMaxLength(OidcSettings.ClientIdMaxLength);
        // encrypted with ASP.NET Data Protection in the Api; never sent back to the browser
        builder.Property(s => s.ClientSecretProtected).HasMaxLength(2000);
    }
}
