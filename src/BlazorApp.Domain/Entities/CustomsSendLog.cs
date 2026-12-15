namespace BlazorApp.Domain.Entities;

/// <summary>One "send to Customs" pressed in General Search, kept by certificate number (the request may not exist locally).</summary>
public class CustomsSendLog
{
    public long Id { get; set; }
    public required string CertificateNo { get; set; }
    public string? DocRefNo { get; set; }
    public string? ChassisNo { get; set; }
    public int UserId { get; set; }
    public AppUser? User { get; set; }
    public DateTime SentUtc { get; set; } = DateTime.UtcNow;
    /// <summary>True when the Oracle send procedure ran without error.</summary>
    public bool Succeeded { get; set; }
}
