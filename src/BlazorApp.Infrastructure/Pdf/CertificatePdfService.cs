using System.Globalization;
using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace BlazorApp.Infrastructure.Pdf;

public record PdfFile(byte[] Content, string FileName);

public interface ICertificatePdfService
{
    /// <summary>Builds the lab inspection result certificate. Returns null when the request does not exist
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

        var r = await db.CarLabRequests.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Inspection)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == requestId, ct);
        if (r is null) return null;

        var allowed = await db.UserBranchAuthorizations.AnyAsync(a => a.UserId == userId && a.BranchId == r.BranchId, ct);
        if (!allowed) return null;

        var decision = await db.ApprovalDecisions.AsNoTracking()
            .Where(d => d.CarLabRequestId == requestId)
            .OrderByDescending(d => d.DecidedUtc)
            .Select(d => new DecisionInfo(d.Decision, d.DecidedUtc, d.User!.UserName, d.Notes, d.User.DigitalSignature))
            .FirstOrDefaultAsync(ct);

        var items = await db.InspectionItems.AsNoTracking()
            .OrderBy(i => i.Section).ThenBy(i => i.SortOrder).ToListAsync(ct);

        var header = await db.InspectionResultHeaders.AsNoTracking()
            .FirstOrDefaultAsync(h => h.CarLabRequestId == requestId, ct);

        var data = new CertData(r, items, r.Inspection.ToDictionary(x => x.InspectionItemId), decision, header);
        var bytes = CertificateRenderer.Render(data);
        var safeName = string.Concat(r.CertificateNo.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        return new PdfFile(bytes, $"certificate-{safeName}.pdf");
    }
}

internal record DecisionInfo(ApprovalDecisionType Decision, DateTime DecidedUtc, string By, string? Notes, byte[]? Signature);

internal record CertData(
    CarLabRequest Request,
    IReadOnlyList<InspectionItem> Items,
    IReadOnlyDictionary<int, InspectionResult> Results,
    DecisionInfo? Decision,
    InspectionResultHeader? Header);

/// <summary>Draws the one-page A4 inspection certificate (Arabic, right-to-left) with Skia; HarfBuzz shapes the text.
/// Mixed Arabic / Latin / digit strings are split into direction runs and laid out right to left (see <see cref="Bidi"/>).</summary>
internal static class CertificateRenderer
{
    private const float W = 595, H = 842, M = 24, CW = W - 2 * M;

    private static readonly SKColor Green = SKColor.Parse("#14573A");
    private static readonly SKColor GreenDark = SKColor.Parse("#0B3D27");
    private static readonly SKColor GreenTint = SKColor.Parse("#EAF3EE");
    private static readonly SKColor Gold = SKColor.Parse("#B9975B");
    private static readonly SKColor Ink = SKColor.Parse("#161616");
    private static readonly SKColor Muted = SKColor.Parse("#5B6470");
    private static readonly SKColor Faint = SKColor.Parse("#9AA1AB");
    private static readonly SKColor Line = SKColor.Parse("#E1E4E8");
    private static readonly SKColor Panel = SKColor.Parse("#F6F7F9");
    private static readonly SKColor Zebra = SKColor.Parse("#FAFBFC");
    private static readonly SKColor PassFg = SKColor.Parse("#067647");
    private static readonly SKColor PassBg = SKColor.Parse("#ECFDF3");
    private static readonly SKColor FailFg = SKColor.Parse("#B42318");
    private static readonly SKColor FailBg = SKColor.Parse("#FEF3F2");
    private static readonly SKColor WarnFg = SKColor.Parse("#B54708");
    private static readonly SKColor WarnBg = SKColor.Parse("#FFFAEB");

    // Fonts: first installed family that has BOTH Arabic and Latin glyphs.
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

    private static readonly UmAlQuraCalendar Hijri = new();

