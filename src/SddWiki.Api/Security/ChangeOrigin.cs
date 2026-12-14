using SddWiki.Domain.Specs;

namespace SddWiki.Api.Security;

/// <summary>
/// Where the current request's changes come from, for the history of a spec ("via MCP"): set once per request by the
/// MCP endpoint and read where a change is recorded, so the commands stay the same for the screen and the agent.
/// </summary>
public static class ChangeOrigin
{
    private static readonly AsyncLocal<ChangeSource?> Value = new();

    public static ChangeSource Current => Value.Value ?? ChangeSource.Web;

    /// <summary>Marks the rest of this request (its async flow) as coming from <paramref name="source"/>.</summary>
    public static void Set(ChangeSource source) => Value.Value = source;
}
