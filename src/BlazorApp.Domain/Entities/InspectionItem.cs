using BlazorApp.Domain.Enums;

namespace BlazorApp.Domain.Entities;

/// <summary>One line of the lab inspection checklist (catalog, seeded by migration).</summary>
public class InspectionItem
{
    public int Id { get; set; }
    public InspectionSection Section { get; set; }
    public int SortOrder { get; set; }
    public required string NameAr { get; set; }
    public required string NameEn { get; set; }

    /// <summary>Warning lamps are also checked for an audible and a visual signal.</summary>
    public bool HasSignalModes { get; set; }

    /// <summary>Set for items that only apply to one vehicle class (tyre speed ratings).</summary>
    public VehicleCategory? AppliesTo { get; set; }
}
