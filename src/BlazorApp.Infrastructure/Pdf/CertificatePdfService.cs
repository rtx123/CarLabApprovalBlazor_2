using System.Globalization;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace BlazorApp.Infrastructure.Pdf;

public record PdfFile(byte[] Content, string FileName);

public interface ICertificatePdfService
{
    /// <summary>Builds the bilingual result certificate. Returns null when the request does not exist
    /// or the user is not authorized for its branch (so callers cannot probe other branches).</summary>
    Task<PdfFile?> GenerateAsync(int requestId, int userId, CancellationToken ct = default);
}

public class CertificatePdfService(IDbContextFactory<AppDbContext> dbFactory) : ICertificatePdfService
{
    public async Task<PdfFile?> GenerateAsync(int requestId, int userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // A deactivated user keeps a valid cookie until it expires, so re-check against the DB.
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct)) return null;

        var r = await db.CarLabRequests.AsNoTracking().Include(x => x.Branch)
            .FirstOrDefaultAsync(x => x.Id == requestId, ct);
        if (r is null) return null;

        var allowed = await db.UserBranchAuthorizations.AnyAsync(a => a.UserId == userId && a.BranchId == r.BranchId, ct);
        if (!allowed) return null;

        var decision = await db.ApprovalDecisions.AsNoTracking()
            .Where(d => d.CarLabRequestId == requestId)
            .OrderByDescending(d => d.DecidedUtc)
            .Select(d => new DecisionInfo(d.Decision, d.DecidedUtc, d.User!.UserName, d.Notes))
            .FirstOrDefaultAsync(ct);

        var data = new CertData(
            r.CertificateNo, r.ChassisNo, r.ImporterName, r.BusinessId,
            r.Branch?.NameEn, r.Branch?.NameAr, r.PortCode, r.ManufactureYear, r.RequestDate,
            r.ResultStatus, r.Remarks, decision);

        var bytes = CertificateRenderer.Render(data);
        var safeName = string.Concat(r.CertificateNo.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        return new PdfFile(bytes, $"certificate-{safeName}.pdf");
    }
}

internal record DecisionInfo(ApprovalDecisionType Decision, DateTime DecidedUtc, string By, string? Notes);

internal record CertData(
    string CertificateNo, string ChassisNo, string? Importer, string? BusinessId,
    string? BranchEn, string? BranchAr, decimal? PortCode, short? ManufactureYear, DateOnly? RequestDate,
    ResultStatus Result, string? Remarks, DecisionInfo? Decision);

/// <summary>Draws the A4 bilingual certificate with Skia; HarfBuzz shapes the Arabic.
/// Each cell holds ONE script (English on one side, Arabic on the other) so no bidi reordering is needed.</summary>
internal static class CertificateRenderer
{
    private const float W = 595, H = 842, M = 40;

    private static readonly SKColor Green = SKColor.Parse("#14573A");
    private static readonly SKColor Ink = SKColor.Parse("#161616");
    private static readonly SKColor Muted = SKColor.Parse("#4D5761");
    private static readonly SKColor Line = SKColor.Parse("#D2D6DB");
    private static readonly SKColor Zebra = SKColor.Parse("#F9FAFB");

    // Fonts: first installed family that has BOTH Arabic and Latin glyphs (IBM Plex Sans Arabic if present).
    private static readonly string[] Families = ["IBM Plex Sans Arabic", "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans"];
    private static readonly Lazy<SKTypeface> Regular = new(() => Resolve(SKFontStyle.Normal));
    private static readonly Lazy<SKTypeface> Bold = new(() => Resolve(SKFontStyle.Bold));

