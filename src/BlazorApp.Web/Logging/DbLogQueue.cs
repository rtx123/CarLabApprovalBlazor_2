using System.Threading.Channels;
using BlazorApp.Domain.Entities;
using BlazorApp.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Web.Logging;

/// <summary>
/// In-memory queue between the code that produces log rows (logger provider, activity logger) and the
/// background writer, so requests never wait for the database. Bounded: under extreme load the oldest
/// pending rows are dropped rather than slowing the app down.
/// </summary>
public sealed class DbLogQueue
{
    private readonly Channel<object> _channel = Channel.CreateBounded<object>(
        new BoundedChannelOptions(20_000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public void Enqueue(AppLog row) => _channel.Writer.TryWrite(row);
    public void Enqueue(ActivityLog row) => _channel.Writer.TryWrite(row);

    internal ChannelReader<object> Reader => _channel.Reader;
    internal void Complete() => _channel.Writer.TryComplete();
}

/// <summary>Drains <see cref="DbLogQueue"/> in batches into AppLogs / ActivityLogs.</summary>
public sealed class DbLogWriter(DbLogQueue queue, IDbContextFactory<AppDbContext> dbFactory) : BackgroundService
{
    private const int MaxBatch = 200;

    /// <summary>True while the writer is saving, so the logger provider ignores the logs that saving itself produces.</summary>
    internal static readonly AsyncLocal<bool> Writing = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reader = queue.Reader;
        try
        {
            while (await reader.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(500, stoppingToken);   // let a few rows gather: one INSERT batch instead of many
                await WriteBatchAsync(reader);
            }
        }
        catch (OperationCanceledException) { /* shutting down; flushed in StopAsync */ }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        queue.Complete();
        await base.StopAsync(cancellationToken);
        // Write whatever is still queued so the last entries before shutdown are kept.
        while (queue.Reader.TryPeek(out _))
            await WriteBatchAsync(queue.Reader);
    }

    private async Task WriteBatchAsync(ChannelReader<object> reader)
    {
        var batch = new List<object>(MaxBatch);
        while (batch.Count < MaxBatch && reader.TryRead(out var row)) batch.Add(row);
        if (batch.Count == 0) return;

        Writing.Value = true;
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            db.AddRange(batch);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Never log this through ILogger: it would be queued and fail again.
            Console.Error.WriteLine($"[DbLogWriter] Could not write {batch.Count} log row(s): {ex.GetBaseException().Message}");
        }
        finally { Writing.Value = false; }
    }
}
