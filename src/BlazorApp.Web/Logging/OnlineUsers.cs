using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace BlazorApp.Web.Logging;

/// <summary>A signed-in user with the site open now, over all of their open tabs.</summary>
public sealed record OnlineUser(
    int UserId, string? UserName, string? Email, int Tabs,
    DateTime ConnectedUtc, DateTime LastActivityUtc, IReadOnlyList<string> Pages);

/// <summary>
/// Who has the site open right now: one entry per open Blazor connection (browser tab), kept in memory.
/// Counts this server only; with several servers behind a load balancer each sees its own users.
/// </summary>
public sealed class OnlineUsersTracker
{
    private sealed class Connection
    {
        public int UserId;
        public string? UserName, Email, Page;
        public DateTime ConnectedUtc, LastActivityUtc;
    }

    private readonly ConcurrentDictionary<string, Connection> _connections = new();

    /// <summary>Raised when someone connects, disconnects or moves to another page.</summary>
    public event Action? Changed;

    internal void Connect(string circuitId, ClaimsPrincipal user, string page)
    {
        if (user.Identity?.IsAuthenticated != true
            || !int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return;
        var now = DateTime.UtcNow;
        _connections[circuitId] = new Connection
        {
            UserId = id, UserName = user.Identity.Name, Email = user.FindFirstValue(ClaimTypes.Email),
            Page = page, ConnectedUtc = now, LastActivityUtc = now
        };
        Changed?.Invoke();
    }

    /// <summary>Development only: an invented connection for a user who isn't really here (see <see cref="DemoOnlineUsers"/>).</summary>
    internal void ConnectDemo(string connectionId, int userId, string userName, string email, string page,
        DateTime connectedUtc, DateTime lastActivityUtc)
    {
        _connections[connectionId] = new Connection
        {
            UserId = userId, UserName = userName, Email = email,
            Page = page, ConnectedUtc = connectedUtc, LastActivityUtc = lastActivityUtc
        };
        Changed?.Invoke();
    }

    internal void Disconnect(string circuitId)
    {
        if (_connections.TryRemove(circuitId, out _)) Changed?.Invoke();
    }

    internal void Touch(string circuitId)
    {
        if (_connections.TryGetValue(circuitId, out var c)) c.LastActivityUtc = DateTime.UtcNow;
    }

    internal void Navigated(string circuitId, string page)
    {
        if (!_connections.TryGetValue(circuitId, out var c)) return;
        c.Page = page;
        c.LastActivityUtc = DateTime.UtcNow;
        Changed?.Invoke();
    }

    public IReadOnlyList<OnlineUser> Snapshot() => _connections.Values
        .GroupBy(c => c.UserId)
        .Select(g => new OnlineUser(g.Key, g.First().UserName, g.First().Email, g.Count(),
            g.Min(c => c.ConnectedUtc), g.Max(c => c.LastActivityUtc),
            g.Select(c => c.Page ?? "/").Distinct().Order().ToList()))
        .OrderByDescending(u => u.LastActivityUtc)
        .ToList();
}

/// <summary>Feeds <see cref="OnlineUsersTracker"/> from each circuit (one per browser tab).</summary>
public sealed class OnlineUsersCircuitHandler(
    OnlineUsersTracker tracker, AuthenticationStateProvider auth, NavigationManager nav) : CircuitHandler, IDisposable
{
    private string? _circuitId;

    public override async Task OnConnectionUpAsync(Circuit circuit, CancellationToken ct)
    {
        _circuitId = circuit.Id;
        try
        {
            var user = (await auth.GetAuthenticationStateAsync()).User;
            tracker.Connect(circuit.Id, user, CurrentPage());
            nav.LocationChanged -= OnLocationChanged;
            nav.LocationChanged += OnLocationChanged;
        }
        catch (InvalidOperationException) { }   // auth state or navigation not ready; the next connection retries
    }

    /// <summary>A tab that lost its connection (closed, network gone) is no longer counted.</summary>
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken ct)
    {
        tracker.Disconnect(circuit.Id);
        return Task.CompletedTask;
    }

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken ct)
    {
        tracker.Disconnect(circuit.Id);
        return Task.CompletedTask;
    }

    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next) => context =>
    {
        if (_circuitId is not null) tracker.Touch(_circuitId);
        return next(context);
    };

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (_circuitId is not null) tracker.Navigated(_circuitId, CurrentPage());
    }

    private string CurrentPage()
    {
        var path = "/" + nav.ToBaseRelativePath(nav.Uri);
        var q = path.IndexOfAny(['?', '#']);
        return q >= 0 ? path[..q] : path;
    }

    public void Dispose() => nav.LocationChanged -= OnLocationChanged;
}
