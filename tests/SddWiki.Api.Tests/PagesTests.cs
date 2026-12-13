using System.Net;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class PagesTests(ApiFactory api)
{
    private const string Password = "orders for green basket";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id);

    private sealed record Team(string Key, Person Admin, Person Editor, Person Reader, Person Outsider);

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

    /// <summary>A Members space with an Admin (who is an instance Member), an Editor, a Reader and someone outside it.</summary>
    private async Task<Team> TeamAsync(string? key = null)
    {
        key ??= "P" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var instanceAdmin = await PersonAsync(GlobalRole.Admin);
        var (admin, editor, reader, outsider) = (await PersonAsync(), await PersonAsync(), await PersonAsync(), await PersonAsync());
        Assert.Equal(
            HttpStatusCode.Created,
            (
                await instanceAdmin.Client.PostAsJsonAsync(
                    ApiEndpoints.Spaces.Create,
                    new CreateSpace.Request(key, "Orders mobile", null, SpaceVisibility.Members),
                    Json.Options,
                    Ct
                )
            ).StatusCode
        );
        foreach (var (person, role) in new[] { (admin, SpaceRole.Admin), (editor, SpaceRole.Editor), (reader, SpaceRole.Reader) })
            await instanceAdmin.Client.PutAsJsonAsync(
                ApiEndpoints.Spaces.MemberOf(key, person.Id),
                new SetSpaceMember.Request(role),
                Json.Options,
                Ct
            );
        return new Team(key, admin, editor, reader, outsider);
    }

    private static async Task<PageDetail> CreateAsync(Person by, string key, string path, string content)
    {
        var response = await by.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(key),
            new CreatePage.Request(path, content, "First draft"),
            Ct
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var page = (await response.Content.ReadFromJsonAsync<PageDetail>(Json.Options, Ct))!;
        Assert.Equal(ApiEndpoints.Pages.Of(page.Id), response.Headers.Location?.OriginalString);
        return page;
    }

    private static Task<HttpResponseMessage> SaveAsync(Person by, Guid pageId, int baseVersion, string content, string note = "Edited") =>
        by.Client.PutAsJsonAsync(ApiEndpoints.Pages.Of(pageId), new SavePage.Request(baseVersion, content, note), Ct);

    private static async Task<string> ProblemCodeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Problems[0].Code;
    }

    [Fact]
    public async Task Editors_write_readers_read_and_outsiders_find_nothing()
    {
        var team = await TeamAsync();
        var page = await CreateAsync(team.Editor, team.Key, "notes/2026-12-10-sync.md", "# Sync with the client\n\nR6 moves to SPEC-08.");

        var byPath = await team.Reader.Client.GetFromJsonAsync<PageDetail>(
            ApiEndpoints.Spaces.PageOf(team.Key, "NOTES/2026-12-10-sync.md"),
            Json.Options,
            Ct
        );
        var readerWrites = await SaveAsync(team.Reader, page.Id, 1, "mine");
        var outsiderById = await team.Outsider.Client.GetAsync(ApiEndpoints.Pages.Of(page.Id), Ct);
        var outsiderByPath = await team.Outsider.Client.GetAsync(ApiEndpoints.Spaces.PageOf(team.Key, page.Path), Ct);
        var noNote = await team.Editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(team.Key),
            new CreatePage.Request("a.md", "x", ""),
            Ct
        );
        var badPath = await team.Editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(team.Key),
            new CreatePage.Request("a.txt", "x", "n"),
            Ct
        );
        var taken = await team.Editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(team.Key),
            new CreatePage.Request("Notes/2026-12-10-SYNC.md", "x", "n"),
            Ct
        );

        Assert.Equal((page.Id, "Sync with the client", 1, SpaceRole.Reader), (byPath!.Id, byPath.Title, byPath.Version, byPath.MyRole));
        Assert.Equal("space.role_required", await ProblemCodeAsync(readerWrites, HttpStatusCode.Forbidden));
        Assert.Equal("page.not_found", await ProblemCodeAsync(outsiderById, HttpStatusCode.NotFound));
        Assert.Equal("space.not_found", await ProblemCodeAsync(outsiderByPath, HttpStatusCode.NotFound));
        Assert.Equal("page.note_required", await ProblemCodeAsync(noNote, HttpStatusCode.BadRequest));
        Assert.Equal("page.path_not_md", await ProblemCodeAsync(badPath, HttpStatusCode.BadRequest));
        Assert.Equal("page.path_taken", await ProblemCodeAsync(taken, HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_save_on_an_old_version_is_refused_and_history_diff_and_restore_work()
    {
        var team = await TeamAsync();
        var page = await CreateAsync(team.Editor, team.Key, "specs/SPEC-07/requirements.md", "# Requirements\n\nR1\nR2\nR3");

        var first = await SaveAsync(team.Editor, page.Id, 1, "# Requirements\n\nR1\nR2\nR3: in order, once");
        var stale = await SaveAsync(team.Admin, page.Id, 1, "# Requirements\n\nR1 only");
        var same = await SaveAsync(team.Admin, page.Id, 2, "# Requirements\r\n\r\nR1\r\nR2\r\nR3: in order, once");

        Assert.Equal(new SavePage.Response(2, true), await first.Content.ReadFromJsonAsync<SavePage.Response>(Ct));
        Assert.Equal("page.version_conflict", await ProblemCodeAsync(stale, HttpStatusCode.Conflict));
        Assert.Equal(new SavePage.Response(2, false), await same.Content.ReadFromJsonAsync<SavePage.Response>(Ct));

        var history = await team.Reader.Client.GetFromJsonAsync<List<VersionItem>>(
            ApiEndpoints.Pages.VersionsOf(page.Id),
            Json.Options,
            Ct
        );
        var diff = await team.Reader.Client.GetFromJsonAsync<DiffResponse>(ApiEndpoints.Pages.DiffOf(page.Id, 1, 2), Json.Options, Ct);
        var restore = await team.Editor.Client.PostAsync(ApiEndpoints.Pages.RestoreOf(page.Id, 1), null, Ct);
        var current = await team.Reader.Client.GetFromJsonAsync<PageDetail>(ApiEndpoints.Pages.Of(page.Id), Json.Options, Ct);
        var v1 = await team.Reader.Client.GetFromJsonAsync<VersionDetail>(ApiEndpoints.Pages.VersionOf(page.Id, 1), Json.Options, Ct);

        Assert.Equal([2, 1], history!.Select(v => v.Number));
        Assert.Equal(
            [(DiffKind.Removed, "R3"), (DiffKind.Added, "R3: in order, once")],
            diff!.Lines.Where(l => l.Kind != DiffKind.Same).Select(l => (l.Kind, l.Text))
        );
        Assert.Equal(new SavePage.Response(3, true), await restore.Content.ReadFromJsonAsync<SavePage.Response>(Ct));
        Assert.Equal((3, v1!.Content), (current!.Version, current.Content));
        Assert.Equal(HttpStatusCode.NotFound, (await team.Reader.Client.GetAsync(ApiEndpoints.Pages.VersionOf(page.Id, 9), Ct)).StatusCode);
    }

    [Fact]
    public async Task Two_saves_of_the_same_version_at_once_give_one_version_and_one_conflict()
    {
        var team = await TeamAsync();
        var page = await CreateAsync(team.Editor, team.Key, "notes/race.md", "# Race");

        var responses = await Task.WhenAll(
            Enumerable.Range(1, 4).Select(i => SaveAsync(i % 2 == 0 ? team.Editor : team.Admin, page.Id, 1, $"# Race {i}"))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var history = await team.Reader.Client.GetFromJsonAsync<List<VersionItem>>(
            ApiEndpoints.Pages.VersionsOf(page.Id),
            Json.Options,
            Ct
        );
        Assert.Equal([2, 1], history!.Select(v => v.Number));
    }

    [Fact]
    public async Task Linked_from_hides_hidden_spaces_and_a_move_leaves_a_broken_link()
    {
        var handbook = await TeamAsync();
        var orders = await TeamAsync();
        var probes = await CreateAsync(handbook.Editor, handbook.Key, "kubernetes/probes.md", "# Probes");
        await handbook.Editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(handbook.Key),
            new CreatePage.Request("index.md", "# Handbook\n\nSee [probes](kubernetes/probes.md).", "Index"),
            Ct
        );
        await CreateAsync(
            orders.Editor,
            orders.Key,
            "specs/SPEC-07/design.md",
            $"# Design\n\n[Probes](/{handbook.Key.ToLowerInvariant()}/kubernetes/probes.md)"
        );

        var forHandbookReader = await handbook.Reader.Client.GetFromJsonAsync<PageDetail>(
            ApiEndpoints.Pages.Of(probes.Id),
            Json.Options,
            Ct
        );
        Assert.Equal(["Handbook"], forHandbookReader!.LinkedFrom.Select(l => l.Title));

        var moved = await handbook.Editor.Client.PostAsJsonAsync(
            ApiEndpoints.Pages.MoveOf(probes.Id),
            new MovePage.Request("kubernetes/health-probes.md"),
            Ct
        );
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        var index = await handbook.Reader.Client.GetFromJsonAsync<PageDetail>(
            ApiEndpoints.Spaces.PageOf(handbook.Key, "index.md"),
            Json.Options,
            Ct
        );
        var afterMove = await handbook.Reader.Client.GetFromJsonAsync<PageDetail>(ApiEndpoints.Pages.Of(probes.Id), Json.Options, Ct);

        Assert.Equal("kubernetes/probes.md", Assert.Single(index!.BrokenLinks).Path);
        Assert.Equal(("kubernetes/health-probes.md", 1), (afterMove!.Path, afterMove.Version));
    }

    [Fact]
    public async Task Folders_appear_in_the_tree_and_only_space_admins_delete_them()
    {
        var team = await TeamAsync();
        Assert.Equal(
            HttpStatusCode.Created,
            (
                await team.Editor.Client.PostAsJsonAsync(
                    ApiEndpoints.Spaces.FoldersOf(team.Key),
                    new Folders.Request("specs/SPEC-09-returns"),
                    Ct
                )
            ).StatusCode
        );
        var tree = await team.Reader.Client.GetFromJsonAsync<List<TreeNode>>(ApiEndpoints.Spaces.TreeOf(team.Key), Json.Options, Ct);
        Assert.Equal(["specs", "specs/SPEC-09-returns"], tree!.Select(n => n.Path));

        await CreateAsync(team.Editor, team.Key, "specs/SPEC-09-returns/requirements.md", "# Returns");
        var again = await team.Editor.Client.PostAsJsonAsync(ApiEndpoints.Spaces.FoldersOf(team.Key), new Folders.Request("specs"), Ct);
        var byEditor = await team.Editor.Client.DeleteAsync(ApiEndpoints.Spaces.FolderOf(team.Key, "specs"), Ct);
        var byAdmin = await team.Admin.Client.DeleteAsync(ApiEndpoints.Spaces.FolderOf(team.Key, "specs"), Ct);
        var empty = await team.Reader.Client.GetFromJsonAsync<List<TreeNode>>(ApiEndpoints.Spaces.TreeOf(team.Key), Json.Options, Ct);

        Assert.Equal("folder.exists", await ProblemCodeAsync(again, HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.Forbidden, byEditor.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, byAdmin.StatusCode);
        Assert.Empty(empty!);
    }

    [Fact]
    public async Task Archived_spaces_are_read_only_and_only_empty_spaces_can_be_deleted()
    {
        var team = await TeamAsync();
        var instanceAdmin = await PersonAsync(GlobalRole.Admin);
        var page = await CreateAsync(team.Editor, team.Key, "a.md", "# A");

        var notEmpty = await instanceAdmin.Client.DeleteAsync(ApiEndpoints.Spaces.Of(team.Key), Ct);
        await team.Admin.Client.PostAsync(ApiEndpoints.Spaces.ActionOf(team.Key, "archive"), null, Ct);
        var archivedSave = await SaveAsync(team.Editor, page.Id, 1, "# B");
        await team.Admin.Client.PostAsync(ApiEndpoints.Spaces.ActionOf(team.Key, "restore"), null, Ct);
        var deletePage = await team.Admin.Client.DeleteAsync(ApiEndpoints.Pages.Of(page.Id), Ct);
        var deleteSpace = await instanceAdmin.Client.DeleteAsync(ApiEndpoints.Spaces.Of(team.Key), Ct);

        Assert.Equal("space.not_empty", await ProblemCodeAsync(notEmpty, HttpStatusCode.Conflict));
        Assert.Equal("space.archived", await ProblemCodeAsync(archivedSave, HttpStatusCode.Forbidden));
        Assert.Equal(HttpStatusCode.NoContent, deletePage.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleteSpace.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await instanceAdmin.Client.GetAsync(ApiEndpoints.Spaces.Of(team.Key), Ct)).StatusCode);
    }
}
