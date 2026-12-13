using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class UploadsTests(ApiFactory api)
{
    private const string Password = "orders for green basket";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id);

    private async Task<Person> PersonAsync(GlobalRole role = GlobalRole.Member)
    {
        var login = await api.CreateUserAsync(Password, role: role);
        var client = api.CreateClient();
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct)).StatusCode
        );
        return new Person(client, (await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id);
    }

    /// <summary>A Members space where the first person is Editor and the second Reader.</summary>
    private async Task<(string Key, Person Editor, Person Reader)> SpaceAsync()
    {
        var key = "U" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var admin = await PersonAsync(GlobalRole.Admin);
        var (editor, reader) = (await PersonAsync(), await PersonAsync());
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Orders", null, SpaceVisibility.Members),
            Json.Options,
            Ct
        );
        await admin.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.MemberOf(key, editor.Id),
            new SetSpaceMember.Request(SpaceRole.Editor),
            Json.Options,
            Ct
        );
        await admin.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.MemberOf(key, reader.Id),
            new SetSpaceMember.Request(SpaceRole.Reader),
            Json.Options,
            Ct
        );
        return (key, editor, reader);
    }

    private static MultipartFormDataContent Form(string folder, string? choices, params (string Path, byte[] Bytes)[] files)
    {
        var form = new MultipartFormDataContent { { new StringContent(folder), "folder" } };
        if (choices is not null)
            form.Add(new StringContent(choices), "choices");
        foreach (var (path, bytes) in files)
        {
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("text/markdown");
            form.Add(content, "files", path);
        }
        return form;
    }

    private static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);

    private static async Task<PageDetail> CreateAsync(Person by, string key, string path, string content)
    {
        var response = await by.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(key),
            new CreatePage.Request(path, content, "First"),
            Ct
        );
        return (await response.Content.ReadFromJsonAsync<PageDetail>(Json.Options, Ct))!;
    }

    [Fact]
    public async Task The_plan_says_what_will_happen_and_the_upload_does_it()
    {
        var (key, editor, reader) = await SpaceAsync();
        var requirements = await CreateAsync(editor, key, "specs/SPEC-07/requirements.md", "# Requirements v1");
        await CreateAsync(editor, key, "specs/SPEC-07/design.md", "# Design v1");

        var plan = await editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.UploadPlanOf(key),
            new Uploads.PlanRequest(
                "specs/SPEC-07",
                [
                    new UploadFile("requirements.md", 20),
                    new UploadFile("design.md", 20),
                    new UploadFile("notes/sync.md", 20),
                    new UploadFile("map.png", 20),
                ],
                new Dictionary<string, UploadDecision> { ["design.md"] = UploadDecision.KeepBoth }
            ),
            Json.Options,
            Ct
        );
        var planned = await plan.Content.ReadFromJsonAsync<List<UploadItem>>(Json.Options, Ct);
        Assert.Equal(
            [UploadDecision.Replace, UploadDecision.KeepBoth, UploadDecision.New, UploadDecision.Rejected],
            planned!.Select(i => i.Decision)
        );

        var upload = await editor.Client.PostAsync(
            ApiEndpoints.Spaces.UploadOf(key),
            Form(
                "specs/SPEC-07",
                """{"design.md":"KeepBoth"}""",
                ("requirements.md", Text("# Requirements v2")),
                ("design.md", Text("# Design from disk")),
                ("notes/sync.md", Text("﻿# Sync")),
                ("map.png", [0x89, 0x50, 0x4E, 0x47])
            ),
            Ct
        );
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var done = (await upload.Content.ReadFromJsonAsync<List<UploadedItem>>(Json.Options, Ct))!;

        Assert.Equal(
            [
                ("specs/SPEC-07/requirements.md", UploadOutcome.Replaced),
                ("specs/SPEC-07/design-2.md", UploadOutcome.Created),
                ("specs/SPEC-07/notes/sync.md", UploadOutcome.Created),
                ("specs/SPEC-07/map.png", UploadOutcome.Rejected),
            ],
            done.Select(i => (i.TargetPath, i.Outcome))
        );
        var history = await reader.Client.GetFromJsonAsync<List<VersionItem>>(
            ApiEndpoints.Pages.VersionsOf(requirements.Id),
            Json.Options,
            Ct
        );
        Assert.Equal((2, VersionOrigin.Upload, "Uploaded requirements.md"), (history![0].Number, history[0].Origin, history[0].Note));
        var sync = await reader.Client.GetFromJsonAsync<PageDetail>(
            ApiEndpoints.Spaces.PageOf(key, "specs/SPEC-07/notes/sync.md"),
            Json.Options,
            Ct
        );
        Assert.Equal("# Sync", sync!.Content);
    }

    [Fact]
    public async Task The_same_text_changes_nothing_binary_files_are_rejected_and_readers_cannot_upload()
    {
        var (key, editor, reader) = await SpaceAsync();
        var page = await CreateAsync(editor, key, "a.md", "# A");

        var upload = await editor.Client.PostAsync(
            ApiEndpoints.Spaces.UploadOf(key),
            Form("", null, ("a.md", Text("# A")), ("b.md", [0xC3, 0x28])),
            Ct
        );
        var byReader = await reader.Client.PostAsync(ApiEndpoints.Spaces.UploadOf(key), Form("", null, ("c.md", Text("# C"))), Ct);
        var outsider = await PersonAsync();
        var byOutsider = await outsider.Client.PostAsync(ApiEndpoints.Spaces.UploadOf(key), Form("", null, ("c.md", Text("# C"))), Ct);

        var done = (await upload.Content.ReadFromJsonAsync<List<UploadedItem>>(Json.Options, Ct))!;
        Assert.Equal([UploadOutcome.Unchanged, UploadOutcome.Rejected], done.Select(i => i.Outcome));
        Assert.Equal((page.Id, 1), (done[0].PageId, done[0].Version));
        Assert.Equal(HttpStatusCode.Forbidden, byReader.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byOutsider.StatusCode);
    }

    [Fact]
    public async Task Pages_download_as_md_and_folders_as_zip_with_their_structure()
    {
        var (key, editor, reader) = await SpaceAsync();
        var design = await CreateAsync(editor, key, "specs/SPEC-07/design.md", "# Design\n\nŻółw ąę");
        await CreateAsync(editor, key, "specs/SPEC-07/notes/sync.md", "# Sync");
        await CreateAsync(editor, key, "readme.md", "# Readme");

        var md = await reader.Client.GetAsync(ApiEndpoints.Pages.DownloadOf(design.Id), Ct);
        var zip = await reader.Client.GetAsync(ApiEndpoints.Spaces.DownloadOf(key, "specs/SPEC-07"), Ct);
        var whole = await reader.Client.GetAsync(ApiEndpoints.Spaces.DownloadOf(key), Ct);
        var outsider = await PersonAsync();
        var hidden = await outsider.Client.GetAsync(ApiEndpoints.Spaces.DownloadOf(key), Ct);

        Assert.Equal("text/markdown", md.Content.Headers.ContentType?.MediaType);
        Assert.Equal("design.md", md.Content.Headers.ContentDisposition?.FileNameStar ?? md.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal("# Design\n\nŻółw ąę", await md.Content.ReadAsStringAsync(Ct));
        Assert.Equal(["design.md", "notes/sync.md"], await EntriesAsync(zip));
        Assert.Equal(["readme.md", "specs/SPEC-07/design.md", "specs/SPEC-07/notes/sync.md"], await EntriesAsync(whole));
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var missing = await reader.Client.GetAsync(ApiEndpoints.Spaces.DownloadOf(key, "nothing-here"), Ct);
        Assert.Equal("folder.not_found", (await missing.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Problems[0].Code);
    }

    private static async Task<List<string>> EntriesAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        await using var stream = await response.Content.ReadAsStreamAsync(Ct);
        await using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        return zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).ToList();
    }
}
