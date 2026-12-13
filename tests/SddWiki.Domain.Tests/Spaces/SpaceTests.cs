using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Tests.Accounts;

namespace SddWiki.Domain.Tests.Spaces;

public sealed class SpaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 1, 9, 0, 0, TimeSpan.Zero);

    private static User Person(string login, GlobalRole role = GlobalRole.Member) =>
        User.Invite(login, login, $"{login}@acme-dev.example", role, "Tmp4-abcd-efgh-jkmn", new PlainHasher(), Now).Ok();

    private static readonly User Priya = Person("pnair");
    private static readonly User Dan = Person("dkowal");
    private static readonly User Grace = Person("ghill");
    private static readonly User Alex = Person("aadmin", GlobalRole.Admin);

    private static Space Orders(SpaceVisibility visibility = SpaceVisibility.Members)
    {
        var space = Space.Create(" ord ", "Orders mobile", "Green Basket app", visibility, Priya.Id, Now).Ok();
        space.SetMember(Dan.Id, SpaceRole.Editor, Priya.Id, Now).Ok();
        space.SetMember(Grace.Id, SpaceRole.Reader, Priya.Id, Now).Ok();
        return space;
    }

    [Fact]
    public void The_creator_is_the_first_admin_and_the_key_is_upper_case()
    {
        var space = Orders();

        Assert.Equal("ORD", space.Key);
        Assert.Equal(SpaceRole.Admin, space.Members.Single(m => m.UserId == Priya.Id).Role);
    }

    [Theory]
    [InlineData("O")]
    [InlineData("ORDERS7")]
    [InlineData("OR-D")]
    public void Keys_are_two_to_six_letters_or_digits(string key) =>
        Assert.Contains(Space.Create(key, "x", null, SpaceVisibility.Members, Priya.Id, Now).Failure().Is<InvalidData>().Problems, p =>
            p.Code == "space.key_invalid"
        );

    [Fact]
    public void Roles_come_from_membership_visibility_and_the_instance_role()
    {
        var members = Orders();
        var everyone = Orders(SpaceVisibility.Everyone);
        var stranger = Person("jweber");

        Assert.Equal(SpaceRole.Editor, SpaceAccess.RoleOf(members, Dan));
        Assert.Null(SpaceAccess.RoleOf(members, stranger));
        Assert.Equal(SpaceRole.Reader, SpaceAccess.RoleOf(everyone, stranger));
        Assert.Equal(SpaceRole.Admin, SpaceAccess.RoleOf(members, Alex));
    }

    [Fact]
    public void A_hidden_space_is_not_found_and_a_low_role_is_forbidden()
    {
        var space = Orders();

        SpaceAccess.Require(space, Person("jweber"), SpaceRole.Reader).Failure().Is<NotFound>();
        SpaceAccess.Require(space, Grace, SpaceRole.Editor).Failure().Is<Forbidden>();
        Assert.Equal(SpaceRole.Editor, SpaceAccess.Require(space, Dan, SpaceRole.Editor).Ok());
    }

    [Fact]
    public void Archived_spaces_are_read_only_except_for_instance_admins_and_their_own_admins_can_restore()
    {
        var space = Orders();
        space.Archive(Now).Ok();

        Assert.Equal(SpaceRole.Reader, SpaceAccess.RoleOf(space, Priya));
        Assert.Equal(SpaceRole.Admin, SpaceAccess.RoleOf(space, Alex));
        Assert.Equal("space.archived", SpaceAccess.Require(space, Dan, SpaceRole.Editor).Failure().Problems[0].Code);
        SpaceAccess.RequireArchiveManager(space, Priya).Ok();
        SpaceAccess.RequireArchiveManager(space, Dan).Failure().Is<Forbidden>();
        space.Restore().Ok();
    }

    [Fact]
    public void Disabled_and_locked_accounts_keep_membership_without_access()
    {
        var space = Orders(SpaceVisibility.Everyone);
        var mei = Person("mchen");
        space.SetMember(mei.Id, SpaceRole.Editor, Priya.Id, Now).Ok();
        mei.Disable().Ok();

        Assert.Null(SpaceAccess.RoleOf(space, mei));
        Assert.Contains(space.Members, m => m.UserId == mei.Id);
    }

    [Fact]
    public void The_last_admin_keeps_the_role_until_there_is_another()
    {
        var space = Orders();

        space.SetMember(Priya.Id, SpaceRole.Editor, Priya.Id, Now).Failure().Is<Conflict>();
        space.RemoveMember(Priya.Id).Failure().Is<Conflict>();

        space.SetMember(Dan.Id, SpaceRole.Admin, Priya.Id, Now).Ok();
        space.SetMember(Priya.Id, SpaceRole.Editor, Dan.Id, Now).Ok();
        space.RemoveMember(Grace.Id).Ok();
        space.RemoveMember(Grace.Id).Failure().Is<NotFound>();
    }
}
