using System.Globalization;
using System.Security.Claims;
using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Diagnostics;

namespace BlazorApp.Web.Logging;

/// <summary>Records user activity (sign-in/out, page visits, location) to the ActivityLogs table.</summary>
public interface IActivityLogger
{
    /// <summary>Queues one activity row built from the current request (user, IP, browser, session location).</summary>
    void Log(HttpContext ctx, ActivityType type, string? path = null, int? statusCode = null, string? details = null,
        string? userName = null, int? userId = null, string? email = null);
}

public sealed class ActivityLogger(DbLogQueue queue) : IActivityLogger
{
    /// <summary>Session cookie holding the location the browser reported once per session (status|lat|lon|accuracy).</summary>
    public const string LocationCookie = "CarLabApprovals.Loc";

    public void Log(HttpContext ctx, ActivityType type, string? path = null, int? statusCode = null, string? details = null,
        string? userName = null, int? userId = null, string? email = null)
        => queue.Enqueue(Build(ctx, type, path, statusCode, details, userName, userId, email));

    internal static ActivityLog Build(HttpContext ctx, ActivityType type, string? path, int? statusCode, string? details,
        string? userName, int? userId, string? email)
    {
        var user = ctx.User;
        var signedIn = user.Identity?.IsAuthenticated == true;
        var ua = ctx.Request.Headers.UserAgent.ToString();
        var parsed = UserAgentParser.Parse(ua);

        var row = new ActivityLog
        {
            TimestampUtc = DateTime.UtcNow,
            Type = type,
            UserId = userId ?? (signedIn && int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null),
            UserName = T(userName ?? (signedIn ? user.Identity!.Name : null), 250),
            Email = T(email ?? (signedIn ? user.FindFirstValue(ClaimTypes.Email) : null), 256),
            Path = T(path ?? ctx.Request.Path + ctx.Request.QueryString, 500),
            StatusCode = statusCode,
            IpAddress = ctx.Connection.RemoteIpAddress?.ToString(),
            Details = T(details, 1000),
            UserAgent = T(ua, 512),
            Browser = parsed.Browser,
            BrowserVersion = T(parsed.Version, 30),
            OperatingSystem = parsed.OperatingSystem,
            DeviceType = parsed.DeviceType,
            Language = T(ctx.Request.Headers.AcceptLanguage.ToString().Split(',')[0], 100)
        };

        // Location reported earlier in this browser session (see /activity/location).
        if (ctx.Request.Cookies.TryGetValue(LocationCookie, out var loc) && loc.Split('|') is { Length: 4 } p)
        {
            row.LocationStatus = T(p[0], 20);
            row.Latitude = decimal.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ? lat : null;
            row.Longitude = decimal.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) ? lon : null;
            row.AccuracyMeters = double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var acc) ? acc : null;
        }
        return row;
    }

    private static string? T(string? s, int max) => DatabaseLoggerProvider.Truncate(string.IsNullOrWhiteSpace(s) ? null : s, max);
}

/// <summary>What the browser sends once per session (wwwroot/js/activity.js).</summary>
public record LocationReport(string? Status, double? Latitude, double? Longitude, double? Accuracy,
    string? Screen, string? TimeZone, string? Path);

public record PageReport(string? Path);

public static class ActivityTrackingExtensions
{
    private static readonly string[] LocationStatuses = ["Granted", "Denied", "Unavailable", "Timeout", "Unsupported"];

    /// <summary>
    /// Logs every full page request (first load, refresh, static pages such as login, and redirects to sign-in).
    /// Place after UseAuthentication and before UseAuthorization so redirects (302) are recorded too.
    /// Navigation inside the interactive app does not reach the server as a request; the browser reports it to /activity/page.
    /// </summary>
    public static IApplicationBuilder UseActivityTracking(this IApplicationBuilder app) => app.Use(async (ctx, next) =>
    {
        await next();

        // Only real page requests: the browser's automatic /favicon.ico or image requests also end on the
        // (component) 404 page, but they don't ask for HTML.
        if (!HttpMethods.IsGet(ctx.Request.Method)
            || ctx.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is null
            || !ctx.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase)) return;

        // For a re-executed 404 page, record the address the user actually asked for.
        var original = ctx.Features.Get<IStatusCodeReExecuteFeature>();
        var path = original is null ? null : original.OriginalPath + original.OriginalQueryString;
        ctx.RequestServices.GetRequiredService<IActivityLogger>()
            .Log(ctx, ActivityType.PageVisit, path, ctx.Response.StatusCode);
    });

    public static IEndpointRouteBuilder MapActivityEndpoints(this IEndpointRouteBuilder app)
    {
        // Browser location, asked once per session after sign-in. Stored as its own row and kept in a
        // session cookie so every later page-visit row carries it.
        app.MapPost("/activity/location", (LocationReport r, HttpContext ctx, IActivityLogger activity) =>
        {
            var status = LocationStatuses.FirstOrDefault(s => string.Equals(s, r.Status, StringComparison.OrdinalIgnoreCase));
            if (status is null) return Results.BadRequest();

            var granted = status == "Granted"
                && r.Latitude is >= -90 and <= 90 && r.Longitude is >= -180 and <= 180 && r.Accuracy is null or >= 0;
            if (status == "Granted" && !granted) return Results.BadRequest();

            var cookie = granted
                ? string.Join('|', status,
                    Math.Round(r.Latitude!.Value, 6).ToString(CultureInfo.InvariantCulture),
                    Math.Round(r.Longitude!.Value, 6).ToString(CultureInfo.InvariantCulture),
                    Math.Round(r.Accuracy ?? 0, 1).ToString(CultureInfo.InvariantCulture))
                : $"{status}|||";
            ctx.Response.Cookies.Append(ActivityLogger.LocationCookie, cookie, new CookieOptions
            {
                HttpOnly = true, IsEssential = true, SameSite = SameSiteMode.Lax, Secure = ctx.Request.IsHttps
            });
            var row = ActivityLogger.Build(ctx, ActivityType.Location, Clean(r.Path), null, null, null, null, null);
            row.LocationStatus = status;
            row.Latitude = granted ? (decimal)Math.Round(r.Latitude!.Value, 6) : null;
            row.Longitude = granted ? (decimal)Math.Round(r.Longitude!.Value, 6) : null;
            row.AccuracyMeters = granted && r.Accuracy is double a ? Math.Round(a, 1) : null;
            row.ScreenSize = Short(r.Screen, 20);
            row.TimeZone = Short(r.TimeZone, 64);
            ctx.RequestServices.GetRequiredService<DbLogQueue>().Enqueue(row);
            return Results.NoContent();
        }).RequireAuthorization();

        // Page changes inside the interactive app (no server request happens for those).
        app.MapPost("/activity/page", (PageReport r, HttpContext ctx, IActivityLogger activity) =>
        {
            var path = Clean(r.Path);
            if (path is null) return Results.BadRequest();
            activity.Log(ctx, ActivityType.PageVisit, path);
            return Results.NoContent();
        }).RequireAuthorization();

        return app;
    }

    /// <summary>Only a local path is accepted (it is stored, never followed).</summary>
    private static string? Clean(string? path) =>
        string.IsNullOrEmpty(path) || !path.StartsWith('/') || path.StartsWith("//") ? null : Short(path, 500);

    private static string? Short(string? s, int max) => DatabaseLoggerProvider.Truncate(string.IsNullOrWhiteSpace(s) ? null : s.Trim(), max);
}
