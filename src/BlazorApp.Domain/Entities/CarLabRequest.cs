using BlazorApp.Domain.Enums;

namespace BlazorApp.Domain.Entities;

/// <summary>A car lab test request / certificate (legacy CarLabTab, minus UI-only fields).</summary>
public class CarLabRequest
{
    public int Id { get; set; }

    public required string CertificateNo { get; set; }   // e.g. 2023/01/123456
    public string? DocRefNo { get; set; }
    public required string ChassisNo { get; set; }       // VIN
    public string? RequestNo { get; set; }
    public string? ApplicationNo { get; set; }
    public short? ApplicationYear { get; set; }
    public short? CarSerialNo { get; set; }

    // Importer
    public string? ImporterName { get; set; }
    public string? BusinessId { get; set; }
    public string? MobileNo { get; set; }

    // Vehicle
    public string? VehicleCardNo { get; set; }
    public DateOnly? VehicleCardDate { get; set; }
    public decimal? MakerCode { get; set; }
    public decimal? ModelCode { get; set; }
    public short? ManufactureYear { get; set; }
    public short? ColorCode { get; set; }
    public short? VehicleStatus { get; set; }
    public short? ImportTypeCode { get; set; }

    // Customs
    public decimal? PortCode { get; set; }
    public long? DeclarationNo { get; set; }
    public DateOnly? DeclarationDate { get; set; }

    // Lab
    public int? SampleNo { get; set; }
    public ResultStatus ResultStatus { get; set; }
    public byte[]? ResultAttachment { get; set; }
    public string? Remarks { get; set; }
    public DateOnly? RequestDate { get; set; }
    public DateOnly? CertificateDate { get; set; }

    /// <summary>Branch parsed from the certificate number.</summary>
    public int BranchId { get; set; }
    public Branch? Branch { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public ICollection<ApprovalDecision> Decisions { get; set; } = [];
}
