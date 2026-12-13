using SddWiki.Domain.Accounts;

namespace SddWiki.Domain.Tests.Accounts;

public sealed class ExternalSignInTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 9, 12, 0, TimeSpan.Zero);
    private const string Entra = "https://login.microsoftonline.com/tenant-acme/v2.0";

    private static readonly ExternalLogin Jonas = new(Entra, "oid-7f3a", "Jonas.Weber@acme-dev.example", "Jonas Weber", "tenant-acme");

    private static OidcSettings Settings(bool enabled = true, bool autoProvision = true, params string[] allowed)
    {
        var settings = OidcSettings.Empty(Now);
        settings
            .Update(
                new OidcSettingsInput(enabled, "Sign in with Microsoft", Entra, "client-1", null, allowed, autoProvision),
                "protected",
                Now
            )
            .Ok();
        return settings;
    }

    private static User Local(string email) =>
        User.Invite("lfischer", "Lena Fischer", email, GlobalRole.Member, "Tmp4-abcd-efgh-jkmn", new PlainHasher(), Now).Ok();

    [Fact]
    public void A_new_person_gets_a_read_only_account()
    {
        Assert.IsType<CreateAccount>(ExternalSignIn.Decide(Settings(), Jonas, null, null).Value);

        var user = User.Provision(AccountRules.LoginFromEmail(Jonas.Email!), Jonas, Now).Ok();

        Assert.Equal(
            ("jonas.weber", GlobalRole.Member, UserStatus.Active, AuthSource.Oidc),
            (user.Login, user.Role, user.Status, user.AuthSource)
        );
        Assert.Null(user.PasswordHash);
        Assert.Null(user.RolesReviewedAt);
        Assert.Equal("oid-7f3a", Assert.Single(user.ExternalIdentities).Subject);
    }

    [Fact]
    public void A_pinned_identity_signs_in_its_account_unless_disabled()
    {
        var user = User.Provision("jonas.weber", Jonas, Now).Ok();

        Assert.IsType<UseAccount>(ExternalSignIn.Decide(Settings(), Jonas, user, null).Value);
        Assert.IsType<SignedIn>(user.SignInExternally(Jonas, Now.AddDays(1)).Value);
        user.Disable().Ok();
        Assert.IsType<AccountDisabled>(user.SignInExternally(Jonas, Now.AddDays(2)).Value);
    }

    [Fact]
    public void The_same_email_on_a_local_account_waits_for_an_admin()
    {
        var lena = Local("lena@acme-dev.example");
        var login = Jonas with { Subject = "oid-11aa", Email = "lena@acme-dev.example" };

        Assert.Equal(lena, Assert.IsType<WaitForLink>(ExternalSignIn.Decide(Settings(), login, null, lena).Value).Account);
    }

    [Theory]
    [InlineData("acme-dev.example", true)]
    [InlineData("tenant-acme", true)]
    [InlineData("greenbasket.example", false)]
    public void Allowed_domains_match_the_email_domain_or_the_tenant(string allowed, bool letIn) =>
        Assert.Equal(letIn, Settings(allowed: allowed).Allows(Jonas));

    [Fact]
    public void Refusals_say_why()
    {
        string Code(OidcSettings settings, ExternalLogin login) =>
            Assert.IsType<Refuse>(ExternalSignIn.Decide(settings, login, null, null).Value).Problem.Code;

        Assert.Equal("auth.oidc_disabled", Code(Settings(enabled: false), Jonas));
        Assert.Equal("auth.oidc_not_allowed", Code(Settings(allowed: "greenbasket.example"), Jonas));
        Assert.Equal("auth.oidc_email_missing", Code(Settings(), Jonas with { Email = null }));
        Assert.Equal("auth.oidc_no_account", Code(Settings(autoProvision: false), Jonas));
    }

    [Fact]
    public void Linking_pins_the_identity_and_keeps_the_account_local()
    {
        var lena = Local("lena@acme-dev.example");
        var admin = User.Invite(
                "pnair",
                "Priya Nair",
                "priya@acme-dev.example",
                GlobalRole.Admin,
                "Tmp4-abcd-efgh-jkmn",
                new PlainHasher(),
                Now
            )
            .Ok();
        var request = AccountLinkRequest.Open(lena.Id, Jonas with { Subject = "oid-11aa", Email = "lena@acme-dev.example" }, Now);

        request.Link(admin, lena, Now).Ok();

        Assert.Equal(LinkRequestStatus.Linked, request.Status);
        Assert.Equal(AuthSource.Local, lena.AuthSource);
        Assert.Equal("oid-11aa", Assert.Single(lena.ExternalIdentities).Subject);
        request.Reject(admin, lena, Now).Failure().Is<Conflict>();
    }

    [Theory]
    [InlineData("Jonas.Weber+wiki@acme.example", "jonas.weber-wiki")]
    [InlineData("jo@acme.example", "userjo")]
    [InlineData("_x.y_@acme.example", "x.y")]
    public void Login_comes_from_the_email(string email, string login) => Assert.Equal(login, AccountRules.LoginFromEmail(email));

    [Fact]
    public void Enabling_needs_authority_client_id_and_secret()
    {
        var settings = OidcSettings.Empty(Now);

        var failure = settings
            .Update(new OidcSettingsInput(true, "Sign in", "", "", null, null, true), null, Now)
            .Failure()
            .Is<InvalidData>();

        Assert.Contains(failure.Problems, p => p.Code == "oidc.incomplete");
        Assert.False(settings.Enabled);
    }

    [Fact]
    public void An_empty_secret_keeps_the_saved_one_and_domains_are_cleaned()
    {
        var settings = Settings(allowed: [" @Acme-Dev.example ", "acme-dev.example"]);

        settings
            .Update(new OidcSettingsInput(true, "Sign in", Entra + "/", "client-1", null, settings.AllowedDomains, true), null, Now)
            .Ok();

        Assert.Equal("protected", settings.ClientSecretProtected);
        Assert.Equal(Entra, settings.Authority);
        Assert.Equal(["acme-dev.example"], settings.AllowedDomains);
    }
}
