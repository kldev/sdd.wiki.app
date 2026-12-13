using System.Net;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Search;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class SearchTests(ApiFactory api)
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

    private static async Task<string> SpaceAsync(Person admin, Person editor, SpaceVisibility visibility)
    {
        var key = "S" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Space " + key, null, visibility),
            Json.Options,
            Ct
        );
        await admin.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.MemberOf(key, editor.Id),
            new SetSpaceMember.Request(SpaceRole.Editor),
            Json.Options,
            Ct
        );
        return key;
    }

    private static async Task<PageDetail> PageAsync(Person editor, string key, string path, string content)
    {
        var response = await editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(key),
            new CreatePage.Request(path, content, "First"),
            Ct
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PageDetail>(Json.Options, Ct))!;
    }

    private static async Task<List<SearchHit>> SearchAsync(Person person, string q, string? space = null, string? tag = null)
    {
        var url = ApiEndpoints.Search.For(q, space) + (tag is null ? "" : $"&tag={tag}");
        return (await person.Client.GetFromJsonAsync<List<SearchHit>>(url, Json.Options, Ct))!;
    }

    [Fact]
    public async Task Every_word_matches_as_a_prefix_and_a_title_hit_ranks_first()
    {
        var word = "quokka" + Guid.NewGuid().ToString("N")[..6]; // unique in the shared database
        var (admin, editor) = (await PersonAsync(GlobalRole.Admin), await PersonAsync());
        var key = await SpaceAsync(admin, editor, SpaceVisibility.Everyone);
        var inText = await PageAsync(editor, key, "notes/a.md", $"# Notes\n\nThe {word} courier route is in the text, far below.");
        var inTitle = await PageAsync(editor, key, "notes/b.md", $"---\ntitle: {word} courier route\ntags: [route]\n---\nBody.");
        await PageAsync(editor, key, "notes/c.md", $"# Other\n\n{word} only, no second word.");

        var hits = await SearchAsync(editor, $"{word[..9]} cour");
        var tagged = await SearchAsync(editor, word, tag: "route");

        Assert.Equal([inTitle.Id, inText.Id], hits.Select(h => h.PageId));
        Assert.Contains(hits[1].Snippet, p => p.Match && p.Text.StartsWith(word, StringComparison.Ordinal));
        Assert.Equal(key, hits[0].SpaceKey);
        Assert.Equal([inTitle.Id], tagged.Select(h => h.PageId));
    }

    [Fact]
    public async Task Hidden_spaces_deleted_pages_and_old_versions_are_not_found()
    {
        var word = "wombat" + Guid.NewGuid().ToString("N")[..6];
        var (admin, editor, outsider) = (await PersonAsync(GlobalRole.Admin), await PersonAsync(), await PersonAsync());
        var open = await SpaceAsync(admin, editor, SpaceVisibility.Everyone);
        var hidden = await SpaceAsync(admin, editor, SpaceVisibility.Members);
        var openPage = await PageAsync(editor, open, "a.md", $"# A\n\n{word} old text");
        var hiddenPage = await PageAsync(editor, hidden, "b.md", $"# B\n\n{word}");
        var gone = await PageAsync(editor, open, "c.md", $"# C\n\n{word}");
        await admin.Client.DeleteAsync(ApiEndpoints.Pages.Of(gone.Id), Ct);
        await editor.Client.PutAsJsonAsync(
            ApiEndpoints.Pages.Of(openPage.Id),
            new SavePage.Request(1, "# A\n\nnew text only", "Rewrite"),
            Ct
        );

        Assert.Empty(await SearchAsync(outsider, word));
        Assert.Equal([hiddenPage.Id], (await SearchAsync(editor, word)).Select(h => h.PageId));
        Assert.Equal([openPage.Id], (await SearchAsync(outsider, "new text", open)).Select(h => h.PageId));
        Assert.Empty(await SearchAsync(editor, word, open));
    }

    [Fact]
    public async Task Too_short_a_query_is_refused()
    {
        var person = await PersonAsync();

        var response = await person.Client.GetAsync(ApiEndpoints.Search.For("a"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("search.query_too_short", (await response.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Problems[0].Code);
    }
}
