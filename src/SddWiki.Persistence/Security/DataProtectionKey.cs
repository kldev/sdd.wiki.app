namespace SddWiki.Persistence.Security;

/// <summary>
/// One key of ASP.NET Core Data Protection (the XML element it writes): the keys encrypt the sign-in cookie, the
/// identity provider's client secret and the backup target's secret. In the database, so every app instance shares
/// them, a restart or a new pod keeps every session, and a database backup takes them along.
/// </summary>
public sealed class DataProtectionKey
{
    public int Id { get; private set; }

    /// <summary>The key's name as Data Protection gives it ("key-&lt;guid&gt;").</summary>
    public string? FriendlyName { get; private set; }

    public string Xml { get; private set; } = "";

    private DataProtectionKey() { }

    public static DataProtectionKey Of(string? friendlyName, string xml) => new() { FriendlyName = friendlyName, Xml = xml };
}
