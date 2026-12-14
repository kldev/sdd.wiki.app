namespace SddWiki.Api;

/// <summary>Every route of the API in one place: endpoints map these constants, tests build URLs from them.</summary>
public static class ApiEndpoints
{
    /// <summary>Prefix of the JSON API; any other path belongs to the SPA.</summary>
    public const string Prefix = "/api";

    public const string OpenApi = "/openapi/v1.json";

    /// <summary>The MCP server for agents (Bearer personal access token).</summary>
    public const string Mcp = "/mcp";

    /// <summary>The start page in one call.</summary>
    public const string Home = Prefix + "/home";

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

        public const string Tokens = Prefix + "/me/tokens";
        public const string TokenById = Prefix + "/me/tokens/{tokenId:guid}";

        public static string TokenOf(Guid tokenId) => $"{Tokens}/{tokenId}";

        public const string Notifications = Prefix + "/me/notifications";
        public const string NotificationsUnread = Prefix + "/me/notifications/unread";
        public const string NotificationsReadAll = Prefix + "/me/notifications/read-all";
        public const string NotificationById = Prefix + "/me/notifications/{notificationId:guid}";
        public const string NotificationRead = Prefix + "/me/notifications/{notificationId:guid}/read";

        public static string NotificationOf(Guid notificationId) => $"{Notifications}/{notificationId}";

        public static string NotificationReadOf(Guid notificationId) => $"{Notifications}/{notificationId}/read";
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
        public const string Tree = ByKey + "/tree";
        public const string Pages = ByKey + "/pages";
        public const string PageByPath = ByKey + "/page";
        public const string Folders = ByKey + "/folders";
        public const string UploadPlan = ByKey + "/uploads/plan";
        public const string Upload = ByKey + "/uploads";
        public const string Download = ByKey + "/download";

        public static string Of(string key) => $"{List}/{key.ToLowerInvariant()}";

        public static string ActionOf(string key, string action) => $"{Of(key)}/{action}";

        public static string MemberOf(string key, Guid userId) => $"{Of(key)}/members/{userId}";

        public static string TreeOf(string key) => $"{Of(key)}/tree";

        public static string PagesOf(string key) => $"{Of(key)}/pages";

        public static string PageOf(string key, string path) => $"{Of(key)}/page?path={Uri.EscapeDataString(path)}";

        public static string FoldersOf(string key) => $"{Of(key)}/folders";

        public static string FolderOf(string key, string path) => $"{FoldersOf(key)}?path={Uri.EscapeDataString(path)}";

        public static string UploadPlanOf(string key) => $"{Of(key)}/uploads/plan";

        public static string UploadOf(string key) => $"{Of(key)}/uploads";

