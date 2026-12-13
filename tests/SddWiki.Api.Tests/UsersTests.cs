using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Users;
using SddWiki.Domain.Accounts;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class UsersTests(ApiFactory api)
{
    private const string Password = "orders for green basket";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<HttpClient> SignedInAsync(WebApplicationFactory<Program> app, string login, string password = Password)
    {
        var client = app.CreateClient();
        var response = await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, password, false), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    private async Task<HttpClient> AdminAsync() => await SignedInAsync(api, await api.CreateUserAsync(Password, role: GlobalRole.Admin));

    private static async Task<string> ProblemCodeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        return body!.Problems[0].Code;
    }

    private static async Task<UserItem> UserAsync(HttpClient admin, string login) =>
        Assert.Single((await admin.GetFromJsonAsync<List<UserItem>>($"{ApiEndpoints.Users.List}?search={login}", Json.Options, Ct))!);

    [Fact]
    public async Task Members_get_403_and_anonymous_401()
    {
        var member = await SignedInAsync(api, await api.CreateUserAsync(Password));

        Assert.Equal(
            "auth.forbidden",
            await ProblemCodeAsync(await member.GetAsync(ApiEndpoints.Users.List, Ct), HttpStatusCode.Forbidden)
        );
        Assert.Equal(
            "auth.required",
            await ProblemCodeAsync(await api.CreateClient().GetAsync(ApiEndpoints.Users.List, Ct), HttpStatusCode.Unauthorized)
        );
    }

    [Fact]
    public async Task Admin_creates_an_account_whose_temporary_password_works_once()
    {
        var admin = await AdminAsync();
        var login = "gus" + Guid.NewGuid().ToString("N")[..8];

        var response = await admin.PostAsJsonAsync(
            ApiEndpoints.Users.Create,
            new CreateUser.Request(login, "Gus Lindqvist", "gus@example.com", GlobalRole.Member),
            Json.Options,
            Ct
        );
        var again = await admin.PostAsJsonAsync(
            ApiEndpoints.Users.Create,
            new CreateUser.Request(login, "Gus", "g@example.com", null),
            Json.Options,
            Ct
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreateUser.Response>(Json.Options, Ct);
        Assert.Equal(ApiEndpoints.Users.Of(created!.User.Id), response.Headers.Location?.OriginalString);
        Assert.Equal(UserStatus.Invited, created.User.Status);
        Assert.Equal("user.login_taken", await ProblemCodeAsync(again, HttpStatusCode.Conflict));
        var gus = await SignedInAsync(api, login, created.TemporaryPassword);
        Assert.True((await gus.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.MustChangePassword);
    }

    [Fact]
    public async Task Invalid_new_account_lists_every_problem()
    {
        var admin = await AdminAsync();

        var response = await admin.PostAsJsonAsync(
            ApiEndpoints.Users.Create,
            new CreateUser.Request("X!", "", "nope", null),
            Json.Options,
            Ct
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        Assert.Equal(["/login", "/fullName", "/email"], body!.Problems.Select(p => p.Field));
    }

    [Fact]
    public async Task Disabling_signs_the_person_out_at_once_and_enabling_lets_them_back()
    {
        var admin = await AdminAsync();
        var login = await api.CreateUserAsync(Password);
        var person = await SignedInAsync(api, login);
        var user = await UserAsync(admin, login);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await admin.PostAsync(ApiEndpoints.Users.ActionOf(user.Id, "disable"), null, Ct)).StatusCode
        );

        Assert.Equal(HttpStatusCode.Unauthorized, (await person.GetAsync(ApiEndpoints.Account.Get, Ct)).StatusCode);
        var refused = await api.CreateClient().PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct);
        Assert.Equal("auth.account_disabled", await ProblemCodeAsync(refused, HttpStatusCode.Forbidden));

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await admin.PostAsync(ApiEndpoints.Users.ActionOf(user.Id, "enable"), null, Ct)).StatusCode
        );
        await SignedInAsync(api, login);
    }

    [Fact]
    public async Task Reset_password_unlocks_and_hands_out_a_new_temporary_password()
    {
        var admin = await AdminAsync();
        var login = await api.CreateUserAsync(Password);
        var anonymous = api.CreateClient();
        for (var attempt = 0; attempt < User.MaxFailedAttempts; attempt++)
            await anonymous.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, "wrong", false), Ct);
        var user = await UserAsync(admin, login);
        Assert.Equal(UserStatus.Locked, user.Status);

        var response = await admin.PostAsync(ApiEndpoints.Users.ActionOf(user.Id, "reset-password"), null, Ct);

        var reset = await response.Content.ReadFromJsonAsync<ResetUserPassword.Response>(Ct);
        await SignedInAsync(api, login, reset!.TemporaryPassword);
        Assert.Equal(
            "user.not_locked",
            await ProblemCodeAsync(await admin.PostAsync(ApiEndpoints.Users.ActionOf(user.Id, "unlock"), null, Ct), HttpStatusCode.Conflict)
        );
    }

    [Fact]
    public async Task Promoting_to_admin_works_on_the_next_request()
    {
        var admin = await AdminAsync();
        var login = await api.CreateUserAsync(Password);
        var person = await SignedInAsync(api, login);
        var user = await UserAsync(admin, login);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync(ApiEndpoints.Users.List, Ct)).StatusCode);

        var promoted = await admin.PutAsJsonAsync(
            ApiEndpoints.Users.ActionOf(user.Id, "role"),
            new ChangeUserRole.Request(GlobalRole.Admin),
            Json.Options,
            Ct
        );

        Assert.Equal(HttpStatusCode.NoContent, promoted.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync(ApiEndpoints.Users.List, Ct)).StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_touch_the_owner_or_themselves_but_the_owner_can_hand_over_the_role()
    {
        var (app, connectionString) = await api.CreateFreshInstanceAsync();
        await using var _ = app;
        var ownerLogin = await ApiFactory.CreateUserAsync(connectionString, Password, role: GlobalRole.Owner);
        var adminLogin = await ApiFactory.CreateUserAsync(connectionString, Password, role: GlobalRole.Admin);
        var owner = await SignedInAsync(app, ownerLogin);
        var admin = await SignedInAsync(app, adminLogin);
        var ownerId = (await UserAsync(admin, ownerLogin)).Id;
        var adminId = (await UserAsync(admin, adminLogin)).Id;

        Assert.Equal(
            "user.owner_protected",
            await ProblemCodeAsync(
                await admin.PostAsync(ApiEndpoints.Users.ActionOf(ownerId, "disable"), null, Ct),
                HttpStatusCode.Forbidden
            )
        );
        Assert.Equal(
            "user.self",
            await ProblemCodeAsync(
                await admin.PostAsync(ApiEndpoints.Users.ActionOf(adminId, "disable"), null, Ct),
                HttpStatusCode.Conflict
            )
        );
        Assert.Equal(
            "user.owner_required",
            await ProblemCodeAsync(
                await admin.PostAsync(ApiEndpoints.Users.ActionOf(ownerId, "transfer-ownership"), null, Ct),
                HttpStatusCode.Forbidden
            )
        );

        var transfer = await owner.PostAsync(ApiEndpoints.Users.ActionOf(adminId, "transfer-ownership"), null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, transfer.StatusCode);
        Assert.Equal(GlobalRole.Owner, (await admin.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Role);
        Assert.Equal(GlobalRole.Admin, (await owner.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Role);
    }

    [Fact]
    public async Task Admin_changes_name_and_email_but_not_the_login()
    {
        var admin = await AdminAsync();
        var login = await api.CreateUserAsync(Password);
        var user = await UserAsync(admin, login);

        var updated = await admin.PutAsJsonAsync(
            ApiEndpoints.Users.Of(user.Id),
            new UpdateUser.Request(" Mei Chen ", "mei@example.com"),
            Ct
        );
        var invalid = await admin.PutAsJsonAsync(ApiEndpoints.Users.Of(user.Id), new UpdateUser.Request("Mei", "no-at"), Ct);

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var item = await updated.Content.ReadFromJsonAsync<UserItem>(Json.Options, Ct);
        Assert.Equal(("Mei Chen", "mei@example.com", login), (item!.FullName, item.Email, item.Login));
        Assert.Equal("account.email_invalid", await ProblemCodeAsync(invalid, HttpStatusCode.BadRequest));
    }
}
