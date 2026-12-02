namespace BlazorApp.Domain.Entities;

/// <summary>GSO car compliance record (legacy GsoCarCcr), core fields.</summary>
public class VehicleCcr
{
    public long Id { get; set; }
    public string? CcrNo { get; set; }
    public string? CcrIssueDate { get; set; }
    public required string Vin { get; set; }
    public string? ModelYear { get; set; }

    public string? ManufacturerNameEn { get; set; }
    public string? ManufacturerNameAr { get; set; }
    public string? BrandNameEn { get; set; }
    public string? BrandNameAr { get; set; }
    public string? ModelNameEn { get; set; }
    public string? ModelNameAr { get; set; }
    public string? BodyStyleEn { get; set; }
    public string? TransmissionEn { get; set; }
    public string? FuelTypeEn { get; set; }
    public string? OriginCountryEn { get; set; }

    public string? EngineSize { get; set; }
    public string? EnginePower { get; set; }
    public string? CylinderCount { get; set; }
    public string? FuelEconomy { get; set; }
    public string? CurbWeight { get; set; }
    public string? MaxCarWeight { get; set; }

    public bool? FuelEconomyCompliance { get; set; }
    public bool? CarModelCompliance { get; set; }
    public bool? IsLimitedEdition { get; set; }
    public bool? IsPassed { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? RecordedOn { get; set; }
}
