using SddWiki.Domain.Accounts;

namespace SddWiki.Domain.Tests.Accounts;

public sealed class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly PlainHasher Hasher = new();
    private static readonly PasswordPolicy Policy = new();
    private const string Temporary = "Tmp4-abcd-efgh-jkmn";
    private const string Own = "green basket orders";

    private static User Invite(string login = "Priya.Nair ") =>
        User.Invite(login, " Priya Nair ", "priya@greenbasket.example", GlobalRole.Member, Temporary, Hasher, Now).Ok();

    private static User Active()
    {
        var user = Invite();
        user.SignIn(Temporary, Hasher, Now);
        user.SetFirstPassword(Own, Policy, Hasher, Now).Ok();
        return user;
    }

    [Fact]
    public void Invite_normalizes_login_and_trims_name()
    {
        var user = Invite();

        Assert.Equal("priya.nair", user.Login);
        Assert.Equal("Priya Nair", user.FullName);
        Assert.Equal(UserStatus.Invited, user.Status);
        Assert.True(user.MustChangePassword);
        Assert.Equal(Now.AddHours(72), user.TemporaryPasswordExpiresAt);
    }

    [Fact]
    public void Invite_reports_every_broken_field()
    {
        var failure = User.Invite("x", "", "no-at-sign", GlobalRole.Member, Temporary, Hasher, Now).Failure();

        failure.Is<InvalidData>();
        Assert.Equal(["account.login_invalid", "account.full_name_invalid", "account.email_invalid"], failure.Problems.Select(p => p.Code));
    }

    [Fact]
    public void Temporary_password_requires_a_change()
    {
        var user = Invite();

        Assert.IsType<PasswordChangeRequired>(user.SignIn(Temporary, Hasher, Now).Value);
    }

    [Fact]
    public void Expired_temporary_password_is_refused_even_when_correct()
    {
        var user = Invite();

        Assert.IsType<TemporaryPasswordExpired>(user.SignIn(Temporary, Hasher, Now.AddHours(72)).Value);
    }

    [Fact]
    public void First_password_activates_the_account()
    {
        var user = Active();

        Assert.Equal(UserStatus.Active, user.Status);
        Assert.False(user.MustChangePassword);
        Assert.Null(user.TemporaryPasswordExpiresAt);
        Assert.IsType<SignedIn>(user.SignIn(Own, Hasher, Now).Value);
    }

    [Fact]
    public void First_password_must_follow_the_rules()
    {
        var user = Invite();

        var failure = user.SetFirstPassword("priya.nair", new PasswordPolicy(12), Hasher, Now).Failure();

        Assert.Equal(["password.too_short", "password.same_as_login"], failure.Problems.Select(p => p.Code));
        Assert.Equal(UserStatus.Invited, user.Status);
    }

    [Fact]
    public void Fifth_wrong_password_locks_the_account()
    {
        var user = Active();

        for (var attempt = 1; attempt < User.MaxFailedAttempts; attempt++)
            Assert.IsType<WrongPassword>(user.SignIn("wrong", Hasher, Now).Value);
        Assert.IsType<AccountLocked>(user.SignIn("wrong", Hasher, Now).Value);

        Assert.Equal(UserStatus.Locked, user.Status);
        Assert.Equal(Now, user.LockedAt);
    }

    [Fact]
    public void Locked_account_tells_so_only_to_someone_with_the_password()
    {
        var user = Active();
        for (var attempt = 0; attempt < User.MaxFailedAttempts; attempt++)
            user.SignIn("wrong", Hasher, Now);

        Assert.IsType<WrongPassword>(user.SignIn("still wrong", Hasher, Now).Value);
        Assert.IsType<AccountLocked>(user.SignIn(Own, Hasher, Now).Value);
    }

    [Fact]
    public void Correct_password_resets_the_counter()
    {
        var user = Active();
        user.SignIn("wrong", Hasher, Now);
        user.SignIn("wrong", Hasher, Now);

        user.SignIn(Own, Hasher, Now);

        Assert.Equal(0, user.FailedAttempts);
        Assert.Equal(Now, user.LastSignInAt);
    }

    [Fact]
    public void New_temporary_password_unlocks_the_account()
    {
        var user = Active();
        for (var attempt = 0; attempt < User.MaxFailedAttempts; attempt++)
            user.SignIn("wrong", Hasher, Now);

        user.IssueTemporaryPassword("Tmp9-zzzz-yyyy-xxxx", Hasher, Now);

        Assert.Equal(UserStatus.Active, user.Status);
        Assert.IsType<PasswordChangeRequired>(user.SignIn("Tmp9-zzzz-yyyy-xxxx", Hasher, Now).Value);
    }

    [Fact]
    public void Change_password_needs_the_current_one()
    {
        var user = Active();

        var failure = user.ChangePassword("not mine", "another long password", Policy, Hasher, Now).Failure();

        Assert.Equal("password.current_wrong", failure.Problems.Single().Code);
        Assert.IsType<SignedIn>(user.SignIn(Own, Hasher, Now).Value);
    }

    [Fact]
    public void Change_password_waits_for_the_first_password()
    {
        var user = Invite();

        user.ChangePassword(Temporary, "another long password", Policy, Hasher, Now).Failure().Is<Conflict>();
    }

    [Fact]
    public void Starting_password_from_the_installer_does_not_expire_but_must_be_replaced()
    {
        var owner = User.Invite("owner", "Wiki Owner", "owner@example.com", GlobalRole.Owner, Own, Hasher, Now, expires: false).Ok();

        Assert.Null(owner.TemporaryPasswordExpiresAt);
        Assert.IsType<PasswordChangeRequired>(owner.SignIn(Own, Hasher, Now.AddDays(30)).Value);
    }
}
