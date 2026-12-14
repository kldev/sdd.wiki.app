using SddWiki.Api.Features.Backups;

namespace SddWiki.Api.Startup.Services;

public static class BackupServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>Backups to S3: the storage, the job channel, the runner and the one background worker (queue and nightly schedule).</summary>
        public void AddWikiBackups()
        {
            builder.Services.Configure<BackupDefaults>(builder.Configuration.GetSection("Backups:Defaults"));
            builder.Services.AddSingleton<BackupSecretProtector>();
            builder.Services.AddSingleton<BackupStorage>();
            builder.Services.AddSingleton<BackupJobs>();
            builder.Services.AddSingleton<BackupRunner>();
            builder.Services.AddHostedService<BackupWorker>();
        }
    }
}
