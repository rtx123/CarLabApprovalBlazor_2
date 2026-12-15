using BlazorApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Infrastructure.Services;

/// <summary>Settings kept in the AppSettings table; a missing row or an unreachable database uses the default passed by the caller.</summary>
public interface IAppSettingsService
{
    Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken ct = default);
    Task<string?> GetStringAsync(string key, string? fallback = null, CancellationToken ct = default);
}

public class AppSettingsService(IDbContextFactory<AppDbContext> dbFactory) : IAppSettingsService
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);
    private readonly Lock gate = new();
    private Dictionary<string, string?>? cache;
    private DateTime loadedUtc;

    public async Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken ct = default)
    {
        var all = await LoadAsync(ct);
        if (all is not null && all.TryGetValue(key, out var v) && bool.TryParse(v, out var b)) return b;
        return fallback;
    }

    public async Task<string?> GetStringAsync(string key, string? fallback = null, CancellationToken ct = default)
    {
        var all = await LoadAsync(ct);
        return all is not null && all.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;
    }

    private async Task<Dictionary<string, string?>?> LoadAsync(CancellationToken ct)
    {
        lock (gate)
            if (cache is not null && DateTime.UtcNow - loadedUtc < CacheFor) return cache;
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var loaded = await db.AppSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
            lock (gate) { cache = loaded; loadedUtc = DateTime.UtcNow; }
            return loaded;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Table not created yet or database briefly unreachable: use the last good copy, else the default.
            lock (gate) { loadedUtc = DateTime.UtcNow - CacheFor + TimeSpan.FromSeconds(5); return cache; }
        }
    }
}
