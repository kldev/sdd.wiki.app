using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Security;

namespace SddWiki.Api.Features.Settings;

/// <summary>Instance settings for an admin or the owner (/api/settings).</summary>
internal sealed class SettingsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Settings").RequireAuthorization(WikiPolicies.Admin);

        GetSignInSettings.Map(group);
        UpdateSignInSettings.Map(group);
        TestSignInSettings.Map(group);
    }
}