    private static SKTypeface Resolve(SKFontStyle style)
    {
        foreach (var name in Families)
        {
            var tf = SKTypeface.FromFamilyName(name, style);
            if (tf is null || !tf.FamilyName.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            using var probe = new SKFont(tf);
            if (probe.ContainsGlyph('ع') && probe.ContainsGlyph('A')) return tf;
        }
        return SKFontManager.Default.MatchCharacter('ع') ?? SKTypeface.Default;
    }

    public static byte[] Render(CertData d)
    {
        using var regularShaper = new SKShaper(Regular.Value);
        using var boldShaper = new SKShaper(Bold.Value);

        using var stream = new SKDynamicMemoryWStream();
        using var doc = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata
        {
            Title = $"Result Certificate {d.CertificateNo}",
            Creator = "Car Lab Approvals",
            Producer = "Car Lab Approvals"
        });

        var c = doc.BeginPage(W, H);
        var pen = new Pen(c, regularShaper, boldShaper);

        // Header band
        using (var p = new SKPaint { Color = Green }) c.DrawRect(0, 0, W, 96, p);
        pen.Text("Saudi Standards, Metrology", M, 40, SKTextAlign.Left, 10, true, SKColors.White);
        pen.Text("and Quality Organization", M, 54, SKTextAlign.Left, 10, true, SKColors.White);
        pen.Text("Car Lab Approvals", M, 72, SKTextAlign.Left, 9, false, SKColors.White.WithAlpha(210));
        pen.Text("الهيئة السعودية للمواصفات والمقاييس والجودة", W - M, 42, SKTextAlign.Right, 11, true, SKColors.White);
        pen.Text("اعتماد نتائج فحص المركبات", W - M, 72, SKTextAlign.Right, 10, false, SKColors.White.WithAlpha(210));

        // Title
        pen.Text("Vehicle Lab Result Certificate", W / 2, 148, SKTextAlign.Center, 20, true, Ink);
        pen.Text("شهادة نتيجة فحص مركبة", W / 2, 178, SKTextAlign.Center, 20, true, Ink);
        using (var p = new SKPaint { Color = Green, StrokeWidth = 2 }) c.DrawLine(W / 2 - 40, 192, W / 2 + 40, 192, p);

        // Status badges
        var passed = d.Result == ResultStatus.Passed;
        pen.Badge(M, 208, 245, 30, passed ? "Lab result: Passed" : "Lab result: Failed", passed ? "نتيجة الفحص: ناجح" : "نتيجة الفحص: غير ناجح",
            passed ? "#ECFDF3" : "#FEF3F2", passed ? "#085D3A" : "#912018");
        var (decEn, decAr, decBg, decFg) = d.Decision?.Decision switch
        {
            ApprovalDecisionType.Approved => ("Approved", "معتمد", "#ECFDF3", "#085D3A"),
            ApprovalDecisionType.Rejected => ("Rejected", "مرفوض", "#FEF3F2", "#912018"),
            _ => ("Pending approval", "قيد الاعتماد", "#F3F4F6", "#384250")
        };
        pen.Badge(W - M - 245, 208, 245, 30, $"Status: {decEn}", $"الحالة: {decAr}", decBg, decFg);

        // Field table: [EN label | value | AR label]
        var y = 262f;
        var rows = new List<Row>
        {
            Row.Plain("Certificate No.", "رقم الشهادة", d.CertificateNo, bold: true),
            Row.Plain("Chassis (VIN)", "رقم الهيكل", d.ChassisNo),
            Row.Plain("Importer", "المستورد", d.Importer),
            Row.Plain("Business ID", "رقم المنشأة", d.BusinessId),
            Row.Both("Branch", "الفرع", d.BranchEn, d.BranchAr),
            Row.Plain("Port code", "رمز المنفذ", d.PortCode?.ToString("0", CultureInfo.InvariantCulture)),
            Row.Plain("Manufacture year", "سنة الصنع", d.ManufactureYear?.ToString(CultureInfo.InvariantCulture)),
            Row.Plain("Request date", "تاريخ الطلب", d.RequestDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            Row.Both("Lab result", "نتيجة الفحص", passed ? "Passed" : "Failed", passed ? "ناجح" : "غير ناجح"),
            Row.Both("Decision", "القرار", decEn, decAr),
            Row.Plain("Decided by", "تم بواسطة", d.Decision?.By),
            Row.Plain("Decision date (UTC)", "تاريخ القرار", d.Decision?.DecidedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)),
            Row.Plain("Remarks", "ملاحظات", d.Remarks ?? d.Decision?.Notes),
        };
        const float rowH = 36;
        for (var i = 0; i < rows.Count; i++, y += rowH)
        {
            if (i % 2 == 0) { using var z = new SKPaint { Color = Zebra }; c.DrawRect(M, y, W - 2 * M, rowH, z); }
            pen.Row(rows[i], y, rowH);
        }
        using (var p = new SKPaint { Color = Line, StrokeWidth = 1 })
        {
            c.DrawLine(M, 262, W - M, 262, p);
            c.DrawLine(M, y, W - M, y, p);
        }

        // Watermark for non-final certificates
        if (d.Decision?.Decision != ApprovalDecisionType.Approved)
        {
            var rejected = d.Decision?.Decision == ApprovalDecisionType.Rejected;
            var col = (rejected ? SKColor.Parse("#D92D20") : SKColor.Parse("#6C737F")).WithAlpha(46);
            c.Save();
            c.Translate(W / 2, H / 2 + 60);
            c.RotateDegrees(-35);
            pen.Text(rejected ? "REJECTED" : "DRAFT", 0, 0, SKTextAlign.Center, 84, true, col);
            pen.Text(rejected ? "مرفوض" : "مسودة", 0, 78, SKTextAlign.Center, 70, true, col);
            c.Restore();
        }

        // Footer
        using (var p = new SKPaint { Color = Line, StrokeWidth = 1 }) c.DrawLine(M, H - 64, W - M, H - 64, p);
        pen.Text($"System-generated on {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC. Valid without signature.", M, H - 44, SKTextAlign.Left, 8, false, Muted);
        pen.Text("وثيقة صادرة إلكترونيًا من النظام وصالحة دون توقيع.", W - M, H - 44, SKTextAlign.Right, 8.5f, false, Muted);

        doc.EndPage();
        doc.Close();
        return stream.CopyToData().ToArray();
    }

