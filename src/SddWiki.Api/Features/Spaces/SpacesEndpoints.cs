using SddWiki.Api.Common.Endpoints;

namespace SddWiki.Api.Features.Spaces;

/// <summary>Spaces and their members (/api/spaces); who may do what is decided per space by SpaceAccess.</summary>
internal sealed class SpacesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Spaces").RequireAuthorization();

        GetSpaces.Map(group);
        GetSpace.Map(group);
        CreateSpace.Map(group);
        UpdateSpace.Map(group);
        ArchiveSpace.Map(group);
        SetSpaceMember.Map(group);
        RemoveSpaceMember.Map(group);
        DeleteSpace.Map(group);
    }
}
