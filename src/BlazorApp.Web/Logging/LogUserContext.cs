using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace BlazorApp.Web.Logging;

/// <summary>
/// The signed-in user for log entries written inside an interactive circuit (clicks, renders), where there is
/// no HTTP request to read the user from. Set for the duration of each incoming circuit activity.
/// </summary>
public static class LogUserContext
{
    internal sealed record LogUser(int? Id, string? Name);
    internal static readonly AsyncLocal<LogUser?> Current = new();
}

/// <summary>Puts the circuit's user into <see cref="LogUserContext"/> while each UI event is handled.</summary>
public sealed class UserLogCircuitHandler(AuthenticationStateProvider auth) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next) => async context =>
    {
        try
        {
            var user = (await auth.GetAuthenticationStateAsync()).User;
            LogUserContext.Current.Value = user.Identity?.IsAuthenticated == true
                ? new LogUserContext.LogUser(
                    int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null,
                    user.Identity.Name)
                : null;
        }
        catch (InvalidOperationException) { LogUserContext.Current.Value = null; }   // auth state not ready yet

        try { await next(context); }
        finally { LogUserContext.Current.Value = null; }
    };
}
