using System.Net;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Mcp;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

/// <summary>Comments on pages: threads and replies, resolve, who may do what, notifications and mentions, MCP.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class PageCommentsTests(ApiFactory api)
{
    private const string Password = "comments for everyone";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id, string Login);

    private async Task<Person> PersonAsync(GlobalRole role = GlobalRole.Member)
    {
        var login = await api.CreateUserAsync(Password, role: role);
        var client = api.CreateClient();
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct)).StatusCode
        );
        return new Person(client, (await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id, login);
    }

    /// <summary>A Members space: an admin, an editor who writes the page, a reader; and an outsider who cannot see it.</summary>
    private async Task<(string Key, Guid Page, Person Admin, Person Editor, Person Reader, Person Outsider)> PageAsync()
    {
        var key = "C" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var admin = await PersonAsync(GlobalRole.Admin);
        var (editor, reader, outsider) = (await PersonAsync(), await PersonAsync(), await PersonAsync());
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Comments", null, SpaceVisibility.Members),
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
        var created = await editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(key),
            new CreatePage.Request("runbook.md", "# Runbook\n", "Start"),
            Ct
        );
        return (key, (await created.Content.ReadFromJsonAsync<PageDetail>(Json.Options, Ct))!.Id, admin, editor, reader, outsider);
    }

    private static async Task<Guid> CommentAsync(Person person, Guid page, string body, Guid? replyTo = null)
    {
        var response = await person.Client.PostAsJsonAsync(
            ApiEndpoints.Pages.CommentsOf(page),
            new AddPageComment.Request(body, replyTo),
            Json.Options,
            Ct
        );
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<Guid>(Json.Options, Ct);
    }

    private static async Task<List<CommentThread>> ThreadsAsync(Person person, Guid page) =>
        (await person.Client.GetFromJsonAsync<List<CommentThread>>(ApiEndpoints.Pages.CommentsOf(page), Json.Options, Ct))!;

    private static async Task<List<NotificationItem>> NoticesAsync(Person person) =>
        (await person.Client.GetFromJsonAsync<NotificationList>(ApiEndpoints.Account.Notifications, Json.Options, Ct))!
            .Items.Where(n => n.Kind == NotificationKind.PageComment)
            .ToList();

    [Fact]
    public async Task A_reader_starts_a_thread_the_author_hears_and_replies_reach_the_thread()
    {
        var (_, page, admin, editor, reader, outsider) = await PageAsync();

        var thread = await CommentAsync(reader, page, "Is step 3 still right?");
        var told = Assert.Single(await NoticesAsync(editor)); // the editor wrote the page
        Assert.Contains("commented on Runbook", told.Title, StringComparison.Ordinal);
        Assert.EndsWith($"/runbook.md#comment-{thread}", told.Link, StringComparison.Ordinal);
        Assert.Empty(await NoticesAsync(reader)); // nobody hears about their own comment

        // a reply goes to the thread; a mention of someone who cannot see the space tells nobody
        await CommentAsync(editor, page, $"No - @{admin.Login} knows, not @{outsider.Login}.", replyTo: thread);
        Assert.Contains(await NoticesAsync(reader), n => n.Title.Contains("replied on Runbook", StringComparison.Ordinal));
        Assert.Contains(await NoticesAsync(admin), n => n.Title.Contains("mentioned you on Runbook", StringComparison.Ordinal));
        Assert.Empty(await NoticesAsync(outsider));

        var threads = await ThreadsAsync(reader, page);
        var only = Assert.Single(threads);
        Assert.Equal(("Is step 3 still right?", reader.Login), (only.Comment.Body, only.Comment.Author.Login));
        Assert.Equal(editor.Login, Assert.Single(only.Replies).Author.Login);
        Assert.True(only.Comment.CanEdit && only.CanReply);
        Assert.False(only.Replies[0].CanEdit || only.Replies[0].CanDelete);

        // the outsider does not learn the page exists
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.Client.GetAsync(ApiEndpoints.Pages.CommentsOf(page), Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await outsider.Client.PostAsJsonAsync(
                    ApiEndpoints.Pages.CommentsOf(page),
                    new AddPageComment.Request("hi", null),
                    Json.Options,
                    Ct
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task Only_the_author_edits_an_admin_may_delete_editors_resolve_and_an_archived_space_is_read_only()
    {
        var (key, page, admin, editor, reader, _) = await PageAsync();
        var thread = await CommentAsync(reader, page, "Typo in the title");
        var reply = await CommentAsync(editor, page, "Where?", replyTo: thread);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await editor.Client.PutAsJsonAsync(
                    ApiEndpoints.Comments.Of(thread),
                    new EditPageComment.Request("Changed"),
                    Json.Options,
                    Ct
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await reader.Client.PutAsJsonAsync(
                    ApiEndpoints.Comments.Of(thread),
                    new EditPageComment.Request("Typo in the heading"),
                    Json.Options,
                    Ct
                )
            ).StatusCode
        );
        // only a thread is resolved, not a reply
        var replyResolve = await reader.Client.PostAsJsonAsync(
            ApiEndpoints.Comments.ResolveOf(reply),
            new ResolvePageComment.Request(true),
            Json.Options,
            Ct
        );
        Assert.Equal(HttpStatusCode.BadRequest, replyResolve.StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await editor.Client.PostAsJsonAsync(
                    ApiEndpoints.Comments.ResolveOf(thread),
                    new ResolvePageComment.Request(true),
                    Json.Options,
                    Ct
                )
            ).StatusCode
        );

        var resolved = Assert.Single(await ThreadsAsync(admin, page));
        Assert.Equal(("Typo in the heading", editor.Login), (resolved.Comment.Body, resolved.ResolvedBy?.Login));
        Assert.NotNull(resolved.Comment.EditedAt);

        // the reader may not delete the editor's reply; an admin deletes the thread, which stays while it has a reply
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync(ApiEndpoints.Comments.Of(reply), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.DeleteAsync(ApiEndpoints.Comments.Of(thread), Ct)).StatusCode);
        var kept = Assert.Single(await ThreadsAsync(admin, page));
        Assert.True(kept.Comment.Deleted);
        Assert.Equal("", kept.Comment.Body);
        // the last reply gone, the deleted thread goes too
        Assert.Equal(HttpStatusCode.NoContent, (await editor.Client.DeleteAsync(ApiEndpoints.Comments.Of(reply), Ct)).StatusCode);
        Assert.Empty(await ThreadsAsync(admin, page));

        var later = await CommentAsync(reader, page, "Still readable when archived");
        Assert.True((await admin.Client.PostAsync($"{ApiEndpoints.Spaces.Of(key)}/archive", null, Ct)).IsSuccessStatusCode);
        Assert.Single(await ThreadsAsync(reader, page));
        var refused = await reader.Client.PostAsJsonAsync(
            ApiEndpoints.Pages.CommentsOf(page),
            new AddPageComment.Request("new", null),
            Json.Options,
            Ct
        );
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Contains("space.archived", await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync(ApiEndpoints.Comments.Of(later), Ct)).StatusCode);
    }

    [Fact]
    public async Task An_agent_reads_the_open_threads_with_the_page()
    {
        var (key, page, _, editor, reader, _) = await PageAsync();
        var open = await CommentAsync(reader, page, "Add the rollback step");
        var done = await CommentAsync(reader, page, "Fix the link");
        await editor.Client.PostAsJsonAsync(ApiEndpoints.Comments.ResolveOf(done), new ResolvePageComment.Request(true), Json.Options, Ct);

        var token = await editor.Client.PostAsJsonAsync(
            ApiEndpoints.Account.Tokens,
            new AccessTokens.CreateRequest("Claude Code", 30),
            Json.Options,
            Ct
        );
        var created = (await token.Content.ReadFromJsonAsync<AccessTokens.Created>(Json.Options, Ct))!;
        var http = api.CreateClient();
        await using var agent = await McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri(http.BaseAddress!, ApiEndpoints.Mcp),
                    TransportMode = HttpTransportMode.StreamableHttp,
                    AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {created.Token}" },
                },
                http
            ),
            cancellationToken: Ct
        );
        var result = await agent.CallToolAsync(
            "read_page",
            new Dictionary<string, object?> { ["space"] = key, ["path"] = "runbook.md" },
            cancellationToken: Ct
        );
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        Assert.False(result.IsError is true, text);
        var answer = JsonSerializer.Deserialize<PageWithComments>(text, Json.Options)!;
        Assert.Equal("runbook.md", answer.Page.Path);
        Assert.Equal(open, Assert.Single(answer.OpenComments).Comment.Id);
    }
}
