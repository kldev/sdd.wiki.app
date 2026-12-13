using SddWiki.Domain.Accounts;

namespace SddWiki.Domain.Tests.Accounts;

public sealed class SessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Keep_me_signed_in_lasts_30_days_otherwise_12_hours()
    {
        Assert.Equal(Now.AddDays(30), Session.Start(Guid.NewGuid(), SignInMethod.Password, true, "Firefox", "10.0.0.5", Now).ExpiresAt);
        Assert.Equal(Now.AddHours(12), Session.Start(Guid.NewGuid(), SignInMethod.Password, false, "Firefox", "10.0.0.5", Now).ExpiresAt);
    }

    [Fact]
    public void Ended_or_expired_session_is_not_active()
    {
        var session = Session.Start(Guid.NewGuid(), SignInMethod.Password, false, null, null, Now);

        Assert.True(session.IsActive(Now.AddHours(11)));
        Assert.False(session.IsActive(Now.AddHours(12)));
        session.End(Now.AddMinutes(1));
        Assert.False(session.IsActive(Now.AddMinutes(2)));
    }

    [Fact]
    public void Activity_is_written_at_most_every_five_minutes()
    {
        var session = Session.Start(Guid.NewGuid(), SignInMethod.Password, false, null, null, Now);

        Assert.False(session.Touch(Now.AddMinutes(4)));
        Assert.True(session.Touch(Now.AddMinutes(5)));
        Assert.Equal(Now.AddMinutes(5), session.LastSeenAt);
    }
}
