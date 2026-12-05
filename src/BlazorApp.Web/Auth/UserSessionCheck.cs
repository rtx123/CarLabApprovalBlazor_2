using System.Security.Claims;
using BlazorApp.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BlazorApp.Web.Auth;

/// <summary>What the database currently says about a signed-in user.</summary>
public sealed record SessionUser(int Id, string UserName, string Email, IReadOnlyList<string> Roles);

/// <summary>
/// Keeps sign-ins in step with the Users table: a deactivated or deleted user loses their session, and
/// role changes made on the users page apply without signing in again.
/// Checked on every request through the cookie (<see cref="ValidatePrincipalAsync"/>) and every minute
/// on open Blazor circuits (<see cref="UserRevalidatingAuthStateProvider"/>).
/// </summary>
public sealed class UserSessionCheck(IDbContextFactory<AppDbContext> dbFactory, IMemoryCache cache)
{
    /// <summary>Short cache so a page with many requests reads the user once; changes apply within this time.</summary>
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(15);

    /// <summary>The active user with their roles, or null when they are inactive or no longer exist.</summary>
    public async Task<SessionUser?> GetActiveAsync(int userId, CancellationToken ct = default)
    {
        var key = $"session-user:{userId}";
        if (cache.TryGetValue(key, out SessionUser? hit)) return hit;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => new SessionUser(u.Id, u.UserName, u.Email,
                u.Roles.Select(r => r.Role!.Name).OrderBy(n => n).ToList()))
            .FirstOrDefaultAsync(ct);

        cache.Set(key, user, CacheFor);   // null is cached too: a deactivated user is not re-read on every request
        return user;
    }

    public static int? UserId(ClaimsPrincipal? p) =>
        int.TryParse(p?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

    /// <summary>The principal stored in the auth cookie (also used by the login page).</summary>
    public static ClaimsPrincipal CreatePrincipal(int id, string userName, string email, IEnumerable<string> roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, id.ToString()),
            new(ClaimTypes.Name, userName),
            new(ClaimTypes.Email, email)
        };
        // One claim per role (for display / [Authorize(Roles = ...)]); approvals are still re-checked against the DB.
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    /// <summary>True when the principal's name, e-mail and roles still match the database.</summary>
    public static bool Matches(ClaimsPrincipal p, SessionUser u) =>
        p.FindFirst(ClaimTypes.Name)?.Value == u.UserName
        && p.FindFirst(ClaimTypes.Email)?.Value == u.Email
        && p.FindAll(ClaimTypes.Role).Select(c => c.Value).Order().SequenceEqual(u.Roles);

    /// <summary>Cookie event: sign out users who were deactivated or deleted, refresh changed roles.</summary>
    public static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext ctx)
    {
        var http = ctx.HttpContext;
        var logger = http.RequestServices.GetRequiredService<ILogger<UserSessionCheck>>();
        var id = UserId(ctx.Principal);
        var user = id is int uid
            ? await http.RequestServices.GetRequiredService<UserSessionCheck>().GetActiveAsync(uid, http.RequestAborted)
            : null;

        if (user is null)
        {
            logger.LogWarning("Session ended for user id {UserId}: the account is inactive or no longer exists", id);
            ctx.RejectPrincipal();
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        if (!Matches(ctx.Principal!, user))
        {
            logger.LogInformation("Refreshed the session of user id {UserId} after a change to their account: roles now [{Roles}]",
                user.Id, string.Join(",", user.Roles));
            ctx.ReplacePrincipal(CreatePrincipal(user.Id, user.UserName, user.Email, user.Roles));
            ctx.ShouldRenew = true;
        }
    }
}

/// <summary>
/// Open Blazor circuits don't send the cookie again, so re-check the user every minute. When the account was
/// deactivated or its roles changed, the circuit becomes signed-out; the protected page then reloads through
/// the login page, where the cookie check above signs the user out or refreshes their roles.
/// </summary>
public sealed class UserRevalidatingAuthStateProvider(ILoggerFactory loggerFactory, UserSessionCheck check)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state, CancellationToken ct)
    {
        if (UserSessionCheck.UserId(state.User) is not int id) return false;
        var user = await check.GetActiveAsync(id, ct);
        return user is not null && UserSessionCheck.Matches(state.User, user);
    }
}
