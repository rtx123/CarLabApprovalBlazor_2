namespace BlazorApp.Domain.Entities;

/// <summary>
/// One application log entry (information, warning, error...) written by the database logger provider.
/// Filled from ILogger calls anywhere in the app, including unhandled exceptions.
/// </summary>
public class AppLog
{
    public long Id { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Trace, Debug, Information, Warning, Error or Critical.</summary>
    public string Level { get; set; } = "";
    /// <summary>Logger category, usually the class that wrote the entry.</summary>
    public string Category { get; set; } = "";
    public int EventId { get; set; }
    public string? EventName { get; set; }
    public string Message { get; set; } = "";
    /// <summary>Full exception text (type, message, stack trace, inner exceptions).</summary>
    public string? Exception { get; set; }

    // Request context, when the entry was written during an HTTP request.
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public string? RequestMethod { get; set; }
    public string? RequestPath { get; set; }
    public string? IpAddress { get; set; }
    public string? TraceId { get; set; }
    public string? MachineName { get; set; }
}
