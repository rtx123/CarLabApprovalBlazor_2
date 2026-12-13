namespace BlazorApp.Domain.Entities;

/// <summary>Header data printed on the inspection certificate, one row per request (table InspectionResultHeaders).
/// Shares its key with <see cref="CarLabRequest"/>; any null field falls back to the request's own value when rendering.</summary>
public class InspectionResultHeader
{
    public int CarLabRequestId { get; set; }

    public string? ApplicationNo { get; set; }
    public short? ApplicationYear { get; set; }
    public DateOnly? CustomsLetterDate { get; set; }
    public DateOnly? ApplicationDate { get; set; }
    public string? SadadBillNo { get; set; }
    public string? OwnerName { get; set; }
    public short? ProdYear { get; set; }
    public string? ChassisNo { get; set; }
    public string? ColorName { get; set; }
    public string? ConformityCarNo { get; set; }
    public string? BrandName { get; set; }
    public string? ModelName { get; set; }
    public DateOnly? ConformityCarDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string? CarType { get; set; }

    /// <summary>Damage type code from the customs system (REFUSE_TYPE): 1 Police, 2 Limousine, 3 Flooded,
    /// 4 Armored, 5 Crashed, 6 Modified, 7 Salvage, 8 Other. Null when not recorded.</summary>
    public int? RefuseType { get; set; }

    /// <summary>Free-text remark on the vehicle's defects (DEFECT_TYPE_REMARK), printed in the condition notes box.</summary>
    public string? DefectTypeRemark { get; set; }
}
