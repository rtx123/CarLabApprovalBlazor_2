using BlazorApp.Domain.Enums;

namespace BlazorApp.Domain.Entities;

/// <summary>
/// User activity audit row: sign-in / sign-out / failed sign-in / page visit / location capture,
/// with the user, browser and (when the user allowed it) the browser's GPS location.
/// </summary>
public class ActivityLog
{
    public long Id { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public ActivityType Type { get; set; }

    // User
    public int? UserId { get; set; }
    /// <summary>Signed-in user name, or the name typed on a failed sign-in.</summary>
    public string? UserName { get; set; }
    public string? Email { get; set; }

    // Request
    public string? Path { get; set; }
    public int? StatusCode { get; set; }
    public string? IpAddress { get; set; }
    /// <summary>Extra detail, e.g. why a sign-in failed.</summary>
    public string? Details { get; set; }

    // Browser
    public string? UserAgent { get; set; }
    public string? Browser { get; set; }
    public string? BrowserVersion { get; set; }
    public string? OperatingSystem { get; set; }
    /// <summary>Desktop, Mobile or Tablet.</summary>
    public string? DeviceType { get; set; }
    public string? Language { get; set; }
    /// <summary>Screen size in CSS pixels, e.g. 1920x1080 (sent by the browser with the location).</summary>
    public string? ScreenSize { get; set; }
    /// <summary>IANA time zone reported by the browser, e.g. Asia/Riyadh.</summary>
    public string? TimeZone { get; set; }

    // Location (browser geolocation, only with the user's permission)
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    /// <summary>Granted, Denied, Unavailable, Timeout, Unsupported; null = not asked yet in this session.</summary>
    public string? LocationStatus { get; set; }
    /// <summary>Google Maps link for the coordinates (computed column).</summary>
    public string? MapUrl { get; private set; }
}
