namespace BlazorApp.Domain.Entities;

/// <summary>A named role (Roles table). Users get roles through <see cref="UserRole"/>, so one user can hold many.</summary>
public class Role
{
    public int Id { get; set; }

    /// <summary>Unique code name, e.g. "Approval". See <see cref="RoleNames"/>.</summary>
    public required string Name { get; set; }
    public required string NameAr { get; set; }
    public string? NameEn { get; set; }

    /// <summary>Holders of this role may approve / reject requests in their authorized branches.</summary>
    public bool CanApprove { get; set; }

    public ICollection<UserRole> Users { get; set; } = [];
}

/// <summary>Built-in role names (seeded into the Roles table).</summary>
public static class RoleNames
{
    public const string Viewer = "Viewer";
    /// <summary>May approve / reject requests in the user's authorized branches.</summary>
    public const string Approval = "Approval";
    /// <summary>Manages the logs page: sees every logs tab. No approval rights.</summary>
    public const string LogManager = "LogManager";
    /// <summary>Sub-roles: each opens one tab of the logs page (and the page itself).</summary>
    public const string LogUserMap = "LogUserMap";
    public const string LogUserActivity = "LogUserActivity";
    public const string LogAppLogs = "LogAppLogs";
    public const string LogWorkerLogs = "LogWorkerLogs";
    public const string LogActiveUsers = "LogActiveUsers";

    // Roles that see each tab of the logs page (comma lists for IsInRole checks).
    public const string LogsMapAccess = LogManager + "," + LogUserMap;
    public const string LogsActivityAccess = LogManager + "," + LogUserActivity;
    public const string LogsAppAccess = LogManager + "," + LogAppLogs;
    public const string LogsWorkerAccess = LogManager + "," + LogWorkerLogs;
    public const string LogsOnlineAccess = LogManager + "," + LogActiveUsers;

    /// <summary>Roles that may open the logs page at all (the manager or any tab sub-role).</summary>
    public const string LogsAccess = LogManager + "," + LogUserMap + "," + LogUserActivity + "," + LogAppLogs + "," + LogWorkerLogs + "," + LogActiveUsers;

    /// <summary>May add users and grant roles / branches on the users page; no approval rights.</summary>
    public const string UserAdmin = "UserAdmin";

    /// <summary>Roles that may open the users page.</summary>
    public const string UsersAccess = UserAdmin;

    /// <summary>Sees the users statistics section of the dashboard; no approval rights.</summary>
    public const string UserStatsViewer = "UserStatsViewer";

    /// <summary>Manages the dashboard: sees every optional dashboard section. No approval rights.</summary>
    public const string DashboardManager = "DashboardManager";

    /// <summary>Roles that see the users section of the dashboard (the manager or the sub-role).</summary>
    public const string UserStatsAccess = DashboardManager + "," + UserStatsViewer;

    /// <summary>May open the General Search page (historical Oracle requests and their certificates); no approval rights.</summary>
    public const string GeneralSearch = "GeneralSearch";

    /// <summary>Role that may open the General Search page (only this role).</summary>
    public const string GeneralSearchAccess = GeneralSearch;
}

/// <summary>One main category of roles; a category may have a parent role that covers its sub-roles.</summary>
public sealed record RoleCategoryDef(string TitleKey, string Icon, string[] Names, string? Parent = null, string[]? Subs = null);

/// <summary>The fixed role catalog: main categories and their roles / sub-roles (used by the users page).</summary>
public static class RoleCatalog
{
    public static readonly IReadOnlyList<RoleCategoryDef> Categories =
    [
        new("RoleCatApprovals", "FactCheck", [RoleNames.Viewer, RoleNames.Approval]),
        new("RoleCatLogs", "Article",
            [RoleNames.LogManager, RoleNames.LogUserMap, RoleNames.LogUserActivity, RoleNames.LogAppLogs, RoleNames.LogWorkerLogs, RoleNames.LogActiveUsers],
            RoleNames.LogManager,
            [RoleNames.LogUserMap, RoleNames.LogUserActivity, RoleNames.LogAppLogs, RoleNames.LogWorkerLogs, RoleNames.LogActiveUsers]),
        new("RoleCatDashboard", "Dashboard", [RoleNames.DashboardManager, RoleNames.UserStatsViewer],
            RoleNames.DashboardManager, [RoleNames.UserStatsViewer]),
        new("RoleCatUsers", "Group", [RoleNames.UserAdmin]),
        new("RoleCatSearch", "Search", [RoleNames.GeneralSearch]),
    ];
}
