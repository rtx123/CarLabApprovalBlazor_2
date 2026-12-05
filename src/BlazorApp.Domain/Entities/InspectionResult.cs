namespace BlazorApp.Domain.Entities;

/// <summary>The lab's finding for one checklist item of one request. No row = not inspected / not applicable.</summary>
public class InspectionResult
{
    public int CarLabRequestId { get; set; }
    public CarLabRequest? CarLabRequest { get; set; }

    public int InspectionItemId { get; set; }
    public InspectionItem? InspectionItem { get; set; }

    public bool Passed { get; set; }

    /// <summary>Warning lamps only: audible signal works.</summary>
    public bool? AudibleOk { get; set; }
    /// <summary>Warning lamps only: visual signal works.</summary>
    public bool? VisualOk { get; set; }
}
