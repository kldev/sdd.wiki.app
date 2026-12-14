using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Text;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Backups;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Backups;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

/// <summary>Backups to a real S3 (RustFS): settings, the connection test, a backup, its archive and restoring a space.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class BackupsTests(ApiFactory api, RustFsFixture s3) : IClassFixture<RustFsFixture>
{
    private const string Password = "kept safe every night";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id, string Login);

    private async Task<Person> PersonAsync(GlobalRole role = GlobalRole.Member)
    {
        var login = await api.CreateUserAsync(Password, role: role);
        var client = api.CreateClient();
        var signIn = await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        return new Person(client, (await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id, login);
    }

    private UpdateBackupSettings.Request Settings(string? secret = RustFsFixture.SecretKey, string bucket = "wiki-backups") =>
        new(s3.Endpoint, bucket, "us-east-1", "tests", RustFsFixture.AccessKey, secret, true, true, "02:00", null, 30, 12);

    private static async Task<BackupItem> FinishedAsync(Person admin, Guid id)
    {
        for (var i = 0; i < 120; i++)
        {
            var overview = (await admin.Client.GetFromJsonAsync<BackupsOverview>(ApiEndpoints.Backups.List, Json.Options, Ct))!;
            var item = overview.Backups.Single(b => b.Id == id);
            if (item.Status != BackupStatus.Running)
                return item;
            await Task.Delay(250, Ct);
        }
        throw new TimeoutException("The backup did not finish in 30 s.");
    }

    private static async Task<RestoreItem> RestoredAsync(Person admin, Guid id)
    {
        for (var i = 0; i < 240; i++)
        {
            var overview = (await admin.Client.GetFromJsonAsync<BackupsOverview>(ApiEndpoints.Backups.List, Json.Options, Ct))!;
            var item = overview.Restores.Single(r => r.Id == id);
            if (item.Status != BackupStatus.Running)
                return item;
            await Task.Delay(250, Ct);
        }
        throw new TimeoutException("The restore did not finish in 60 s.");
    }

    private static async Task<Guid> AcceptedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<Guid>(Json.Options, Ct);
    }

    [Fact]
    public async Task A_backup_goes_to_s3_and_a_space_comes_back_from_it()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var member = await PersonAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await member.Client.GetAsync(ApiEndpoints.Backups.List, Ct)).StatusCode);

        // settings: the secret is stored, never shown; the test creates the bucket
        var saved = await admin.Client.PutAsJsonAsync(ApiEndpoints.Backups.Settings, Settings(), Json.Options, Ct);
        var view = (await saved.Content.ReadFromJsonAsync<BackupSettingsView>(Json.Options, Ct))!;
        Assert.True(view.Configured);
        Assert.NotNull(view.SecretSavedAt);
        Assert.DoesNotContain(RustFsFixture.SecretKey, await saved.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        var checks = (
            await (await admin.Client.PostAsync(ApiEndpoints.Backups.Test, null, Ct)).Content.ReadFromJsonAsync<List<StorageCheck>>(
                Json.Options,
                Ct
            )
        )!;
        Assert.Equal(4, checks.Count);
        Assert.All(checks, c => Assert.True(c.Ok, $"{c.Step}: {c.Detail}"));

        // a space with two pages and one member, backed up
        var key = "BK" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Backed up", "Before", SpaceVisibility.Members),
            Json.Options,
            Ct
        );
        await admin.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.MemberOf(key, member.Id),
            new SetSpaceMember.Request(SpaceRole.Editor),
            Json.Options,
            Ct
        );
        var runbook = await PageAsync(admin, key, "ops/runbook.md", "# Runbook\n\nStep 1\n");
        var notes = await PageAsync(admin, key, "notes.md", "# Notes\n");

        var backupId = await AcceptedAsync(await admin.Client.PostAsync(ApiEndpoints.Backups.List, null, Ct));
        var backup = await FinishedAsync(admin, backupId);
        Assert.True(backup.Status == BackupStatus.Succeeded, backup.Error);
        Assert.Equal((BackupTrigger.Manual, admin.Login), (backup.Trigger, backup.StartedBy));
        Assert.True(backup.Pages >= 2 && backup.Size > 0);

        // the archive opens with plain tar: data.json, the pages as Markdown, manifest.json last
        var download = await admin.Client.GetAsync(ApiEndpoints.Backups.DownloadOf(backupId), Ct);
        Assert.Equal("application/gzip", download.Content.Headers.ContentType?.MediaType);
        var files = await TarFilesAsync(await download.Content.ReadAsStreamAsync(Ct));
        Assert.Equal("data.json", files.Keys.First());
        Assert.Equal("manifest.json", files.Keys.Last());
        Assert.Equal("# Runbook\n\nStep 1\n", files[$"spaces/{key.ToLowerInvariant()}/ops/runbook.md"]);
        Assert.DoesNotContain("PasswordHash", files["data.json"], StringComparison.OrdinalIgnoreCase);

        // after the backup: a page changed, one deleted, one added, the member removed, the space renamed
        Assert.True(
            (
                await admin.Client.PutAsJsonAsync(
                    ApiEndpoints.Pages.Of(runbook),
                    new SavePage.Request(1, "# Runbook\n\nBroken\n", "Oops"),
                    Ct
                )
            ).IsSuccessStatusCode
        );
        Assert.True((await admin.Client.DeleteAsync(ApiEndpoints.Pages.Of(notes), Ct)).IsSuccessStatusCode);
        var extra = await PageAsync(admin, key, "later.md", "# Later\n");
        await admin.Client.DeleteAsync(ApiEndpoints.Spaces.MemberOf(key, member.Id), Ct);
        await admin.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.Of(key),
            new UpdateSpace.Request("Renamed", null, SpaceVisibility.Everyone),
            Json.Options,
            Ct
        );

        // the confirmation is the key typed again
        var refused = await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Backups.RestoreOf(backupId),
            new StartRestore.Request(key, "yes"),
            Json.Options,
            Ct
        );
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("restore.confirmation", await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        var runId = await AcceptedAsync(
            await admin.Client.PostAsJsonAsync(
                ApiEndpoints.Backups.RestoreOf(backupId),
                new StartRestore.Request(key, key),
                Json.Options,
                Ct
            )
        );
        var run = await RestoredAsync(admin, runId);
        Assert.True(run.Status == BackupStatus.Succeeded, run.Error);

        var page = (await admin.Client.GetFromJsonAsync<PageDetail>(ApiEndpoints.Pages.Of(runbook), Json.Options, Ct))!;
        Assert.True(page.Version == 3, run.Summary); // a new version, the history stays
        Assert.Equal("# Runbook\n\nStep 1\n", page.Content);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync(ApiEndpoints.Spaces.PageOf(key, "notes.md"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.GetAsync(ApiEndpoints.Pages.Of(extra), Ct)).StatusCode);
        var space = (await admin.Client.GetFromJsonAsync<SpaceDetail>(ApiEndpoints.Spaces.Of(key), Json.Options, Ct))!;
        Assert.Equal(("Backed up", SpaceVisibility.Members), (space.Space.Name, space.Space.Visibility));
        Assert.Contains(space.Members, m => m.UserId == member.Id && m.Role == SpaceRole.Editor);

        // a safety backup first, and both in the audit log
        var overview = (await admin.Client.GetFromJsonAsync<BackupsOverview>(ApiEndpoints.Backups.List, Json.Options, Ct))!;
        var safety = overview.Backups.Single(b => b.Trigger == BackupTrigger.BeforeRestore && b.StartedAt >= backup.StartedAt);
        Assert.Equal(BackupStatus.Succeeded, safety.Status);
        var audit = (
            await admin.Client.GetFromJsonAsync<AuditPage>($"{ApiEndpoints.Audit.List}?group=Backups&userId={admin.Id}", Json.Options, Ct)
        )!.Items;
        Assert.Contains(audit, a =>
            a.Kind == AuditKind.Backup && a.Result == AuditResult.Success && a.Details!.StartsWith("Manual", StringComparison.Ordinal)
        );
        Assert.Contains(audit, a =>
            a.Kind == AuditKind.Restore && a.Target == $"space {key}" && a.Details!.Contains("restored", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task A_wrong_secret_fails_the_test_and_the_backup_with_a_reason()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        Assert.True(
            (
                await admin.Client.PutAsJsonAsync(
                    ApiEndpoints.Backups.Settings,
                    Settings("not-the-secret", "other-bucket"),
                    Json.Options,
                    Ct
                )
            ).IsSuccessStatusCode
        );

        var checks = (
            await (await admin.Client.PostAsync(ApiEndpoints.Backups.Test, null, Ct)).Content.ReadFromJsonAsync<List<StorageCheck>>(
                Json.Options,
                Ct
            )
        )!;
        var failed = Assert.Single(checks);
        Assert.False(failed.Ok);

        var backup = await FinishedAsync(admin, await AcceptedAsync(await admin.Client.PostAsync(ApiEndpoints.Backups.List, null, Ct)));
        Assert.Equal(BackupStatus.Failed, backup.Status);
        Assert.False(string.IsNullOrWhiteSpace(backup.Error));
        var audit = (
            await admin.Client.GetFromJsonAsync<AuditPage>($"{ApiEndpoints.Audit.List}?kind=Backup&result=Refused", Json.Options, Ct)
        )!.Items;
        Assert.Contains(audit, a => a.Details!.Contains("failed", StringComparison.Ordinal));

        // an empty secret keeps the saved one
        var kept = await admin.Client.PutAsJsonAsync(ApiEndpoints.Backups.Settings, Settings(null), Json.Options, Ct);
        Assert.NotNull((await kept.Content.ReadFromJsonAsync<BackupSettingsView>(Json.Options, Ct))!.SecretSavedAt);
    }

    private static async Task<Guid> PageAsync(Person admin, string key, string path, string content)
    {
        var created = await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(key),
            new CreatePage.Request(path, content, "Start"),
            Ct
        );
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<PageDetail>(Json.Options, Ct))!.Id;
    }

    private static async Task<Dictionary<string, string>> TarFilesAsync(Stream archive)
    {
        var files = new Dictionary<string, string>();
        await using var gzip = new GZipStream(archive, CompressionMode.Decompress);
        await using var tar = new TarReader(gzip);
        while (await tar.GetNextEntryAsync(copyData: true, Ct) is { DataStream: { } data } entry)
            files[entry.Name] = await new StreamReader(data, Encoding.UTF8).ReadToEndAsync(Ct);
        return files;
    }
}
