namespace SddWiki.Api;

/// <summary>Every route of the API in one place: endpoints map these constants, tests build URLs from them.</summary>
public static class ApiEndpoints
{
    /// <summary>Prefix of the JSON API; any other path belongs to the SPA.</summary>
    public const string Prefix = "/api";

    public const string OpenApi = "/openapi/v1.json";

    public static class Auth
    {
        public const string SignIn = Prefix + "/auth/sign-in";
        public const string SignOut = Prefix + "/auth/sign-out";
        public const string Options = Prefix + "/auth/options";
        public const string External = Prefix + "/auth/external";
    }

    /// <summary>The signed-in person: profile, passwords, own sessions.</summary>
    public static class Account
    {
        public const string Get = Prefix + "/me";
        public const string FirstPassword = Prefix + "/me/first-password";
        public const string Password = Prefix + "/me/password";
        public const string Sessions = Prefix + "/me/sessions";
        public const string SessionById = Prefix + "/me/sessions/{sessionId:guid}";

        public static string SessionOf(Guid sessionId) => $"{Sessions}/{sessionId}";
    }

    /// <summary>Accounts managed by an admin or the owner.</summary>
    public static class Users
    {
        public const string List = Prefix + "/users";
        public const string Create = Prefix + "/users";
        public const string ById = Prefix + "/users/{userId:guid}";
        public const string Role = ById + "/role";
        public const string Unlock = ById + "/unlock";
        public const string ResetPassword = ById + "/reset-password";
        public const string Disable = ById + "/disable";
        public const string Enable = ById + "/enable";
        public const string TransferOwnership = ById + "/transfer-ownership";

        public static string Of(Guid userId) => $"{List}/{userId}";

        public static string ActionOf(Guid userId, string action) => $"{Of(userId)}/{action}";

        public const string LinkRequests = Prefix + "/users/link-requests";
        public const string LinkRequestLink = LinkRequests + "/{requestId:guid}/link";
        public const string LinkRequestReject = LinkRequests + "/{requestId:guid}/reject";

        public static string LinkRequestActionOf(Guid requestId, string action) => $"{LinkRequests}/{requestId}/{action}";
    }

    /// <summary>Spaces: top-level folders with members and visibility. The key in paths is lower-case (ord).</summary>
    public static class Spaces
    {
        public const string List = Prefix + "/spaces";
        public const string Create = Prefix + "/spaces";
        public const string ByKey = Prefix + "/spaces/{spaceKey}";
        public const string Archive = ByKey + "/archive";
        public const string Restore = ByKey + "/restore";
        public const string MemberById = ByKey + "/members/{userId:guid}";

        public static string Of(string key) => $"{List}/{key.ToLowerInvariant()}";

        public static string ActionOf(string key, string action) => $"{Of(key)}/{action}";

        public static string MemberOf(string key, Guid userId) => $"{Of(key)}/members/{userId}";
    }

    /// <summary>Instance settings for an admin or the owner.</summary>
    public static class Settings
    {
        public const string SignIn = Prefix + "/settings/sign-in";
        public const string SignInTest = SignIn + "/test";
    }

    public static class Health
    {
        public const string Live = "/health/live";
        public const string Ready = "/health/ready";
    }
}
