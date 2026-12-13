using System.Net;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class SpacesTests(ApiFactory api)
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
        var me = await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct);
        return new Person(client, me!.Id);
    }

    // every test owns its spaces: keys are random, so the shared database never collides
    private static string NewKey() => "T" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

    private static async Task<string> CreateAsync(Person admin, SpaceVisibility visibility = SpaceVisibility.Members, string? key = null)
    {
        key ??= NewKey();
        var response = await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Orders mobile", "Green Basket app", visibility),
            Json.Options,
            Ct
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(ApiEndpoints.Spaces.Of(key), response.Headers.Location?.OriginalString);
        return key;
    }

    private static Task<HttpResponseMessage> SetMemberAsync(Person by, string key, Guid userId, SpaceRole role) =>
        by.Client.PutAsJsonAsync(ApiEndpoints.Spaces.MemberOf(key, userId), new SetSpaceMember.Request(role), Json.Options, Ct);

    private static async Task<string> ProblemCodeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Problems[0].Code;
    }

    private static async Task<List<SpaceItem>> ListAsync(Person person) =>
        (await person.Client.GetFromJsonAsync<List<SpaceItem>>(ApiEndpoints.Spaces.List, Json.Options, Ct))!;

    [Fact]
    public async Task Only_instance_admins_create_spaces_and_keys_are_unique()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var member = await PersonAsync();
        var key = await CreateAsync(admin);

        var byMember = await member.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(NewKey(), "Mine", null, SpaceVisibility.Everyone),
            Json.Options,
            Ct
        );
        var again = await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key.ToLowerInvariant(), "Copy", null, SpaceVisibility.Everyone),
            Json.Options,
            Ct
        );
        var badKey = await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request("x", "", null, null),
            Json.Options,
            Ct
        );

        Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.Equal("space.key_taken", await ProblemCodeAsync(again, HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.BadRequest, badKey.StatusCode);
        var detail = await admin.Client.GetFromJsonAsync<SpaceDetail>(ApiEndpoints.Spaces.Of(key), Json.Options, Ct);
        Assert.Equal(key.ToLowerInvariant(), detail!.Space.Path);
        Assert.Equal((admin.Id, SpaceRole.Admin), (Assert.Single(detail.Members).UserId, detail.Members[0].Role));
    }

    [Fact]
    public async Task A_members_space_does_not_exist_for_people_outside_it()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var outsider = await PersonAsync();
        var hidden = await CreateAsync(admin);
        var open = await CreateAsync(admin, SpaceVisibility.Everyone);

        var spaces = await ListAsync(outsider);
        var get = await outsider.Client.GetAsync(ApiEndpoints.Spaces.Of(hidden), Ct);
        var update = await outsider.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.Of(hidden),
            new UpdateSpace.Request("Mine now", null, SpaceVisibility.Everyone),
            Json.Options,
            Ct
        );

        Assert.DoesNotContain(spaces, s => s.Key == hidden);
        Assert.Equal(SpaceRole.Reader, Assert.Single(spaces, s => s.Key == open).MyRole);
        Assert.Equal("space.not_found", await ProblemCodeAsync(get, HttpStatusCode.NotFound));
        Assert.Equal("space.not_found", await ProblemCodeAsync(update, HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task The_space_admin_manages_members_and_roles_but_never_drops_the_last_admin()
    {
        var instanceAdmin = await PersonAsync(GlobalRole.Admin);
        var priya = await PersonAsync();
        var dan = await PersonAsync();
        var key = await CreateAsync(instanceAdmin);

        Assert.Equal(HttpStatusCode.NoContent, (await SetMemberAsync(instanceAdmin, key, priya.Id, SpaceRole.Admin)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await instanceAdmin.Client.DeleteAsync(ApiEndpoints.Spaces.MemberOf(key, instanceAdmin.Id), Ct)).StatusCode
        );
        Assert.Equal(HttpStatusCode.NoContent, (await SetMemberAsync(priya, key, dan.Id, SpaceRole.Editor)).StatusCode);

        var danAsAdmin = await SetMemberAsync(dan, key, dan.Id, SpaceRole.Admin);
        var lastAdmin = await SetMemberAsync(priya, key, priya.Id, SpaceRole.Editor);
        var removeLast = await priya.Client.DeleteAsync(ApiEndpoints.Spaces.MemberOf(key, priya.Id), Ct);
        var nobody = await SetMemberAsync(priya, key, Guid.NewGuid(), SpaceRole.Reader);

        Assert.Equal("space.role_required", await ProblemCodeAsync(danAsAdmin, HttpStatusCode.Forbidden));
        Assert.Equal("space.last_admin", await ProblemCodeAsync(lastAdmin, HttpStatusCode.Conflict));
        Assert.Equal("space.last_admin", await ProblemCodeAsync(removeLast, HttpStatusCode.Conflict));
        Assert.Equal("user.not_found", await ProblemCodeAsync(nobody, HttpStatusCode.NotFound));
        var mine = Assert.Single(await ListAsync(dan), s => s.Key == key);
        Assert.Equal((SpaceRole.Editor, 2), (mine.MyRole, mine.MemberCount));
    }

    [Fact]
    public async Task An_archived_space_is_read_only_and_its_admin_brings_it_back()
    {
        var instanceAdmin = await PersonAsync(GlobalRole.Admin);
        var priya = await PersonAsync();
        var key = await CreateAsync(instanceAdmin, SpaceVisibility.Everyone);
        await SetMemberAsync(instanceAdmin, key, priya.Id, SpaceRole.Admin);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await priya.Client.PostAsync(ApiEndpoints.Spaces.ActionOf(key, "archive"), null, Ct)).StatusCode
        );
        var rename = await priya.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.Of(key),
            new UpdateSpace.Request("Archive 2025", null, SpaceVisibility.Everyone),
            Json.Options,
            Ct
        );
        var again = await priya.Client.PostAsync(ApiEndpoints.Spaces.ActionOf(key, "archive"), null, Ct);
        var archived = Assert.Single(await ListAsync(priya), s => s.Key == key);
        var menu = await priya.Client.GetFromJsonAsync<List<SpaceItem>>($"{ApiEndpoints.Spaces.List}?archived=false", Json.Options, Ct);

        Assert.Equal("space.archived", await ProblemCodeAsync(rename, HttpStatusCode.Forbidden));
        Assert.Equal("space.already_archived", await ProblemCodeAsync(again, HttpStatusCode.Conflict));
        Assert.Equal(SpaceRole.Reader, archived.MyRole);
        Assert.NotNull(archived.ArchivedAt);
        Assert.DoesNotContain(menu!, s => s.Key == key);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await priya.Client.PostAsync(ApiEndpoints.Spaces.ActionOf(key, "restore"), null, Ct)).StatusCode
        );
        Assert.Equal(SpaceRole.Admin, Assert.Single(await ListAsync(priya), s => s.Key == key).MyRole);
    }

    [Fact]
    public async Task A_disabled_member_stays_on_the_list_but_cannot_be_added_anew()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var mei = await PersonAsync();
        var gus = await PersonAsync();
        var key = await CreateAsync(admin);
        await SetMemberAsync(admin, key, mei.Id, SpaceRole.Editor);

        await admin.Client.PostAsync(ApiEndpoints.Users.ActionOf(mei.Id, "disable"), null, Ct);
        await admin.Client.PostAsync(ApiEndpoints.Users.ActionOf(gus.Id, "disable"), null, Ct);
        var addDisabled = await SetMemberAsync(admin, key, gus.Id, SpaceRole.Reader);
        var detail = await admin.Client.GetFromJsonAsync<SpaceDetail>(ApiEndpoints.Spaces.Of(key), Json.Options, Ct);

        Assert.Equal("user.disabled", await ProblemCodeAsync(addDisabled, HttpStatusCode.Conflict));
        Assert.Equal(UserStatus.Disabled, Assert.Single(detail!.Members, m => m.UserId == mei.Id).Status);
    }
}
