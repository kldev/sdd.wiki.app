using System.Net;
using System.Net.Http.Json;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Domain.Accounts;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class AccountTests(ApiFactory api)
{
    private const string Password = "orders for green basket";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string login, string password, bool keep = false) =>
        client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, password, keep), Ct);

    private async Task<HttpClient> SignedInAsync(string login, string password = Password)
    {
        var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(client, login, password)).StatusCode);
        return client;
    }

    private static async Task<string> ProblemCodeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(ProblemResult.ContentType, response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        return Assert.Single(body!.Problems).Code;
    }

    [Fact]
    public async Task Sign_in_returns_the_profile_and_a_session_cookie()
    {
        var login = await api.CreateUserAsync(Password);
        var client = api.CreateClient();

        var response = await SignInAsync(client, login.ToUpperInvariant(), Password, keep: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("sddwiki_session=", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);
        var me = await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct);
        Assert.Equal(login, me!.Login);
        Assert.Equal(GlobalRole.Member, me.Role);
        Assert.False(me.MustChangePassword);
    }

    [Fact]
    public async Task Without_keep_me_signed_in_the_cookie_ends_with_the_browser()
    {
        var login = await api.CreateUserAsync(Password);

        var response = await SignInAsync(api.CreateClient(), login, Password);

        Assert.DoesNotContain("expires=", Assert.Single(response.Headers.GetValues("Set-Cookie")), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Anonymous_request_gets_401_problem_not_a_redirect() =>
        Assert.Equal(
            "auth.required",
            await ProblemCodeAsync(await api.CreateClient().GetAsync(ApiEndpoints.Account.Get, Ct), HttpStatusCode.Unauthorized)
        );

    [Fact]
    public async Task Wrong_password_and_unknown_login_get_the_same_answer()
    {
        var login = await api.CreateUserAsync(Password);
        var client = api.CreateClient();

        var wrongPassword = await SignInAsync(client, login, "not the password");
        var unknownLogin = await SignInAsync(client, "nobody-" + login, Password);

        Assert.Equal("auth.wrong_credentials", await ProblemCodeAsync(wrongPassword, HttpStatusCode.Unauthorized));
        Assert.Equal(await wrongPassword.Content.ReadAsStringAsync(Ct), await unknownLogin.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Fifth_wrong_password_locks_the_account_even_for_the_right_password()
    {
        var login = await api.CreateUserAsync(Password);
        var client = api.CreateClient();

        for (var attempt = 1; attempt < User.MaxFailedAttempts; attempt++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(client, login, "wrong " + attempt)).StatusCode);
        var fifth = await SignInAsync(client, login, "wrong 5");
        var right = await SignInAsync(client, login, Password);

        Assert.Equal("auth.account_locked", await ProblemCodeAsync(fifth, HttpStatusCode.Forbidden));
        Assert.Equal("auth.account_locked", await ProblemCodeAsync(right, HttpStatusCode.Forbidden));
    }

    [Fact]
    public async Task The_minimum_password_length_is_a_setting_shown_to_the_sign_in_page()
    {
        await using var strict = api.WithWebHostBuilder(host => host.UseSetting(PasswordPolicy.MinLengthSetting, "10"));
        var login = await api.CreateUserAsync("Tmp4-abcd-efgh-jkmn", temporaryOnly: true);
        var client = strict.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(client, login, "Tmp4-abcd-efgh-jkmn")).StatusCode);

        var options = await client.GetFromJsonAsync<GetSignInOptions.Response>(ApiEndpoints.Auth.Options, Ct);
        var nine = await client.PostAsJsonAsync(ApiEndpoints.Account.FirstPassword, new SetFirstPassword.Request("ninechars"), Ct);
        var ten = await client.PostAsJsonAsync(ApiEndpoints.Account.FirstPassword, new SetFirstPassword.Request("ten chars!"), Ct);

        Assert.Equal(10, options!.PasswordMinLength);
        Assert.Equal("password.too_short", await ProblemCodeAsync(nine, HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.NoContent, ten.StatusCode);
    }

    [Fact]
    public async Task Temporary_password_allows_only_setting_an_own_one()
    {
        var login = await api.CreateUserAsync("Tmp4-abcd-efgh-jkmn", temporaryOnly: true);
        var client = await SignedInAsync(login, "Tmp4-abcd-efgh-jkmn");

        var me = await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct);
        var sessions = await client.GetAsync(ApiEndpoints.Account.Sessions, Ct);
        var weak = await client.PostAsJsonAsync(ApiEndpoints.Account.FirstPassword, new SetFirstPassword.Request("short"), Ct);
        var set = await client.PostAsJsonAsync(ApiEndpoints.Account.FirstPassword, new SetFirstPassword.Request(Password), Ct);

        Assert.True(me!.MustChangePassword);
        Assert.Equal("auth.password_change_required", await ProblemCodeAsync(sessions, HttpStatusCode.Forbidden));
        Assert.Equal("password.too_short", await ProblemCodeAsync(weak, HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ApiEndpoints.Account.Sessions, Ct)).StatusCode);
        Assert.False((await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.MustChangePassword);
    }

    [Fact]
    public async Task Changing_the_password_signs_out_other_devices()
    {
        var login = await api.CreateUserAsync(Password);
        var laptop = await SignedInAsync(login);
        var phone = await SignedInAsync(login);

        var wrongCurrent = await laptop.PostAsJsonAsync(
            ApiEndpoints.Account.Password,
            new ChangePassword.Request("nope", "a new long password"),
            Ct
        );
        var changed = await laptop.PostAsJsonAsync(
            ApiEndpoints.Account.Password,
            new ChangePassword.Request(Password, "a new long password"),
            Ct
        );

        Assert.Equal("password.current_wrong", await ProblemCodeAsync(wrongCurrent, HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync(ApiEndpoints.Account.Get, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync(ApiEndpoints.Account.Get, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(api.CreateClient(), login, "a new long password")).StatusCode);
    }

    [Fact]
    public async Task Another_device_can_be_signed_out_from_the_session_list()
    {
        var login = await api.CreateUserAsync(Password);
        var laptop = await SignedInAsync(login);
        var phone = await SignedInAsync(login);

        var sessions = await laptop.GetFromJsonAsync<List<GetSessions.Item>>(ApiEndpoints.Account.Sessions, Json.Options, Ct);
        var current = Assert.Single(sessions!, s => s.Current);
        var other = Assert.Single(sessions!, s => !s.Current);

        Assert.Equal(
            "session.current",
            await ProblemCodeAsync(await laptop.DeleteAsync(ApiEndpoints.Account.SessionOf(current.Id), Ct), HttpStatusCode.Conflict)
        );
        Assert.Equal(HttpStatusCode.NoContent, (await laptop.DeleteAsync(ApiEndpoints.Account.SessionOf(other.Id), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync(ApiEndpoints.Account.Get, Ct)).StatusCode);
        Assert.Equal(
            "session.not_found",
            await ProblemCodeAsync(await laptop.DeleteAsync(ApiEndpoints.Account.SessionOf(other.Id), Ct), HttpStatusCode.NotFound)
        );
    }

    [Fact]
    public async Task Sign_out_ends_the_session_on_the_server_not_only_the_cookie()
    {
        var login = await api.CreateUserAsync(Password);
        var client = await SignedInAsync(login);
        // a copy of the cookie, as if someone had stolen it before the sign-out
        var stolen = api.CreateClient(new() { HandleCookies = false });
        var me = await client.GetAsync(ApiEndpoints.Account.Get, Ct);
        var cookie = me.RequestMessage!.Headers.TryGetValues("Cookie", out var values) ? values.Single() : null;

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(ApiEndpoints.Auth.SignOut, null, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ApiEndpoints.Account.Get, Ct)).StatusCode);
        if (cookie is not null)
        {
            using var replay = new HttpRequestMessage(HttpMethod.Get, ApiEndpoints.Account.Get);
            replay.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Unauthorized, (await stolen.SendAsync(replay, Ct)).StatusCode);
        }
    }
}
