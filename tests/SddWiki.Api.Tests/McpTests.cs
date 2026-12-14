using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Features.Specs;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;

namespace SddWiki.Api.Tests;

/// <summary>Personal access tokens and the MCP server at /mcp: the agent acts with its person's rights, changes say "via MCP".</summary>
[Collection(ApiTestGroup.Name)]
public sealed class McpTests(ApiFactory api)
{
    private const string Password = "agents read the spec first";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Criteria = ["WHEN the courier confirms a delivery, the system SHALL store a photo."];
    private static readonly string[] CoversR1 = ["R1"];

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

    /// <summary>A Members space with an Editor and a Reader.</summary>
    private async Task<(string Key, Person Editor, Person Reader)> SpaceAsync()
    {
        var key = "M" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var admin = await PersonAsync(GlobalRole.Admin);
        var (editor, reader) = (await PersonAsync(), await PersonAsync());
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Agents", null, SpaceVisibility.Members),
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

    private static async Task<AccessTokens.Created> TokenAsync(Person person, string name = "Claude Code")
    {
        var response = await person.Client.PostAsJsonAsync(
            ApiEndpoints.Account.Tokens,
            new AccessTokens.CreateRequest(name, 30),
            Json.Options,
            Ct
        );
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<AccessTokens.Created>(Json.Options, Ct))!;
    }

    private async Task<McpClient> AgentAsync(string token)
    {
        var http = api.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, ApiEndpoints.Mcp),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" },
            },
            http
        );
        return await McpClient.CreateAsync(transport, cancellationToken: Ct);
    }

    private static async Task<CallToolResult> CallAsync(McpClient agent, string tool, Dictionary<string, object?> arguments) =>
        await agent.CallToolAsync(tool, arguments, cancellationToken: Ct);

    private static T Answer<T>(CallToolResult result)
    {
        var text = Text(result);
        Assert.False(result.IsError is true, text);
        return JsonSerializer.Deserialize<T>(text, Json.Options)!;
    }

    private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));

    [Fact]
    public async Task A_token_is_shown_once_listed_by_its_hint_and_revoked_at_once()
    {
        var person = await PersonAsync();
        var created = await TokenAsync(person, "Laptop");
        Assert.StartsWith(PersonalAccessToken.Prefix, created.Token);
        Assert.StartsWith(created.Item.Hint, created.Token);

        var list = await person.Client.GetFromJsonAsync<List<AccessTokens.Item>>(ApiEndpoints.Account.Tokens, Json.Options, Ct);
        var item = Assert.Single(list!);
        Assert.Equal(("Laptop", true), (item.Name, item.Active));

        await using (var agent = await AgentAsync(created.Token))
            Assert.Contains((await agent.ListToolsAsync(cancellationToken: Ct)), t => t.Name == "get_spec");

        Assert.Equal(HttpStatusCode.NoContent, (await person.Client.DeleteAsync(ApiEndpoints.Account.TokenOf(item.Id), Ct)).StatusCode);
        await Assert.ThrowsAnyAsync<Exception>(async () => await AgentAsync(created.Token));
    }

    [Fact]
    public async Task The_mcp_endpoint_needs_a_token_and_a_token_does_not_open_the_rest_api()
    {
        var anonymous = api.CreateClient();
        var noToken = await anonymous.PostAsJsonAsync(
            ApiEndpoints.Mcp,
            new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "ping",
            },
            Ct
        );
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);

        var person = await PersonAsync();
        var token = (await TokenAsync(person)).Token;
        var withToken = api.CreateClient();
        withToken.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        // the REST API (and so creating more tokens) stays behind the session cookie
        Assert.Equal(HttpStatusCode.Unauthorized, (await withToken.GetAsync(ApiEndpoints.Account.Tokens, Ct)).StatusCode);
    }

    [Fact]
    public async Task The_agent_writes_a_spec_with_its_persons_rights_and_the_history_says_via_mcp()
    {
        var (key, editor, reader) = await SpaceAsync();
        await using var agent = await AgentAsync((await TokenAsync(editor)).Token);

        var tools = (await agent.ListToolsAsync(cancellationToken: Ct)).Select(t => t.Name).ToList();
        Assert.Contains("add_requirement", tools);
        Assert.DoesNotContain(tools, t => t.Contains("phase") || t.Contains("approv") || t == "delete_spec");

        var created = Answer<SpecSaved>(
            await CallAsync(
                agent,
                "create_spec",
                new()
                {
                    ["space"] = key,
                    ["title"] = "Courier route",
                    ["summary"] = null,
                }
            )
        );
        Assert.Equal("SPEC-01", created.Key);
        var added = Answer<SpecSaved>(
            await CallAsync(
                agent,
                "add_requirement",
                new()
                {
                    ["space"] = key,
                    ["spec"] = created.Key,
                    ["revision"] = created.Revision,
                    ["title"] = "Proof of delivery",
                    ["story"] = "As a courier, I want to confirm a delivery, so that the customer knows.",
                    ["criteria"] = Criteria,
                }
            )
        );
        Assert.Equal("R1", added.Code);
        var task = Answer<SpecSaved>(
            await CallAsync(
                agent,
                "add_task",
                new()
                {
                    ["space"] = key,
                    ["spec"] = created.Key,
                    ["revision"] = added.Revision,
                    ["title"] = "Photo upload",
                    ["covers"] = CoversR1,
                    ["assignee"] = editor.Login,
                    ["estimateHours"] = 8,
                }
            )
        );
        Assert.Equal("T1", task.Code);

        // an old revision: refused with the code the agent reacts to
        var stale = await CallAsync(
            agent,
            "save_design",
            new()
            {
                ["space"] = key,
                ["spec"] = created.Key,
                ["revision"] = created.Revision,
                ["body"] = "## Architecture",
                ["note"] = null,
            }
        );
        Assert.True(stale.IsError);
        Assert.Contains("spec.stale", Text(stale));

        var detail = Answer<SpecDetail>(await CallAsync(agent, "get_spec", new() { ["space"] = key, ["spec"] = created.Key }));
        Assert.Equal(("T1", editor.Login), (detail.Tasks[0].Code, detail.Tasks[0].Assignee!.Login));
        Assert.All(detail.Changes, c => Assert.Equal(ChangeSource.Mcp, c.Source));

        // the same rights as on the screen: a Reader's agent reads but does not write
        await using var readerAgent = await AgentAsync((await TokenAsync(reader)).Token);
        Assert.Contains(
            "Proof of delivery",
            Text(await CallAsync(readerAgent, "export_spec", new() { ["space"] = key, ["spec"] = created.Key }))
        );
        var denied = await CallAsync(
            readerAgent,
            "create_spec",
            new()
            {
                ["space"] = key,
                ["title"] = "Not mine",
                ["summary"] = null,
            }
        );
        Assert.True(denied.IsError);
    }
}
