using SddWiki.Domain.Specs;

namespace SddWiki.Api.Features.Specs;

/// <summary>A requirement as the screen sends it; a criterion keeps its code when its number is sent back.</summary>
public sealed record RequirementInput(int Revision, string Title, string? Story, IReadOnlyList<CriterionText>? Criteria)
{
    internal RequirementText Text => new(Title, Story, Criteria ?? []);
}
