namespace SddWiki.Api;

/// <summary>Every route of the API in one place: endpoints map these constants, tests build URLs from them.</summary>
public static class ApiEndpoints
{
    /// <summary>Prefix of the JSON API; any other path belongs to the SPA.</summary>
    public const string Prefix = "/api";

    public const string OpenApi = "/openapi/v1.json";

    public static class Health
    {
        public const string Live = "/health/live";
        public const string Ready = "/health/ready";
    }
}