        public static string DownloadOf(string key, string? folder = null) =>
            folder is null ? $"{Of(key)}/download" : $"{Of(key)}/download?folder={Uri.EscapeDataString(folder)}";
    }

    /// <summary>A page by its id (the id stays when the page moves).</summary>
    public static class Pages
    {
        public const string ById = Prefix + "/pages/{pageId:guid}";
        public const string Versions = ById + "/versions";
        public const string Comments = ById + "/comments";
        public const string Version = Versions + "/{number:int}";
        public const string Restore = Version + "/restore";
        public const string Diff = ById + "/diff";
        public const string Move = ById + "/move";
        public const string Download = ById + "/download";

        public static string Of(Guid pageId) => $"{Prefix}/pages/{pageId}";

        public static string VersionsOf(Guid pageId) => $"{Of(pageId)}/versions";

        public static string VersionOf(Guid pageId, int number) => $"{VersionsOf(pageId)}/{number}";

        public static string RestoreOf(Guid pageId, int number) => $"{VersionOf(pageId, number)}/restore";

        public static string DiffOf(Guid pageId, int from, int to) => $"{Of(pageId)}/diff?from={from}&to={to}";

        public static string MoveOf(Guid pageId) => $"{Of(pageId)}/move";

        public static string DownloadOf(Guid pageId) => $"{Of(pageId)}/download";

        public static string CommentsOf(Guid pageId) => $"{Of(pageId)}/comments";
    }

    /// <summary>Specs (SDD): records in a space (not pages) with requirements, design and tasks; the key in paths is SPEC-07.</summary>
    public static class Specs
    {
        public const string List = Prefix + "/specs";
        public const string Create = Spaces.ByKey + "/specs";
        public const string ByKey = Spaces.ByKey + "/specs/{specKey}";
        public const string Phase = ByKey + "/phase";
        public const string Approvals = ByKey + "/approvals";
        public const string Decision = Approvals + "/{approvalId:guid}/decision";
        public const string Owner = ByKey + "/owner";
        public const string Requirements = ByKey + "/requirements";
        public const string RequirementOrder = Requirements + "/order";
        public const string Requirement = Requirements + "/{code}";
        public const string Tasks = ByKey + "/tasks";
        public const string Task = Tasks + "/{code}";
        public const string TaskStatus = Task + "/status";
        public const string Design = ByKey + "/design";
        public const string DesignVersions = Design + "/versions";
        public const string DesignVersion = DesignVersions + "/{number:int}";
        public const string Export = ByKey + "/export";
        public const string ExportFile = Export + "/{file}";

        public static string ListOf(string? space = null) => space is null ? List : $"{List}?space={Uri.EscapeDataString(space)}";

        public static string CreateIn(string spaceKey) => $"{Spaces.Of(spaceKey)}/specs";

        public static string Of(string spaceKey, string specKey) => $"{Spaces.Of(spaceKey)}/specs/{specKey}";

        public static string PhaseOf(string spaceKey, string specKey) => $"{Of(spaceKey, specKey)}/phase";

        public static string ApprovalsOf(string spaceKey, string specKey) => $"{Of(spaceKey, specKey)}/approvals";

        public static string DecisionOf(string spaceKey, string specKey, Guid approvalId) =>
            $"{ApprovalsOf(spaceKey, specKey)}/{approvalId}/decision";

        public static string OwnerOf(string spaceKey, string specKey) => $"{Of(spaceKey, specKey)}/owner";

        public static string RequirementsOf(string spaceKey, string specKey) => $"{Of(spaceKey, specKey)}/requirements";

        public static string RequirementOf(string spaceKey, string specKey, string code) => $"{RequirementsOf(spaceKey, specKey)}/{code}";

        public static string RequirementOrderOf(string spaceKey, string specKey) => $"{RequirementsOf(spaceKey, specKey)}/order";

        public static string TasksOf(string spaceKey, string specKey) => $"{Of(spaceKey, specKey)}/tasks";

        public static string TaskOf(string spaceKey, string specKey, string code) => $"{TasksOf(spaceKey, specKey)}/{code}";

        public static string TaskStatusOf(string spaceKey, string specKey, string code) => $"{TaskOf(spaceKey, specKey, code)}/status";

        public static string DesignOf(string spaceKey, string specKey) => $"{Of(spaceKey, specKey)}/design";

        public static string DesignVersionOf(string spaceKey, string specKey, int number) =>
            $"{DesignOf(spaceKey, specKey)}/versions/{number}";

        public static string ExportOf(string spaceKey, string specKey, string? file = null) =>
            file is null ? $"{Of(spaceKey, specKey)}/export" : $"{Of(spaceKey, specKey)}/export/{file}";
    }

    /// <summary>People search for pickers (approver, task assignee): who can see a space.</summary>
    public static class People
    {
        public const string Search = Prefix + "/people";

        public static string For(string space, string? query = null) =>
            query is null
                ? $"{Search}?space={Uri.EscapeDataString(space)}"
                : $"{Search}?space={Uri.EscapeDataString(space)}&query={Uri.EscapeDataString(query)}";
    }

    public static class Search
    {
        public const string Pages = Prefix + "/search";
        public const string Specs = Prefix + "/search/specs";

        public static string For(string q, string? space = null, int? limit = null) =>
            $"{Pages}?q={Uri.EscapeDataString(q)}"
            + (space is null ? "" : $"&space={Uri.EscapeDataString(space)}")
            + (limit is null ? "" : $"&limit={limit}");

        public static string SpecsFor(string q, string? space = null) =>
            $"{Specs}?q={Uri.EscapeDataString(q)}" + (space is null ? "" : $"&space={Uri.EscapeDataString(space)}");
    }

    /// <summary>Instance settings for an admin or the owner.</summary>
    public static class Comments
    {
        public const string ById = Prefix + "/comments/{commentId:guid}";
        public const string Resolve = ById + "/resolve";

        public static string Of(Guid commentId) => $"{Prefix}/comments/{commentId}";

        public static string ResolveOf(Guid commentId) => $"{Of(commentId)}/resolve";
    }

    public static class Backups
    {
        public const string List = Prefix + "/backups";
        public const string ById = List + "/{backupId:guid}";
        public const string Download = ById + "/download";
        public const string Restore = ById + "/restore";
        public const string Settings = List + "/settings";
        public const string Test = Settings + "/test";

        public static string DownloadOf(Guid backupId) => $"{List}/{backupId}/download";

        public static string RestoreOf(Guid backupId) => $"{List}/{backupId}/restore";
    }

    public static class Audit
    {
        public const string List = Prefix + "/audit";
        public const string Export = List + "/export";
    }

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
