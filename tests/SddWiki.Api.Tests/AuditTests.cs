using System.Net;
using System.Text;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

/// <summary>The audit log: written with the change it records, refused sign-ins included, read only by an admin.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class AuditTests(ApiFactory api)
{
    private const string Password = "who did what and when";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id, string Login);

    private async Task<Person> PersonAsync(GlobalRole role = GlobalRole.Member)
    {
        var login = await api.CreateUserAsync(Password, role: role);
        var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(client, login, Password)).StatusCode);
        return new Person(client, (await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id, login);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string login, string password) =>
        client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, password, false), Ct);

    private static async Task<List<AuditItem>> LogAsync(Person admin, string query) =>
        (await admin.Client.GetFromJsonAsync<AuditPage>($"{ApiEndpoints.Audit.List}?{query}", Json.Options, Ct))!.Items;

    [Fact]
    public async Task Sign_ins_are_recorded_with_refusals_and_only_an_admin_reads_the_log()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var member = await PersonAsync();
        var stranger = "nobody-" + Guid.NewGuid().ToString("N")[..8];

        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(api.CreateClient(), stranger, "guess")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(api.CreateClient(), member.Login, "not the password")).StatusCode);

        var unknown = Assert.Single(await LogAsync(admin, $"search={stranger}"));
        Assert.Equal((AuditKind.SignInFailed, AuditResult.Refused, null), (unknown.Kind, unknown.Result, unknown.UserId));
        Assert.Equal(stranger, unknown.Login);
        Assert.Equal("unknown login", unknown.Details);

        var own = await LogAsync(admin, $"userId={member.Id}&group=Security");
        Assert.Contains(own, a => a is { Kind: AuditKind.SignIn, Result: AuditResult.Success });
        var wrong = Assert.Single(own, a => a.Kind == AuditKind.SignInFailed);
        Assert.Equal(("wrong password", member.Login), (wrong.Details, wrong.UserLogin));
        Assert.Empty(await LogAsync(admin, $"userId={member.Id}&group=Backups"));

        Assert.Equal(HttpStatusCode.Forbidden, (await member.Client.GetAsync(ApiEndpoints.Audit.List, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.Client.GetAsync(ApiEndpoints.Audit.Export, Ct)).StatusCode);
    }

    [Fact]
    public async Task Content_changes_and_downloads_are_recorded_but_a_refused_save_leaves_nothing()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var editor = await PersonAsync();
        var key = "AU" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        Assert.Equal(
            HttpStatusCode.Created,
            (
                await admin.Client.PostAsJsonAsync(
                    ApiEndpoints.Spaces.Create,
                    new CreateSpace.Request(key, "Audit trail", null, SpaceVisibility.Members),
                    Json.Options,
                    Ct
                )
            ).StatusCode
        );
        await admin.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.MemberOf(key, editor.Id),
            new SetSpaceMember.Request(SpaceRole.Editor),
            Json.Options,
            Ct
        );

        var created = await editor.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(key),
            new CreatePage.Request("runbook.md", "# Runbook\n", "First draft"),
            Ct
        );
        var page = (await created.Content.ReadFromJsonAsync<PageDetail>(Json.Options, Ct))!;
        var saved = await editor.Client.PutAsJsonAsync(
            ApiEndpoints.Pages.Of(page.Id),
            new SavePage.Request(1, "# Runbook\n\nStep 1\n", "Add a step"),
            Ct
        );
        Assert.True(saved.IsSuccessStatusCode);
        var stale = await editor.Client.PutAsJsonAsync(
            ApiEndpoints.Pages.Of(page.Id),
            new SavePage.Request(1, "# Other\n", "Late edit"),
            Ct
        );
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.True((await editor.Client.GetAsync(ApiEndpoints.Pages.DownloadOf(page.Id), Ct)).IsSuccessStatusCode);

        var space = key.ToLowerInvariant();
        var content = await LogAsync(admin, $"group=Content&search={space}");
        Assert.Contains(content, a => a.Kind == AuditKind.Space && a.Target == $"space {key}" && a.UserId == admin.Id);
        Assert.Contains(content, a => a.Kind == AuditKind.Edit && a.Target == $"{space}/runbook.md" && a.Details == "created v1");
        var edit = Assert.Single(content, a => a.Kind == AuditKind.Edit && a.Details!.StartsWith("v1 → v2"));
        Assert.Equal((editor.Id, editor.Login, AuditVia.Web), (edit.UserId, edit.UserLogin, edit.Via));
        Assert.DoesNotContain(content, a => a.Details?.Contains("Late edit") == true);
        Assert.Contains(content, a => a.Kind == AuditKind.Download && a.Target == $"{space}/runbook.md");

        var access = Assert.Single(await LogAsync(admin, $"kind=Permission&search={key}"));
        Assert.Equal($"space {key}: user {editor.Login}", access.Target);
        Assert.Equal("added as Editor", access.Details);
    }

    [Fact]
    public async Task The_export_is_csv_safe_for_a_spreadsheet_and_is_itself_recorded()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var mark = Guid.NewGuid().ToString("N")[..8];
        var formula = $"=HYPERLINK(\"x\",\"{mark}\")";
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(api.CreateClient(), formula, "guess")).StatusCode);

        var response = await admin.Client.GetAsync($"{ApiEndpoints.Audit.Export}?search={mark}", Ct);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("at,user,name,typed login,kind,target,result,details,address,via", lines[0]);
        var row = Assert.Single(lines[1..]);
        // the login is kept as the sign-in page normalizes it (lower case)
        Assert.Contains($"\"'=hyperlink(\"\"x\"\",\"\"{mark}\"\")\"", row);
        Assert.Contains(",SignInFailed,password sign-in,Refused,unknown login,", row);

        var exported = await LogAsync(admin, $"userId={admin.Id}&kind=Download");
        Assert.Contains(exported, a => a.Target == "audit log" && a.Details == "1 entries as .csv");
    }
}
