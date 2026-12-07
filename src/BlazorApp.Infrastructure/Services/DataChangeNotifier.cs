namespace BlazorApp.Infrastructure.Services;

/// <summary>
/// Tells open pages (every user's circuit) that request data changed inside this app, so they can reload at once
/// instead of waiting for their next timed refresh. Singleton: one instance shared by all circuits.
/// Changes made outside the app (rows written straight into the database) do not pass through here; pages that
/// must see those also poll.
/// </summary>
public sealed class DataChangeNotifier
{
    /// <summary>Raised after approvals/rejections are saved, on the thread that saved them.</summary>
    public event Action? RequestsChanged;

    public void NotifyRequestsChanged() => RequestsChanged?.Invoke();
}
