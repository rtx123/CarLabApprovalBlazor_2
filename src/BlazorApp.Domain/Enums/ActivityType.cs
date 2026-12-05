namespace BlazorApp.Domain.Enums;

/// <summary>What a user did; stored as text in ActivityLogs.Type.</summary>
public enum ActivityType
{
    PageVisit = 1,
    SignIn = 2,
    SignInFailed = 3,
    SignOut = 4,
    /// <summary>The browser reported (or refused) its location for this session.</summary>
    Location = 5
}
