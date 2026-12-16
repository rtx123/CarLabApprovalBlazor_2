using System.Data;
using System.Globalization;
using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using BlazorApp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;

namespace BlazorApp.Infrastructure.Pdf;

public interface IHistoricalCertificatePdfService
{
    /// <summary>
    /// Draws the certificate of an approved request found only in Oracle (General Search). Null when the user is not active,
    /// the certificate is not an approved one, or Oracle does not return exactly one result row for it.
    /// </summary>
    Task<PdfFile?> GenerateAsync(string certificateNo, int userId, CancellationToken ct = default);
}

/// <summary>
/// Builds the certificate from Oracle: the results come from SASO.GET_LAB_CAR_TEST_CONF_PRC (certificate number in,
/// one row out) and are mapped the same way the sync worker stores them (TEST_POINTn → checklist item ids), then drawn
/// with the same renderer as the Requests page. Nothing is written to the database.
/// </summary>
public sealed class HistoricalCertificatePdfService(
    IDbContextFactory<AppDbContext> dbFactory, IHistoricalCarLabService search, IAppSettingsService settings,
    IConfiguration config, ILogger<HistoricalCertificatePdfService> log) : IHistoricalCertificatePdfService
{
    public const string ProcedureSetting = "Oracle:InspectionProcedure";
    private const string DefaultProcedure = "SASO.GET_LAB_CAR_TEST_CONF_PRC";
    private static readonly UmAlQuraCalendar Hijri = new();

    // TEST_POINTn → checklist item id (the sync worker's mapping). 11–15 are warning lamps (with _SOUND / _LIGHT).
    private static readonly (string Column, int ItemId, bool Signals)[] Points =
    [
        .. Enumerable.Range(1, 10).Select(n => ($"TEST_POINT{n}", 100 + n, false)),
        .. Enumerable.Range(11, 5).Select(n => ($"TEST_POINT{n}", 190 + n, true)),
        .. Enumerable.Range(16, 4).Select(n => ($"TEST_POINT{n}", 95 + n, false)),
        ("TEST_POINT20_A", 115, false), ("TEST_POINT20_B", 116, false),
        .. Enumerable.Range(21, 11).Select(n => ($"TEST_POINT{n}", 280 + n, false)),
        .. Enumerable.Range(32, 8).Select(n => ($"TEST_POINT{n}", 369 + n, false)),
        .. Enumerable.Range(40, 3).Select(n => ($"TEST_POINT{n}", 461 + n, false)),
        .. Enumerable.Range(43, 4).Select(n => ($"TEST_POINT{n}", 558 + n, false)),
    ];

    public async Task<PdfFile?> GenerateAsync(string certificateNo, int userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(certificateNo)) return null;
        var cert = Normalize(certificateNo);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct)) return null;

        // Only approved results (request status 300 or above) are drawn; the search procedure tells us the status.
        // A result already sent to Customs carries the Customs status (e.g. 131) instead of its 300+ status.
        var sentStatus = (await settings.GetStringAsync(CustomsResendService.StatusSetting, ct: ct))?.Trim();
        var found = await search.GetAsync(new HistoricalCarLabQuery(Search: certificateNo.Trim()), ct);
        var match = found.FirstOrDefault(r => Normalize(Text(r, "CERTIFICATENO")) == cert
            && int.TryParse(Text(r, "REQUESTSTAUS"), out var st) && (st >= 300 || st.ToString(CultureInfo.InvariantCulture) == sentStatus));
        if (match is null) return null;

        // STATUSRESULT: 1 = accepted (passed), 3 = not accepted (failed). Anything else is not drawn as accepted.
        var resultStatus = int.TryParse(Text(match, "STATUSRESULT"), out var sr) && sr == (int)ResultStatus.Failed
            ? ResultStatus.Failed
            : ResultStatus.Passed;
        if (Text(match, "STATUSRESULT") is { } raw && sr != (int)ResultStatus.Passed && sr != (int)ResultStatus.Failed)
            log.LogWarning("Certificate {Certificate}: unexpected STATUSRESULT '{Value}'", cert, raw);

        var table = await LoadAsync(cert, ct);
        if (table.Rows.Count != 1)
        {
            log.LogWarning("Certificate {Certificate}: Oracle returned {Count} result rows (expected 1)", cert, table.Rows.Count);
            return null;
        }
        var row = table.Rows[0];

        var category = Int(row, "CAR_TYPE2") is { } c && Enum.IsDefined(typeof(VehicleCategory), c) ? (VehicleCategory?)c : null;
        var confDate = HijriNumber(row, "CONFORMITY_CAR_DATE");
        var expiry = HijriNumber(row, "EXPIRE_DATE");
        var remark = Str(row, "DEFECT_TYPE_REMARK") ?? Str(row, "DEFECT_TYPE");

        var request = new CarLabRequest
        {
            CertificateNo = certificateNo.Trim(),
            ChassisNo = Str(row, "CHASEE_NO") ?? "",
            ImporterName = Str(row, "OWNER_NAME"),
            BrandName = Str(row, "CAR_MAIN_NAME_A"),
            ModelName = Str(row, "CAR_SUB_NAME_A"),
            ColorName = Str(row, "COLOR"),
            VehicleType = Str(row, "CAR_TYPE"),
            ManufactureYear = (short?)Int(row, "PROD_YEAR"),
            RequestNo = Str(row, "APP_NO"),
            Category = category,
            Remarks = remark,
            ResultStatus = resultStatus,
            CertificateDate = confDate,
            CertificateExpiryDate = expiry,
        };

        // Declaration / stats number (and date) come from the search procedure's row, not the certificate-detail procedure.
        var declNo = ValidNumber(Text(match, "DECLARATIONNBR")) ?? ValidNumber(Text(match, "STATSNBR"));
        request.DeclarationNo = declNo;
        if (declNo is not null)
        {
            foreach (var col in new[] { "DECLARATIONDATE", "DECLARATION_DATE", "DECLARATIONDT", "STATSDATE", "STATS_DATE", "STATSDT" })
                if (ParseDate(Text(match, col) ?? Str(row, col)) is { } d) { request.DeclarationDate = d; break; }
        }
        var header = new InspectionResultHeader
        {
            ApplicationNo = Str(row, "APP_NO"),
            ApplicationYear = (short?)Int(row, "APP_YEAR"),
            CustomsLetterDate = null,
            ApplicationDate = null,
            SadadBillNo = Str(row, "SADAD_BILL_NO"),
            OwnerName = Str(row, "OWNER_NAME"),
            ProdYear = (short?)Int(row, "PROD_YEAR"),
            ChassisNo = Str(row, "CHASEE_NO"),
            ColorName = Str(row, "COLOR"),
            ConformityCarNo = Str(row, "CONFORMITY_CAR_F"),
            BrandName = Str(row, "CAR_MAIN_NAME_A"),
            ModelName = Str(row, "CAR_SUB_NAME_A"),
            ConformityCarDate = confDate,
            ExpiryDate = expiry,
            CarType = Str(row, "CAR_TYPE"),
            RefuseType = Int(row, "REFUSE_TYPE"),
            DefectTypeRemark = remark,
        };

        var items = await db.InspectionItems.AsNoTracking().OrderBy(i => i.Section).ThenBy(i => i.SortOrder).ToListAsync(ct);
        var itemById = items.ToDictionary(i => i.Id);
        var results = new Dictionary<int, InspectionResult>();
        foreach (var (column, itemId, signals) in Points)
        {
            if (!itemById.TryGetValue(itemId, out var item)) continue;
            if (Int(row, column) is not { } value) continue;                          // NULL: not inspected
            if (item.AppliesTo is { } only && only != category) continue;             // tyre rating of another vehicle class
            results[itemId] = new InspectionResult
            {
                InspectionItemId = itemId,
                Passed = value != 0,
                AudibleOk = signals && Int(row, column + "_SOUND") is { } s ? s != 0 : null,
                VisualOk = signals && Int(row, column + "_LIGHT") is { } l ? l != 0 : null,
            };
        }

        // Approved certificate: no approver is known from Oracle, so the approval box shows the status only.
        var decision = new DecisionInfo(ApprovalDecisionType.Approved, DateTime.UtcNow, "", null, null);
        var bytes = CertificateRenderer.Render(new CertData(request, items, results, decision, header));
        var safe = string.Concat(cert.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-'));
        return new PdfFile(bytes, $"certificate-{safe}.pdf");
    }

    private async Task<DataTable> LoadAsync(string cert, CancellationToken ct)
    {
        var cs = config.GetConnectionString(HistoricalCarLabService.ConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{HistoricalCarLabService.ConnectionName} is not configured.");
        var procedure = await settings.GetStringAsync(ProcedureSetting, DefaultProcedure, ct);

        await using var oracle = new OracleConnection(cs);
        await oracle.OpenAsync(ct);
        await using var cmd = oracle.CreateCommand();
        cmd.CommandText = procedure;
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.BindByName = true;
        cmd.Parameters.Add("PN_CONF_NUMBER", OracleDbType.Varchar2, cert, ParameterDirection.Input);
        cmd.Parameters.Add("P_RETURN_REC", OracleDbType.RefCursor, ParameterDirection.Output);
        var table = new DataTable();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        table.Load(reader);
        return table;
    }

    private static long? ValidNumber(string? s)
        => long.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;

    /// <summary>yyyymmdd Hijri number (as in the other date columns) or an ordinary date string.</summary>
    private static DateOnly? ParseDate(string? s)
    {
        s = s?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        if (s.Length == 8 && int.TryParse(s, out var n))
        {
            try { return DateOnly.FromDateTime(Hijri.ToDateTime(n / 10000, n / 100 % 100, n % 100, 0, 0, 0, 0)); }
            catch (ArgumentOutOfRangeException) { return null; }
        }
        return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ? DateOnly.FromDateTime(dt) : null;
    }

    private static string Normalize(string? s) => (s ?? "").Replace(" ", "").Trim();
    private static string? Text(HistoricalCarLabRow r, string col) => r.TryGetValue(col, out var v) && v is not null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

    private static object? Cell(DataRow row, string col) => row.Table.Columns.Contains(col) && row[col] is not DBNull ? row[col] : null;
    private static string? Str(DataRow row, string col) => Cell(row, col) is { } v && Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim() is { Length: > 0 } s ? s : null;
    private static int? Int(DataRow row, string col)
        => Cell(row, col) is { } v && decimal.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out var n) ? (int)n : null;

    /// <summary>A Hijri date stored as the number yyyymmdd (e.g. 14480704) → the Gregorian date; null if malformed.</summary>
    private static DateOnly? HijriNumber(DataRow row, string col)
    {
        if (Cell(row, col) is not { } v) return null;
        var s = Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim();
        if (s is not { Length: 8 } || !int.TryParse(s, out var n)) return null;
        try
        {
            var dt = Hijri.ToDateTime(n / 10000, n / 100 % 100, n % 100, 0, 0, 0, 0);
            return DateOnly.FromDateTime(dt);
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}
