using BlazorApp.Domain.Enums;

namespace BlazorApp.Domain.Entities;

/// <summary>One approve/reject action by a user (replaces the legacy userId+100/+200 status code).</summary>
public class ApprovalDecision
{
    public long Id { get; set; }

    public int CarLabRequestId { get; set; }
    public CarLabRequest? CarLabRequest { get; set; }

    public int UserId { get; set; }
    public AppUser? User { get; set; }

    public ApprovalDecisionType Decision { get; set; }
    public string? Notes { get; set; }
    public DateTime DecidedUtc { get; set; } = DateTime.UtcNow;
}
