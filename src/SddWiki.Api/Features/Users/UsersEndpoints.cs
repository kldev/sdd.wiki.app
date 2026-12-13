using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Security;

namespace SddWiki.Api.Features.Users;

/// <summary>Accounts for an admin or the owner (/api/users).</summary>
internal sealed class UsersEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Users").RequireAuthorization(WikiPolicies.Admin);

        GetUsers.Map(group);
        GetUser.Map(group);
        CreateUser.Map(group);
        UpdateUser.Map(group);
        ChangeUserRole.Map(group);
        UnlockUser.Map(group);
        ResetUserPassword.Map(group);
        DisableUser.Map(group);
        EnableUser.Map(group);
        TransferOwnership.Map(group);
        GetLinkRequests.Map(group);
        DecideLinkRequest.Map(group);
    }
}