    /// <summary>SASO logo (Pdf/Assets/saso-logo.png, copied to the output folder). Null when the file is missing,
    /// in which case the header is drawn without it.</summary>
    private static readonly Lazy<SKImage?> Logo = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Pdf", "Assets", "saso-logo.png");
        if (!File.Exists(path)) return null;
        // Decode once into a raster image; drawing a lazily-decoded image into the PDF backend is not reliable.
        using var bmp = SKBitmap.Decode(path);
        return bmp is null ? null : SKImage.FromBitmap(bmp);
    });

    private static string HijriDate(DateTime d) =>
        $"{Hijri.GetYear(d):0000}-{Hijri.GetMonth(d):00}-{Hijri.GetDayOfMonth(d):00}";

    private static string? HijriDate(DateOnly? d) => d is { } v ? HijriDate(v.ToDateTime(TimeOnly.MinValue)) : null;

    /// <summary>Stored expiry, else the legacy rule: one Hijri year after issue, less a day.</summary>
    private static string? Expiry(CarLabRequest r)
    {
        if (r.CertificateExpiryDate is { } e) return HijriDate(e);
        if (r.CertificateDate is not { } issued) return null;
        var dt = issued.ToDateTime(TimeOnly.MinValue);
        return HijriDate(Hijri.AddDays(Hijri.AddYears(dt, 1), -1));
    }

    private static string CategoryAr(VehicleCategory? c) => c switch
    {
        VehicleCategory.Passenger => "سيارة ركوب",
        VehicleCategory.LightTruck => "شاحنة خفيفة",
        VehicleCategory.HeavyTruck => "شاحنة ثقيلة",
        VehicleCategory.Bus => "حافلة",
        _ => ""
    };

    public static byte[] Render(CertData d)
    {
        var r = d.Request;
        using var regularShaper = new SKShaper(Regular.Value);
        using var boldShaper = new SKShaper(Bold.Value);

        using var stream = new SKDynamicMemoryWStream();
        using var doc = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata
        {
            Title = $"Vehicle Inspection Certificate {r.CertificateNo}",
            Subject = "شهادة نتيجة فحص مركبة",
            Creator = "Car Lab Approvals",
            Producer = "Car Lab Approvals"
        });

        var c = doc.BeginPage(W, H);
        var pen = new Pen(c, regularShaper, boldShaper);
        var passed = r.ResultStatus == ResultStatus.Passed;
        var branchAr = r.Branch?.NameAr ?? "";
        var branchEn = r.Branch?.NameEn ?? "";
        // Header values come from InspectionResultHeaders; a null there falls back to the request's own field.
        var h = d.Header;

        // ───────────── Header band ─────────────
        pen.Fill(0, 0, W, 62, Green);
        pen.Fill(0, 62, W, 2.5f, Gold);
        // SASO logo on a white tile at the start (right) of the band, when the asset is present.
        var titleRight = W - M;
        if (Logo.Value is { } logo)
        {
            const float tileH = 46, pad = 6;
            var tileW = Math.Clamp((tileH - 2 * pad) * logo.Width / logo.Height + 2 * pad * 1.5f, tileH, 170);
            pen.Round(W - M - tileW, 8, tileW, tileH, 6, SKColors.White);
            pen.Image(logo, W - M - tileW + pad, 8 + pad, tileW - 2 * pad, tileH - 2 * pad);
            titleRight = W - M - tileW - 12;
        }
        pen.Text("الهيئة السعودية للمواصفات والمقاييس والجودة", titleRight, 19, Align.Right, 8, false, SKColors.White.WithAlpha(215));
        pen.Text("شهادة نتيجة فحص مركبة", titleRight, 39, Align.Right, 16, true, SKColors.White);
        pen.Text($"مختبر فحص السيارات — {branchAr}", titleRight, 54, Align.Right, 8.5f, false, SKColors.White.WithAlpha(215));
        pen.Text("Vehicle Inspection Result Certificate", M, 34, Align.Left, 10.5f, true, SKColors.White);
        pen.Text($"SASO · Vehicle Inspection Lab{(branchEn.Length > 0 ? " — " + branchEn : "")}", M, 49, Align.Left, 7.5f, false, SKColors.White.WithAlpha(200));

        // ───────────── Meta strip: 4 facts + final result ─────────────
        var y = 74f;
        const float metaH = 40, resultW = 150;
        pen.Round(M + resultW + 8, y, CW - resultW - 8, metaH, 6, Panel);
        var facts = new (string Label, string? Value, SKColor Color)[]
        {
            ("رقم الشهادة", h?.ConformityCarNo ?? r.CertificateNo, Ink),
            ("رقم طلب الفحص", h?.ApplicationNo ?? r.RequestNo, Ink),
            ("تاريخ الإصدار", HijriDate(h?.ConformityCarDate) ?? HijriDate(r.CertificateDate), Ink),
            ("تنتهي الصلاحية", HijriDate(h?.ExpiryDate) ?? Expiry(r), FailFg),
        };
        var cellW = (CW - resultW - 8) / facts.Length;
        for (var i = 0; i < facts.Length; i++)
        {
            var right = W - M - i * cellW;
            pen.Text(facts[i].Label, right - 10, y + 15, Align.Right, 7.5f, false, Muted);
            pen.Text(facts[i].Value ?? "—", right - 10, y + 31, Align.Right, 10.5f, true, facts[i].Color, cellW - 16);
            if (i > 0) pen.VLine(right, y + 8, y + metaH - 8, Line);
        }
        pen.Round(M, y, resultW, metaH, 6, passed ? PassBg : FailBg);
        pen.Mark(M + 18, y + metaH / 2, 8, passed);
        pen.Text("النتيجة النهائية", M + resultW - 10, y + 15, Align.Right, 7.5f, false, passed ? PassFg : FailFg);
        pen.Text(passed ? "مطابقة" : "غير مطابقة", M + resultW - 10, y + 32, Align.Right, 12, true, passed ? PassFg : FailFg);

        // ───────────── Importer & vehicle ─────────────
        y += metaH + 10;
        pen.SectionBar(M, y, CW, "بيانات المستورد والمركبة", "Importer & vehicle");
        y += 18;
        string? Join(params string?[] parts) { var p = parts.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray(); return p.Length == 0 ? null : string.Join("  ·  ", p); }
        var rightFields = new (string, string?)[]
        {
            ("اسم المستورد", h?.OwnerName ?? r.ImporterName),
            ("رقم الهيكل", h?.ChassisNo ?? r.ChassisNo),
            ("الماركة", h?.BrandName ?? r.BrandName),
            ("الطراز", h?.ModelName ?? r.ModelName),
        };
        var leftFields = new (string, string?)[]
        {
            ("رقم بيان الاستيراد", Join(r.DeclarationNo?.ToString(CultureInfo.InvariantCulture), HijriDate(r.DeclarationDate))),
            ("نوع المركبة", Join(h?.CarType ?? r.VehicleType, CategoryAr(r.Category))),
            ("الموديل", (h?.ProdYear ?? r.ManufactureYear)?.ToString(CultureInfo.InvariantCulture)),
            ("اللون", h?.ColorName ?? r.ColorName),
        };
        const float fieldH = 18, labelW = 84, gap = 8;
        var halfW = (CW - gap) / 2;
        pen.Fields(W - M - halfW, y, halfW, fieldH, labelW, rightFields, boldIndex: 1);
        pen.Fields(M, y, halfW, fieldH, labelW, leftFields, boldIndex: -1);
        y += fieldH * 4 + 10;

        // ───────────── Condition ─────────────
        pen.SectionBar(M, y, CW, "حالة المركبة", "Vehicle condition");
        y += 18;
        pen.Stroke(M, y, CW, 46, 0, Line);
        // Damage type comes from the header's RefuseType code (1-8); no code means no chip is selected.
        var x = W - M - 8;
        pen.Text("نوع الضرر:", x, y + 14, Align.Right, 7.5f, false, Muted);
        x -= pen.Width("نوع الضرر:", 7.5f, false) + 8;
        foreach (var (code, label) in new[] {
            (1, "بوليسية"), (2, "ليموزين"), (3, "غرق"), (4, "مصفحة"),
            (5, "مصدومة"), (6, "معدلة"), (7, "Salvage"), (8, "أخرى") })
        {
            x = pen.Chip(x, y + 3, label, h?.RefuseType == code, FailFg, FailBg, 7.5f, small: true) - 4;
        }
        // Notes box below the damage type, filled from the header's DefectTypeRemark.
        // The box is as tall as its text (1 or 2 lines at 8pt). It never takes more than two lines, so the
        // condition block keeps its 46px height and the rest of the page does not move.
        x = W - M - 14;
        var noteLabelW = pen.Width("ملاحظات:", 7.5f, false) + 8;
        var remark = h?.DefectTypeRemark?.ReplaceLineEndings(" ").Trim();
        var noteWidth = x - noteLabelW - (M + 14);
        var noteLines = string.IsNullOrEmpty(remark) ? new List<string> { "—" } : pen.Wrap(remark, 8, false, noteWidth, 2);
        const float noteLineH = 9.5f;
        var boxTop = y + 19;
        var noteBoxH = noteLines.Count * noteLineH + 6;
        pen.Stroke(M + 8, boxTop, CW - 16, noteBoxH, 4, Line);
        pen.Text("ملاحظات:", x, boxTop + 12, Align.Right, 7.5f, false, Muted);
        for (var i = 0; i < noteLines.Count; i++)
            pen.Text(noteLines[i], x - noteLabelW, boxTop + 12 + i * noteLineH, Align.Right, 8, false, Ink, noteWidth);
        y += 46 + 10;

        // ───────────── Checklist (two columns) ─────────────
        var colW = (CW - 10) / 2;
        var section = new Dictionary<InspectionSection, IReadOnlyList<InspectionItem>>();
        foreach (var s in Enum.GetValues<InspectionSection>()) section[s] = d.Items.Where(i => i.Section == s).ToList();

        var ry = y;
        ry = pen.Checklist(W - M - colW, ry, colW, "داخل المركبة", section[InspectionSection.Inside], d.Results, false) + 5;
        ry = pen.Checklist(W - M - colW, ry, colW, "إشارات التحذير", section[InspectionSection.WarningLamps], d.Results, true);

        var ly = y;
        ly = pen.Checklist(M, ly, colW, "خارج المركبة", section[InspectionSection.Outside], d.Results, false) + 5;
        ly = pen.Checklist(M, ly, colW, "الإشارات الضوئية", section[InspectionSection.Lights], d.Results, false) + 5;
        ly = pen.Checklist(M, ly, colW, "غازات العادم", section[InspectionSection.ExhaustGases], d.Results, false);

        y = Math.Max(ly, ry) + 8;

        // Tyre speed ratings: one full-width block, two items per row.
        var tyres = section[InspectionSection.TyreSpeedRating];
        var cat = CategoryAr(r.Category);
        pen.SectionBar(M, y, CW, cat.Length > 0 ? $"تصنيف سرعة الإطارات — {cat}" : "تصنيف سرعة الإطارات", "Tyre speed rating");
        y += Pen.BarH;
        for (var i = 0; i < tyres.Count; i++)
        {
            var col = i % 2;                                   // 0 = right column
            var rowY = y + (i / 2) * Pen.RowH;
            var cx = col == 0 ? W - M - colW : M;
            var applicable = r.Category is null || tyres[i].AppliesTo == r.Category;
            pen.ChecklistRow(cx, rowY, colW, tyres[i], d.Results.GetValueOrDefault(tyres[i].Id), false, (i / 2) % 2 == 1, dim: !applicable);
        }
        y += (tyres.Count + 1) / 2 * Pen.RowH + 10;

        // ───────────── Final result + approval ─────────────
        const float boxH = 66;
        var approvalW = 212f;
        var resultBoxW = CW - approvalW - 8;
        var rx = W - M - resultBoxW;
        pen.Round(rx, y, resultBoxW, boxH, 6, passed ? PassBg : FailBg);
        pen.Fill(W - M - 3, y, 3, boxH, passed ? PassFg : FailFg);
        pen.Text("نتيجة فحص هذه المركبة", W - M - 12, y + 15, Align.Right, 7.5f, false, passed ? PassFg : FailFg);
        pen.Mark(W - M - 19, y + 31, 6.5f, passed);
        pen.Text(passed ? "مطابقة للمواصفات القياسية السعودية" : "غير مطابقة للمواصفات القياسية السعودية",
            W - M - 30, y + 35, Align.Right, 12, true, passed ? PassFg : FailFg, resultBoxW - 40);

        var applicableCount = d.Results.Count;
        var accepted = d.Results.Values.Count(v => v.Passed);
        var summary = applicableCount == 0 ? "لم تُسجَّل بنود الفحص لهذه المركبة"
            : $"البنود المقبولة {accepted} من {applicableCount}" + (applicableCount - accepted > 0 ? $"  ·  المرفوضة {applicableCount - accepted}" : "");
        pen.Text(summary, W - M - 12, y + 52, Align.Right, 7.8f, false, Muted, resultBoxW / 2);
        if (!string.IsNullOrWhiteSpace(r.Remarks))
            pen.Text(r.Remarks, rx + 10, y + 52, Align.Left, 7.2f, false, Muted, resultBoxW / 2 - 24);

        // Approval
        pen.Stroke(M, y, approvalW, boxH, 6, Line);
        var (decAr, decFg, decBg) = d.Decision?.Decision switch
        {
            ApprovalDecisionType.Approved => ("معتمدة", PassFg, PassBg),
            ApprovalDecisionType.Rejected => ("مرفوضة", FailFg, FailBg),
            _ => ("بانتظار الاعتماد", Muted, Panel)
        };
        pen.Text("الاعتماد", M + approvalW - 10, y + 15, Align.Right, 7.5f, false, Muted);
        pen.Chip(M + approvalW - 10, y + 21, decAr, true, decFg, decBg, 8.5f);
        if (d.Decision is { } dec)
        {
            var local = dec.DecidedUtc.AddHours(3);  // Saudi time (UTC+3, no DST)
            pen.Text($"بواسطة: {dec.By}", M + approvalW - 10, y + 48, Align.Right, 7.5f, false, Ink, approvalW - 80);
            pen.Text($"{HijriDate(local)}  {local:HH:mm}", M + approvalW - 10, y + 60, Align.Right, 7.5f, false, Muted, approvalW - 80);
            if (dec.Decision == ApprovalDecisionType.Approved) pen.Signature(dec.Signature, M + 8, y + 10, 66, 44);
        }

        // ───────────── Footer ─────────────
        pen.HLine(M, W - M, H - 34, Line);
        pen.Text("وثيقة صادرة إلكترونيًا من نظام اعتماد نتائج فحص المركبات، وصالحة دون توقيع.", W - M, H - 21, Align.Right, 7.2f, false, Muted);
        var lx = M;
        pen.Mark(lx + 4, H - 23.5f, 3.6f, true); lx += 11;
        lx = pen.Text("مقبول", lx, H - 21, Align.Left, 7, false, Muted) + 9;
        pen.Mark(lx + 4, H - 23.5f, 3.6f, false); lx += 11;
        lx = pen.Text("مرفوض", lx, H - 21, Align.Left, 7, false, Muted) + 9;
        pen.Mark(lx + 4, H - 23.5f, 3.6f, null); lx += 11;
        pen.Text("غير منطبق / لم يُفحص", lx, H - 21, Align.Left, 7, false, Muted);
        pen.Text($"Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC  ·  {r.CertificateNo}", M, H - 10, Align.Left, 6.5f, false, Faint);

        // ───────────── Watermark for non-final certificates ─────────────
        if (d.Decision?.Decision != ApprovalDecisionType.Approved)
        {
            var rejected = d.Decision?.Decision == ApprovalDecisionType.Rejected;
            var col = (rejected ? FailFg : SKColor.Parse("#6C737F")).WithAlpha(30);
            c.Save();
            c.Translate(W / 2, H / 2 + 40);
            c.RotateDegrees(-35);
            pen.Text(rejected ? "مرفوضة" : "مسودة", 0, 0, Align.Center, 96, true, col);
            pen.Text(rejected ? "REJECTED" : "DRAFT", 0, 70, Align.Center, 54, true, col);
            c.Restore();
        }

        doc.EndPage();
        doc.Close();
        return stream.CopyToData().ToArray();
    }

    internal enum Align { Left, Center, Right }

    private sealed class Pen(SKCanvas c, SKShaper regular, SKShaper bold)
    {
        public const float RowH = 14.5f, BarH = 17;

        private SKShaper ShaperFor(bool isBold) => isBold ? bold : regular;
        private static SKFont FontFor(bool isBold, float size) =>
            new(isBold ? Bold.Value : Regular.Value, size) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };

        // ---------- text ----------

        private float RunWidth(string run, float size, bool isBold)
        {
            using var f = FontFor(isBold, size);
            return ShaperFor(isBold).Shape(run, f).Width;
        }

        public float Width(string text, float size, bool isBold) =>
            Bidi.Runs(text).Sum(run => RunWidth(run.Text, size, isBold));

        /// <summary>Splits text into at most <paramref name="maxLines"/> lines that each fit <paramref name="maxWidth"/>.
        /// When text is left over, the last line ends with "…".</summary>
        public List<string> Wrap(string text, float size, bool isBold, float maxWidth, int maxLines)
        {
            var lines = new List<string>();
            var cur = "";
            var overflow = false;
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var cand = cur.Length == 0 ? word : cur + " " + word;
                if (cur.Length == 0 || Width(cand, size, isBold) <= maxWidth) { cur = cand; continue; }
                lines.Add(cur);
                if (lines.Count == maxLines) { overflow = true; cur = ""; break; }
                cur = word;
            }
            if (cur.Length > 0) lines.Add(cur);
            if (overflow) lines[^1] += "…";
            return lines;
        }

        /// <summary>Draws text with direction runs placed in visual order. Shrinks the font (down to 75%)
        /// and then truncates so it never exceeds <paramref name="maxWidth"/>. Returns the far edge (for Left: right end).</summary>
        public float Text(string text, float x, float y, Align align, float size, bool isBold, SKColor color, float maxWidth = 0)
        {
            if (string.IsNullOrEmpty(text)) return x;
            var w = Width(text, size, isBold);
            if (maxWidth > 0 && w > maxWidth)
            {
                var min = size * 0.75f;
                while (size > min && w > maxWidth) { size -= 0.25f; w = Width(text, size, isBold); }
                while (text.Length > 1 && w > maxWidth) { text = text[..^1].TrimEnd(); w = Width(text + "…", size, isBold); }
                if (Width(text, size, isBold) < w) text += "…";
            }

            var left = align switch { Align.Left => x, Align.Right => x - w, _ => x - w / 2 };
            var runs = Bidi.Runs(text);
            using var p = new SKPaint { Color = color, IsAntialias = true };
            if (Bidi.IsRtl(text))
            {
                var cursor = left + w;                                 // first logical run sits at the right
                foreach (var run in runs)
                {
                    var rw = RunWidth(run.Text, size, isBold);
                    Draw(run.Text, cursor - rw, y, size, isBold, p);
                    cursor -= rw;
                }
            }
            else
            {
                var cursor = left;
                foreach (var run in runs)
                {
                    Draw(run.Text, cursor, y, size, isBold, p);
                    cursor += RunWidth(run.Text, size, isBold);
                }
            }
            return left + w;
        }

        private void Draw(string run, float x, float y, float size, bool isBold, SKPaint p)
        {
            using var f = FontFor(isBold, size);
            c.DrawShapedText(ShaperFor(isBold), run, x, y, SKTextAlign.Left, f, p);
        }

        // ---------- shapes ----------

        public void Fill(float x, float y, float w, float h, SKColor color)
        {
            using var p = new SKPaint { Color = color };
            c.DrawRect(x, y, w, h, p);
        }

        public void Round(float x, float y, float w, float h, float r, SKColor color)
        {
            using var p = new SKPaint { Color = color, IsAntialias = true };
            c.DrawRoundRect(x, y, w, h, r, r, p);
        }

        public void Stroke(float x, float y, float w, float h, float r, SKColor color)
        {
            using var p = new SKPaint { Color = color, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 0.8f };
            c.DrawRoundRect(x, y, w, h, r, r, p);
        }

        public void HLine(float x1, float x2, float y, SKColor color, float width = 0.6f)
        {
            using var p = new SKPaint { Color = color, StrokeWidth = width, IsAntialias = true };
            c.DrawLine(x1, y, x2, y, p);
        }

        public void VLine(float x, float y1, float y2, SKColor color)
        {
            using var p = new SKPaint { Color = color, StrokeWidth = 0.6f, IsAntialias = true };
            c.DrawLine(x, y1, x, y2, p);
        }

        /// <summary>Pass = green tick, fail = red cross (filled circles), null = grey dash.</summary>
        public void Mark(float cx, float cy, float r, bool? ok)
        {
            using var stroke = new SKPaint { Color = SKColors.White, StrokeWidth = Math.Max(1f, r * 0.28f), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
            switch (ok)
            {
                case true:
                {
                    using var fill = new SKPaint { Color = PassFg, IsAntialias = true };
                    c.DrawCircle(cx, cy, r, fill);
                    c.DrawLine(cx - r * 0.45f, cy + r * 0.02f, cx - r * 0.12f, cy + r * 0.35f, stroke);
                    c.DrawLine(cx - r * 0.12f, cy + r * 0.35f, cx + r * 0.48f, cy - r * 0.32f, stroke);
                    break;
                }
                case false:
                {
                    using var fill = new SKPaint { Color = FailFg, IsAntialias = true };
                    c.DrawCircle(cx, cy, r, fill);
                    var k = r * 0.36f;
                    c.DrawLine(cx - k, cy - k, cx + k, cy + k, stroke);
                    c.DrawLine(cx - k, cy + k, cx + k, cy - k, stroke);
                    break;
                }
                default:
                {
                    using var dash = new SKPaint { Color = Faint, StrokeWidth = 1.1f, IsAntialias = true, StrokeCap = SKStrokeCap.Round };
                    c.DrawLine(cx - r * 0.5f, cy, cx + r * 0.5f, cy, dash);
                    break;
                }
            }
        }

        /// <summary>A pill laid out right-to-left from <paramref name="right"/>. Returns its left edge.</summary>
        public float Chip(float right, float y, string label, bool on, SKColor fg, SKColor bg, float size, bool small = false)
        {
            var h = small ? 13f : 16f;
            var padX = small ? 6f : 8f;
            var dot = on ? (small ? 0 : 9f) : 0;
            var w = Width(label, size, on) + padX * 2 + dot;
            var x = right - w;
            if (on) Round(x, y, w, h, h / 2, bg);
            else Stroke(x, y, w, h, h / 2, Line);
            if (on && !small) { using var dp = new SKPaint { Color = fg, IsAntialias = true }; c.DrawCircle(right - padX - 2.5f, y + h / 2, 2.6f, dp); }
            Text(label, right - padX - dot, y + h / 2 + size * 0.36f, Align.Right, size, on, on ? fg : Faint);
            return x;
        }

        /// <summary>Draws the image scaled to fit inside the box, centred, keeping its aspect ratio.</summary>
        public void Image(SKImage img, float x, float y, float w, float h)
        {
            var scale = Math.Min(w / img.Width, h / img.Height);
            var dw = img.Width * scale; var dh = img.Height * scale;
            c.DrawImage(img, SKRect.Create(x + (w - dw) / 2, y + (h - dh) / 2, dw, dh));
        }

        public void Signature(byte[]? png, float x, float y, float w, float h)
        {
            if (png is null || png.Length == 0) return;
            using var bmp = SKBitmap.Decode(png);
            if (bmp is null || bmp.Width < 16 || bmp.Height < 8) return;   // ignore placeholder pixels
            using var img = SKImage.FromBitmap(bmp);
            Image(img, x, y, w, h);
        }

        // ---------- blocks ----------

        public void SectionBar(float x, float y, float w, string ar, string en)
        {
            Round(x, y, w, 14, 3, GreenTint);
            Fill(x + w - 3, y, 3, 14, Green);
            Text(ar, x + w - 10, y + 10, Align.Right, 8.6f, true, GreenDark);
            Text(en, x + 8, y + 10, Align.Left, 7, false, Muted);
        }

        public void Fields(float x, float y, float w, float h, float labelW, (string Label, string? Value)[] rows, int boldIndex)
        {
            Fill(x + w - labelW, y, labelW, h * rows.Length, Panel);
            for (var i = 0; i < rows.Length; i++)
            {
                var ry = y + i * h;
                if (i > 0) HLine(x, x + w, ry, Line);
                Text(rows[i].Label, x + w - 8, ry + h / 2 + 3, Align.Right, 7.8f, false, Muted);
                var v = string.IsNullOrWhiteSpace(rows[i].Value) ? "—" : rows[i].Value!;
                Text(v, x + w - labelW - 8, ry + h / 2 + 3.2f, Align.Right, 9, i == boldIndex, i == boldIndex ? FailFg : Ink, w - labelW - 16);
            }
            Stroke(x, y, w, h * rows.Length, 0, Line);
        }

        /// <summary>Section bar + rows. Column labels sit in the bar; result marks on the left (end of the RTL line).</summary>
        public float Checklist(float x, float y, float w, string title, IReadOnlyList<InspectionItem> items,
            IReadOnlyDictionary<int, InspectionResult> results, bool signals)
        {
            Round(x, y, w, BarH - 3, 3, GreenTint);
            Fill(x + w - 3, y, 3, BarH - 3, Green);
            Text(title, x + w - 10, y + 10, Align.Right, 8.6f, true, GreenDark);
            Text("النتيجة", x + 17, y + 9.6f, Align.Center, 6.8f, false, Muted);
            if (signals)
            {
                Text("ضوئي", x + 47, y + 9.6f, Align.Center, 6.8f, false, Muted);
                Text("صوتي", x + 72, y + 9.6f, Align.Center, 6.8f, false, Muted);
            }
            y += BarH;
            for (var i = 0; i < items.Count; i++)
                ChecklistRow(x, y + i * RowH, w, items[i], results.GetValueOrDefault(items[i].Id), signals, i % 2 == 1, dim: false);
            return y + items.Count * RowH;
        }

        public void ChecklistRow(float x, float y, float w, InspectionItem item, InspectionResult? res, bool signals, bool zebra, bool dim)
        {
            var failed = res is { Passed: false };
            if (failed) Fill(x, y, w, RowH, FailBg);
            else if (zebra) Fill(x, y, w, RowH, Zebra);
            HLine(x, x + w, y + RowH, Line, 0.4f);

            var nameRight = x + w - 8;
            var nameLeft = x + (signals ? 86 : 34);
            Text(item.NameAr, nameRight, y + RowH / 2 + 2.8f, Align.Right, 7.8f, failed, dim ? Faint : failed ? FailFg : Ink, nameRight - nameLeft);

            Mark(x + 17, y + RowH / 2, 4.6f, res?.Passed);
            if (signals)
            {
                Mark(x + 47, y + RowH / 2, 3.8f, res?.VisualOk);
                Mark(x + 72, y + RowH / 2, 3.8f, res?.AudibleOk);
            }
        }
    }
}

