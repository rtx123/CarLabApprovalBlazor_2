using BlazorApp.Domain.Entities;
using BlazorApp.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Web.Logging;

/// <summary>
/// Development only (setting <c>Dev:DemoOnlineUsers</c>): shows some of the active users in the database as
/// "online now", so the dashboard and the logs page have live data without opening many browsers.
/// Every few seconds one of them moves to another page, opens or closes a tab, or leaves while another arrives.
/// Nothing is written to the database; real connections are tracked as usual alongside.
/// </summary>
public sealed class DemoOnlineUsers(
    OnlineUsersTracker tracker, IDbContextFactory<AppDbContext> dbFactory, ILogger<DemoOnlineUsers> logger) : BackgroundService
{
    private const int OnlineAtOnce = 8;
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(12);

    private sealed record DemoUser(int Id, string UserName, string Email, string[] Pages);
    private sealed class Tab { public required string Id; public required DemoUser User; }

    private readonly Random _rnd = new();
    private readonly List<Tab> _tabs = [];
    private int _nextTab;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        List<DemoUser> users;
        try
        {
            users = await LoadUsersAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Demo online users: could not read the users table");
            return;
        }
        if (users.Count == 0) return;

        var online = users.OrderBy(_ => _rnd.Next()).Take(Math.Min(OnlineAtOnce, users.Count)).ToList();
        var now = DateTime.UtcNow;
        foreach (var u in online)
        {
            Open(u, now.AddMinutes(-_rnd.Next(3, 120)), now.AddSeconds(-_rnd.Next(5, 600)));
            if (_rnd.NextDouble() < 0.25) Open(u, now.AddMinutes(-_rnd.Next(1, 30)), now.AddSeconds(-_rnd.Next(5, 300)));
        }
        logger.LogInformation("Demo online users: showing {Count} of {Total} active users as online (Dev:DemoOnlineUsers)",
            online.Count, users.Count);

        try
        {
            using var timer = new PeriodicTimer(Step);
            while (await timer.WaitForNextTickAsync(ct)) Change(users);
        }
        catch (OperationCanceledException) { }
        finally
        {
            foreach (var t in _tabs) tracker.Disconnect(t.Id);
            _tabs.Clear();
        }
    }

    private async Task<List<DemoUser>> LoadUsersAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Users.AsNoTracking().Where(u => u.IsActive)
            .Select(u => new { u.Id, u.UserName, u.Email, Roles = u.Roles.Select(r => r.Role!.Name).ToList() })
            .ToListAsync(ct);

        return rows.Select(u =>
        {
            // Only pages the user may open, weighted towards the dashboard and the requests list.
            var pages = new List<string> { "/", "/", "/requests", "/requests", "/requests" };
            if (u.Roles.Any(r => RoleNames.LogsAccess.Split(',').Contains(r))) pages.Add("/logs");
            if (u.Roles.Any(r => RoleNames.UsersAccess.Split(',').Contains(r))) pages.Add("/users");
            if (u.Roles.Any(r => RoleNames.GeneralSearchAccess.Split(',').Contains(r))) pages.Add("/historical");
            return new DemoUser(u.Id, u.UserName, u.Email, [.. pages]);
        }).ToList();
    }

    private void Open(DemoUser u, DateTime connectedUtc, DateTime lastActivityUtc)
    {
        var tab = new Tab { Id = $"demo-{u.Id}-{++_nextTab}", User = u };
        _tabs.Add(tab);
        tracker.ConnectDemo(tab.Id, u.Id, u.UserName, u.Email, Pick(u.Pages), connectedUtc, lastActivityUtc);
    }

    private void Close(Tab tab)
    {
        _tabs.Remove(tab);
        tracker.Disconnect(tab.Id);
    }

    private void Change(List<DemoUser> users)
    {
        var roll = _rnd.NextDouble();
        var onlineIds = _tabs.Select(t => t.User.Id).ToHashSet();
        var away = users.Where(u => !onlineIds.Contains(u.Id)).ToList();

        if (_tabs.Count == 0 || roll < 0.60)
        {
            if (_tabs.Count == 0) { if (away.Count > 0) Open(Pick(away), DateTime.UtcNow, DateTime.UtcNow); return; }
            var tab = Pick(_tabs);                                           // moves to another page
            tracker.Navigated(tab.Id, Pick(tab.User.Pages));
        }
        else if (roll < 0.75)
        {
            tracker.Touch(Pick(_tabs).Id);                                  // clicks around on the same page
        }
        else if (roll < 0.90 && away.Count > 0)
        {
            var leaving = Pick(_tabs).User;                                 // one leaves, another arrives
            foreach (var t in _tabs.Where(t => t.User.Id == leaving.Id).ToList()) Close(t);
            Open(Pick(away), DateTime.UtcNow, DateTime.UtcNow);
        }
        else
        {
            var u = Pick(_tabs).User;                                       // opens or closes a second tab
            var theirs = _tabs.Where(t => t.User.Id == u.Id).ToList();
            if (theirs.Count > 1) Close(theirs[^1]);
            else Open(u, DateTime.UtcNow, DateTime.UtcNow);
        }
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[_rnd.Next(items.Count)];
}
