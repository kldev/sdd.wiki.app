using SddWiki.Domain.Accounts;

namespace SddWiki.Domain.Tests.Accounts;

public sealed class UserAdministrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly PlainHasher Hasher = new();
    private static readonly PasswordPolicy Policy = new();

    private static User Account(string login, GlobalRole role, bool active = true)
    {
        var user = User.Invite(login, login, login + "@example.com", role, "Tmp4-abcd-efgh-jkmn", Hasher, Now).Ok();
        if (active)
        {
            user.SignIn("Tmp4-abcd-efgh-jkmn", Hasher, Now);
            user.SetFirstPassword("a long own password", Policy, Hasher, Now).Ok();
        }
        return user;
    }

    private readonly User _owner = Account("amorgan", GlobalRole.Owner);
    private readonly User _admin = Account("pnair", GlobalRole.Admin);
    private readonly User _member = Account("mchen", GlobalRole.Member);

    [Fact]
    public void A_member_manages_nobody() =>
        UserAdministration.CheckManages(_member, Account("lfischer", GlobalRole.Member)).Failure().Is<Forbidden>();

    [Fact]
    public void Nobody_manages_their_own_account_here() =>
        Assert.Equal("user.self", UserAdministration.CheckManages(_admin, _admin).Failure().Is<Conflict>().Problems.Single().Code);

    [Fact]
    public void The_owner_is_out_of_reach_for_admins() =>
        Assert.Equal(
            "user.owner_protected",
            UserAdministration.CheckManages(_admin, _owner).Failure().Is<Forbidden>().Problems.Single().Code
        );

    [Fact]
    public void Admins_manage_other_admins_and_members()
    {
        UserAdministration.CheckManages(_admin, _member).Ok();
        UserAdministration.CheckManages(_owner, _admin).Ok();
    }

    [Fact]
    public void Owner_role_is_not_given_by_a_role_change()
    {
        UserAdministration.ChangeRole(_owner, _member, GlobalRole.Owner, Now).Failure().Is<InvalidData>();

        UserAdministration.ChangeRole(_owner, _member, GlobalRole.Admin, Now).Ok();
        Assert.Equal(GlobalRole.Admin, _member.Role);
    }

    [Fact]
    public void Transfer_swaps_owner_and_admin_in_one_step()
    {
        UserAdministration.TransferOwnership(_owner, _admin, Now).Ok();

        Assert.Equal(GlobalRole.Owner, _admin.Role);
        Assert.Equal(GlobalRole.Admin, _owner.Role);
    }

    [Fact]
    public void Only_the_owner_transfers_and_only_to_an_active_local_account()
    {
        UserAdministration.TransferOwnership(_admin, _member, Now).Failure().Is<Forbidden>();
        UserAdministration.TransferOwnership(_owner, Account("gus", GlobalRole.Member, active: false), Now).Failure().Is<Conflict>();
        Assert.Equal(GlobalRole.Owner, _owner.Role);
    }

    [Fact]
    public void Disable_and_enable_keep_the_password_state()
    {
        var invited = Account("gus", GlobalRole.Member, active: false);

        invited.Disable().Ok();
        invited.Disable().Failure().Is<Conflict>();
        invited.Enable().Ok();

        Assert.Equal(UserStatus.Invited, invited.Status);
    }

    [Fact]
    public void Unlock_only_a_locked_account()
    {
        _member.Unlock().Failure().Is<Conflict>();
        for (var attempt = 0; attempt < User.MaxFailedAttempts; attempt++)
            _member.SignIn("wrong", Hasher, Now);

        _member.Unlock().Ok();

        Assert.Equal(UserStatus.Active, _member.Status);
        Assert.Equal(0, _member.FailedAttempts);
    }

    [Fact]
    public void Disabled_account_gets_no_new_password()
    {
        _member.Disable().Ok();

        _member.ResetPassword("Tmp9-zzzz-yyyy-xxxx", Hasher, Now).Failure().Is<Conflict>();
    }
}
