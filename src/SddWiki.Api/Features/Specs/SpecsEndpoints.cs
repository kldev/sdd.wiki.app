using SddWiki.Api.Common.Endpoints;

namespace SddWiki.Api.Features.Specs;

/// <summary>Specs (/api/specs and /api/spaces/{key}/specs): records in a space, edited here, exported as Markdown.</summary>
internal sealed class SpecsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Specs").RequireAuthorization();

        GetSpecs.Map(group);
        GetSpec.Map(group);
        GetSpecDesignVersions.Map(group);
        ExportSpec.Map(group);
        CreateSpec.Map(group);
        EditSpecHeader.Map(group);
        ChangeSpecOwner.Map(group);
        DeleteSpec.Map(group);
        AddSpecRequirement.Map(group);
        EditSpecRequirement.Map(group);
        RemoveSpecRequirement.Map(group);
        ReorderSpecRequirements.Map(group);
        AddSpecTask.Map(group);
        EditSpecTask.Map(group);
        MoveSpecTask.Map(group);
        RemoveSpecTask.Map(group);
        SaveSpecDesign.Map(group);
        ChangeSpecPhase.Map(group);
        RequestSpecApproval.Map(group);
        DecideSpecApproval.Map(group);
        GetPeople.Map(group);
    }
}
