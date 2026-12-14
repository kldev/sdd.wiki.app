using SddWiki.Api.Common.Endpoints;

namespace SddWiki.Api.Features.Account;

/// <summary>Signing in and out, and the signed-in person's own account (/api/auth, /api/me).</summary>
internal sealed class AccountEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Account");

        SignIn.Map(group);
        SignOut.Map(group);
        GetSignInOptions.Map(group);
        StartProviderSignIn.Map(group);
        GetMe.Map(group);
        SetFirstPassword.Map(group);
        ChangePassword.Map(group);
        GetSessions.Map(group);
        EndSession.Map(group);
        AccessTokens.Map(group);
        Notifications.MyNotifications.Map(group);
    }
}