    private record Row(string LabelEn, string LabelAr, string? ValueEn, string? ValueAr, bool Bilingual, bool Bold)
    {
        public static Row Plain(string en, string ar, string? v, bool bold = false) => new(en, ar, v, null, false, bold);
        public static Row Both(string en, string ar, string? vEn, string? vAr) => new(en, ar, vEn, vAr, true, false);
    }

    private sealed class Pen(SKCanvas c, SKShaper regular, SKShaper bold)
    {
        private SKShaper ShaperFor(bool isBold) => isBold ? bold : regular;
        private static SKFont FontFor(bool isBold, float size) => new(isBold ? Bold.Value : Regular.Value, size) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };

        public float Width(string text, float size, bool isBold)
        {
            using var f = FontFor(isBold, size);
            return ShaperFor(isBold).Shape(text, f).Width;
        }

        public void Text(string text, float x, float y, SKTextAlign align, float size, bool isBold, SKColor color)
        {
            if (string.IsNullOrEmpty(text)) return;
            using var f = FontFor(isBold, size);
            using var p = new SKPaint { Color = color, IsAntialias = true };
            c.DrawShapedText(ShaperFor(isBold), text, x, y, align, f, p);
        }

        /// <summary>Truncates with an ellipsis so a long value never overflows its cell.</summary>
        public string Fit(string text, float maxWidth, float size, bool isBold)
        {
            if (Width(text, size, isBold) <= maxWidth) return text;
            while (text.Length > 1 && Width(text + "…", size, isBold) > maxWidth) text = text[..^1];
            return text + "…";
        }

        public void Badge(float x, float y, float w, float h, string en, string ar, string bg, string fg)
        {
            using var fill = new SKPaint { Color = SKColor.Parse(bg), IsAntialias = true };
            c.DrawRoundRect(x, y, w, h, 6, 6, fill);
            var color = SKColor.Parse(fg);
            Text(en, x + 12, y + 20, SKTextAlign.Left, 9.5f, true, color);
            Text(ar, x + w - 12, y + 20, SKTextAlign.Right, 10, true, color);
        }

        public void Row(CertificateRenderer.Row row, float y, float h)
        {
            var baseline = y + h / 2 + 4;
            Text(row.LabelEn, M + 8, baseline, SKTextAlign.Left, 9.5f, false, Muted);
            Text(row.LabelAr, W - M - 8, baseline, SKTextAlign.Right, 10, false, Muted);

            // value column sits between the two label columns
            const float left = M + 140, right = W - M - 140;
            if (row.Bilingual)
            {
                if (!string.IsNullOrWhiteSpace(row.ValueEn)) Text(Fit(row.ValueEn!, (right - left) / 2 - 8, 11, true), left, baseline, SKTextAlign.Left, 11, true, Ink);
                if (!string.IsNullOrWhiteSpace(row.ValueAr)) Text(Fit(row.ValueAr!, (right - left) / 2 - 8, 11, true), right, baseline, SKTextAlign.Right, 11, true, Ink);
            }
            else
            {
                var v = string.IsNullOrWhiteSpace(row.ValueEn) ? "—" : row.ValueEn!;
                Text(Fit(v, right - left, 11, row.Bold), (left + right) / 2, baseline, SKTextAlign.Center, 11, row.Bold, Ink);
            }
        }
    }
}
