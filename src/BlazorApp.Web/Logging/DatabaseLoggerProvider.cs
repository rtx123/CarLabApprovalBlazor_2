using System.Security.Claims;
using BlazorApp.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace BlazorApp.Web.Logging;

/// <summary>
/// ILogger provider that stores entries in the AppLogs table. Levels are configured like any provider,
/// under "Logging:Database:LogLevel" in appsettings.json.
/// </summary>
[ProviderAlias("Database")]
public sealed class DatabaseLoggerProvider(DbLogQueue queue, IHttpContextAccessor http) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new DatabaseLogger(categoryName, queue, http);
    public void Dispose() { }

    private sealed class DatabaseLogger(string category, DbLogQueue queue, IHttpContextAccessor http) : ILogger
    {
        // EF Core logs every command it runs, including the ones that write these logs: keep only its problems.
        private readonly bool _isEf = category.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) =>
            logLevel != LogLevel.None && (!_isEf || logLevel >= LogLevel.Warning);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel) || DbLogWriter.Writing.Value) return;

            var row = new AppLog
            {
                TimestampUtc = DateTime.UtcNow,
                Level = logLevel.ToString(),
                Category = Truncate(category, 300)!,
                EventId = eventId.Id,
                EventName = Truncate(eventId.Name, 200),
                Message = formatter(state, exception),
                Exception = exception?.ToString(),
                MachineName = Truncate(Environment.MachineName, 100)
            };

            try
            {
                // Only set during an HTTP request (not inside an interactive circuit).
                if (http.HttpContext is { } ctx)
                {
                    var user = ctx.User;
                    if (user.Identity?.IsAuthenticated == true)
                    {
                        row.UserName = Truncate(user.Identity.Name, 250);
                        row.UserId = int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
                    }
                    row.RequestMethod = ctx.Request.Method;
                    row.RequestPath = Truncate(ctx.Request.Path + ctx.Request.QueryString, 500);
                    row.IpAddress = ctx.Connection.RemoteIpAddress?.ToString();
                    row.TraceId = ctx.TraceIdentifier;
                }
            }
            catch (ObjectDisposedException) { /* request already finished */ }

            // Inside an interactive circuit there is no request: use the circuit's user (see UserLogCircuitHandler).
            if (row.UserId is null && LogUserContext.Current.Value is { } circuitUser)
            {
                row.UserId = circuitUser.Id;
                row.UserName = Truncate(circuitUser.Name, 250);
            }

            queue.Enqueue(row);
        }
    }

    internal static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..max];
}
