using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Backups;

namespace SddWiki.Persistence.Configurations;

internal sealed class BackupSettingsConfiguration : IEntityTypeConfiguration<BackupSettings>
{
    public void Configure(EntityTypeBuilder<BackupSettings> builder)
    {
        builder.ToTable("backup_settings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Endpoint).HasMaxLength(300);
        builder.Property(s => s.Bucket).HasMaxLength(63);
        builder.Property(s => s.Region).HasMaxLength(64);
        builder.Property(s => s.Prefix).HasMaxLength(201);
        builder.Property(s => s.AccessKeyId).HasMaxLength(128);
        builder.Property(s => s.ProtectedSecret).HasMaxLength(2000);
        builder.Property(s => s.TimeZone).HasMaxLength(64);
    }
}

internal sealed class BackupConfiguration : IEntityTypeConfiguration<Backup>
{
    public void Configure(EntityTypeBuilder<Backup> builder)
    {
        builder.ToTable("backups");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Trigger).HasConversion<string>().HasMaxLength(16);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(b => b.ObjectKey).HasMaxLength(300);
        builder.Property(b => b.Error).HasMaxLength(Backup.ErrorMaxLength);
        builder.HasIndex(b => b.StartedAt);
        // at most one backup at a time: a second start fails on this index (409 backup.running)
        builder.HasIndex(b => b.Status).IsUnique().HasFilter("status = 'Running'").HasDatabaseName("ix_backups_single_running");
        builder.HasOne<User>().WithMany().HasForeignKey(b => b.StartedById).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class RestoreRunConfiguration : IEntityTypeConfiguration<RestoreRun>
{
    public void Configure(EntityTypeBuilder<RestoreRun> builder)
    {
        builder.ToTable("restore_runs");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.SpaceKey).HasMaxLength(10);
        builder.Property(r => r.Summary).HasMaxLength(1000);
        builder.Property(r => r.Error).HasMaxLength(2000);
        builder.HasIndex(r => r.StartedAt);
        // no foreign keys to backups: retention may remove the source and the safety backup, the run stays as a record

        builder.HasOne<User>().WithMany().HasForeignKey(r => r.StartedById).OnDelete(DeleteBehavior.Restrict);
    }
}
