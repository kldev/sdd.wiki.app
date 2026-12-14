using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Settings;
using SddWiki.Api.Features.Users;
using SddWiki.Domain.Accounts;

namespace SddWiki.Api.Tests;

/// <summary>
/// The whole browser round trip against a real Keycloak: our challenge, the provider's login form, back to
/// /signin-oidc, our decision and our session cookie.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed partial class ExternalSignInTests(ApiFactory api, KeycloakFixture keycloak) : IClassFixture<KeycloakFixture>
{
    private const string Password = "orders for green basket";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // the login form posts to .../login-actions/authenticate?session_code=...
    [GeneratedRegex("action=\"([^\"]*login-actions/authenticate[^\"]*)\"")]
    private static partial Regex LoginFormAction();

    private HttpClient Browser() => api.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpClient> AdminAsync()
    {
        var admin = api.CreateClient();
        var login = await api.CreateUserAsync(Password, role: GlobalRole.Admin);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct)).StatusCode
        );
        return admin;
    }

    private async Task<HttpResponseMessage> SaveSettingsAsync(HttpClient admin, bool enabled = true, bool autoProvision = true) =>
        await admin.PutAsJsonAsync(
            ApiEndpoints.Settings.SignIn,
            new UpdateSignInSettings.Request(
                enabled,
                "Sign in with Keycloak",
                keycloak.Authority,
                KeycloakFixture.ClientId,
                KeycloakFixture.ClientSecret,
                null,
                ["acme-dev.example"],
                autoProvision
            ),
            Ct
        );

    /// <summary>Clicks "Sign in with ..." and types the person's password at Keycloak; returns our answer on /signin-oidc.</summary>
    private static async Task<HttpResponseMessage> SignInAtProviderAsync(
        HttpClient browser,
        string username,
        string password,
        string returnUrl = "/docs/ord"
    )
    {
        var challenge = await browser.GetAsync($"{ApiEndpoints.Auth.External}?returnUrl={Uri.EscapeDataString(returnUrl)}", Ct);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);

        // Keycloak marks its cookies Secure even on plain http, which CookieContainer then never sends back: keep them by hand
        using var provider = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        var jar = new Dictionary<string, string>();
        async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
        {
            if (jar.Count > 0)
                request.Headers.Add("Cookie", string.Join("; ", jar.Select(c => $"{c.Key}={c.Value}")));
            var response = await provider.SendAsync(request, Ct);
            if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
                foreach (var pair in cookies.Select(c => c.Split(';')[0].Split('=', 2)))
                    jar[pair[0]] = pair[1];
            return response;
        }

        var page = await SendAsync(new HttpRequestMessage(HttpMethod.Get, challenge.Headers.Location));
        // Keycloak may hop within itself before showing the form; a hop back to us means it refused the request
        for (var hop = 0; page.StatusCode == HttpStatusCode.Found && hop < 5; hop++)
        {
            var next = new Uri(challenge.Headers.Location!, page.Headers.Location!);
            Assert.NotEqual("/signin-oidc", next.AbsolutePath);
            page = await SendAsync(new HttpRequestMessage(HttpMethod.Get, next));
        }
        var loginPage = await page.Content.ReadAsStringAsync(Ct);
        var match = LoginFormAction().Match(loginPage);
        Assert.True(match.Success, $"Keycloak login form not found ({page.StatusCode}).");
        var action = WebUtility.HtmlDecode(match.Groups[1].Value);
        var posted = await SendAsync(
            new HttpRequestMessage(HttpMethod.Post, action)
            {
                Content = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["username"] = username,
                        ["password"] = password,
                        ["credentialId"] = "",
                    }
                ),
            }
        );
        Assert.Equal(HttpStatusCode.Found, posted.StatusCode);

        var back = posted.Headers.Location!;
        Assert.Equal("/signin-oidc", back.AbsolutePath);
        return await browser.GetAsync(back.PathAndQuery, Ct);
    }

    [Fact]
    public async Task Admin_settings_never_return_the_secret_and_the_provider_passes_the_test()
    {
        var admin = await AdminAsync();

        var incomplete = await admin.PutAsJsonAsync(
            ApiEndpoints.Settings.SignIn,
            new UpdateSignInSettings.Request(true, "Sign in", "", "", null, null, null, true),
            Ct
        );
        var saved = await SaveSettingsAsync(admin);
        var test = await admin.PostAsJsonAsync(ApiEndpoints.Settings.SignInTest, new TestSignInSettings.Request(null), Ct);
        var wrong = await admin.PostAsJsonAsync(
            ApiEndpoints.Settings.SignInTest,
            new TestSignInSettings.Request(keycloak.Authority + "-typo"),
            Ct
        );

        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        var body = await saved.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(KeycloakFixture.ClientSecret, body, StringComparison.Ordinal);
        var settings = await saved.Content.ReadFromJsonAsync<SignInSettings>(Ct);
        Assert.True(settings!.HasClientSecret);
        Assert.Equal("http://localhost/signin-oidc", settings.CallbackUrl);
        Assert.True((await test.Content.ReadFromJsonAsync<TestSignInSettings.Response>(Ct))!.Ok);
        Assert.False((await wrong.Content.ReadFromJsonAsync<TestSignInSettings.Response>(Ct))!.Ok);
        var options = await api.CreateClient().GetFromJsonAsync<GetSignInOptions.Response>(ApiEndpoints.Auth.Options, Ct);
        Assert.Equal(new GetSignInOptions.Response(true, "Sign in with Keycloak", PasswordPolicy.DefaultMinLength), options);
    }

    [Fact]
    public async Task A_new_person_gets_a_read_only_account_and_lands_where_they_wanted()
    {
        var admin = await AdminAsync();
        await SaveSettingsAsync(admin);
        var browser = Browser();

        var landed = await SignInAtProviderAsync(browser, "jonas", "jonas-local-test");

        Assert.Equal(HttpStatusCode.Redirect, landed.StatusCode);
        Assert.Equal("/docs/ord", landed.Headers.Location?.OriginalString);
        var me = await browser.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct);
        Assert.Equal(("jonas.weber", GlobalRole.Member, AuthSource.Oidc, "Jonas Weber"), (me!.Login, me.Role, me.AuthSource, me.FullName));

        var again = Browser();
        await SignInAtProviderAsync(again, "jonas", "jonas-local-test");
        Assert.Equal(me.Id, (await again.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id);

        var fresh = await admin.GetFromJsonAsync<List<UserItem>>($"{ApiEndpoints.Users.List}?newFromProvider=true", Json.Options, Ct);
        var jonas = Assert.Single(fresh!, u => u.Login == "jonas.weber");
        var noPassword = await admin.PostAsync(ApiEndpoints.Users.ActionOf(jonas.Id, "reset-password"), null, Ct);
        Assert.Equal(HttpStatusCode.Conflict, noPassword.StatusCode);

        await admin.PostAsync(ApiEndpoints.Users.ActionOf(jonas.Id, "disable"), null, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync(ApiEndpoints.Account.Get, Ct)).StatusCode);
        var refused = await SignInAtProviderAsync(Browser(), "jonas", "jonas-local-test");
        Assert.Equal("/sign-in?error=auth.account_disabled", refused.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_email_of_a_local_account_waits_for_an_admin_to_link_it()
    {
        var admin = await AdminAsync();
        await SaveSettingsAsync(admin);
        var created = await admin.PostAsJsonAsync(
            ApiEndpoints.Users.Create,
            new CreateUser.Request("lfischer", "Lena Fischer", "Lena@Acme-Dev.example", GlobalRole.Member),
            Json.Options,
            Ct
        );
        var lena = (await created.Content.ReadFromJsonAsync<CreateUser.Response>(Json.Options, Ct))!.User;

        var waiting = await SignInAtProviderAsync(Browser(), "lena", "lena-local-test");

        Assert.Equal("/sign-in?error=auth.oidc_link_pending", waiting.Headers.Location?.OriginalString);
        var requests = await admin.GetFromJsonAsync<List<GetLinkRequests.Item>>(ApiEndpoints.Users.LinkRequests, Json.Options, Ct);
        var request = Assert.Single(requests!, r => r.UserId == lena.Id);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await admin.PostAsync(ApiEndpoints.Users.LinkRequestActionOf(request.Id, "link"), null, Ct)).StatusCode
        );

        var browser = Browser();
        var linked = await SignInAtProviderAsync(browser, "lena", "lena-local-test", "/");
        Assert.Equal("/", linked.Headers.Location?.OriginalString);
        var me = await browser.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct);
        Assert.Equal(("lfischer", AuthSource.Local), (me!.Login, me.AuthSource));
    }

    [Fact]
    public async Task People_outside_the_allowed_domains_and_open_redirects_are_refused()
    {
        var admin = await AdminAsync();
        await SaveSettingsAsync(admin);

        var grace = await SignInAtProviderAsync(Browser(), "grace", "grace-local-test");
        var offsite = await SignInAtProviderAsync(Browser(), "jonas", "jonas-local-test", "https://evil.example/");

        Assert.Equal("/sign-in?error=auth.oidc_not_allowed", grace.Headers.Location?.OriginalString);
        Assert.NotEqual("https://evil.example/", offsite.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Without_auto_provisioning_a_new_person_is_asked_to_get_an_account()
    {
        var admin = await AdminAsync();
        await SaveSettingsAsync(admin, autoProvision: false);
        try
        {
            var refused = await SignInAtProviderAsync(Browser(), "grace", "grace-local-test");
            Assert.StartsWith("/sign-in?error=", refused.Headers.Location?.OriginalString, StringComparison.Ordinal);

            await SaveSettingsAsync(admin, enabled: false);
            var off = await Browser().GetAsync(ApiEndpoints.Auth.External, Ct);
            Assert.Equal(HttpStatusCode.NotFound, off.StatusCode);
        }
        finally
        {
            await SaveSettingsAsync(admin);
        }
    }
}