/// <summary>Minimal bidi for one line in an Arabic UI: splits text into runs of the same direction.
/// Arabic letters are RTL; Latin letters and digits are LTR (with %, ., - and / kept inside numbers and codes);
/// other neutrals join their neighbours when both sides agree, else take the paragraph's direction.
/// Each run is then shaped by HarfBuzz on its own (which also mirrors brackets inside RTL runs).</summary>
internal static class Bidi
{
    public readonly record struct Run(string Text, bool Rtl);

    private enum K { R, L, N }

    private static bool IsArabic(char ch) =>
        ch is >= '؀' and <= 'ۿ' or >= 'ݐ' and <= 'ݿ' or >= 'ࢠ' and <= 'ࣿ'
            or >= 'ﭐ' and <= '﷿' or >= 'ﹰ' and <= '﻿';

    public static bool IsRtl(string text) => text.Any(IsArabic);

    public static IReadOnlyList<Run> Runs(string text)
    {
        if (!IsRtl(text)) return [new Run(text, false)];

        var kinds = new K[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            kinds[i] = IsArabic(ch) ? K.R : char.IsLetterOrDigit(ch) ? K.L : K.N;
        }
        // Terminators and separators glued to a Latin/number token stay LTR: "30%", "CO%", "F-150", "2026/01/300012", "13:05".
        for (var i = 0; i < text.Length; i++)
        {
            if (kinds[i] != K.N || text[i] is not ('%' or '.' or '-' or '/' or ':' or ',' or '+')) continue;
            var prevL = i > 0 && kinds[i - 1] == K.L;
            var nextL = i + 1 < text.Length && kinds[i + 1] == K.L;
            if (prevL && (nextL || text[i] == '%')) kinds[i] = K.L;
        }
        // Neutral spans: same strong type on both sides -> that type, else RTL (paragraph direction).
        for (var i = 0; i < text.Length;)
        {
            if (kinds[i] != K.N) { i++; continue; }
            var j = i;
            while (j < text.Length && kinds[j] == K.N) j++;
            var before = i > 0 ? kinds[i - 1] : K.R;
            var after = j < text.Length ? kinds[j] : K.R;
            var resolved = before == K.L && after == K.L ? K.L : K.R;
            for (var k = i; k < j; k++) kinds[k] = resolved;
            i = j;
        }

        var runs = new List<Run>();
        var start = 0;
        for (var i = 1; i <= text.Length; i++)
        {
            if (i < text.Length && kinds[i] == kinds[start]) continue;
            var t = text[start..i];
            // A right-to-left run with no Arabic letter (e.g. the ")" closing "(S)") would be shaped left-to-right
            // by HarfBuzz, so lay it out here: reverse it and mirror its brackets.
            if (kinds[start] == K.R && !IsRtl(t)) t = new string(t.Reverse().Select(Mirror).ToArray());
            runs.Add(new Run(t, kinds[start] == K.R));
            start = i;
        }
        return runs;
    }

    private static char Mirror(char ch) => ch switch
    {
        '(' => ')', ')' => '(', '[' => ']', ']' => '[', '{' => '}', '}' => '{', '<' => '>', '>' => '<', '«' => '»', '»' => '«',
        _ => ch
    };
}
