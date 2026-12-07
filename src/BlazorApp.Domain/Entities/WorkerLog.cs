namespace BlazorApp.Domain.Entities;

/// <summary>
/// One run of a background job, written by a worker outside this application into dbo.WorkerLog.
/// This app only reads it.
/// </summary>
public class WorkerLog
{
    public long Id { get; set; }
    public string JobName { get; set; } = "";
    public DateTime StartedUtc { get; set; }
    public DateTime FinishedUtc { get; set; }
    public bool Success { get; set; }
    public int? RowsRead { get; set; }
    public int? RowsInserted { get; set; }
    public int? RowsUpdated { get; set; }
    public int? RowsDeleted { get; set; }
    public string? ErrorMessage { get; set; }
}
