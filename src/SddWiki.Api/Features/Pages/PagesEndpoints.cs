using SddWiki.Api.Common.Endpoints;

namespace SddWiki.Api.Features.Pages;

/// <summary>Pages, versions and folders; every call checks the role in the page's space (SpaceAccess).</summary>
internal sealed class PagesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Pages").RequireAuthorization();

        GetTree.Map(group);
        GetPage.Map(group);
        CreatePage.Map(group);
        SavePage.Map(group);
        PageHistory.Map(group);
        RestorePageVersion.Map(group);
        MovePage.Map(group);
        DeletePage.Map(group);
        GetPageComments.Map(group);
        AddPageComment.Map(group);
        EditPageComment.Map(group);
        DeletePageComment.Map(group);
        ResolvePageComment.Map(group);
        Folders.Map(group);
        Uploads.Map(group);
        Downloads.Map(group);
    }
}
