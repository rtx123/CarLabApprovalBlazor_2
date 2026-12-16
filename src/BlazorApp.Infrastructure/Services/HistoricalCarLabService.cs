using System.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;

namespace BlazorApp.Infrastructure.Services;

/// <summary>
/// Arguments for the Oracle Get_Info_Custom_Prc procedure. Null values are passed as NULL, except RequestStatus:
/// when null it comes from the AppSettings table (key <see cref="HistoricalCarLabService.RequestStatusSetting"/>).
/// </summary>
public record HistoricalCarLabQuery(
    string? RequestStatus = null,
    string? Search = null);

/// <summary>One row of the procedure's cursor, keyed by column name (the cursor's columns are not fixed here).</summary>
public sealed class HistoricalCarLabRow : Dictionary<string, object?>
{
    public HistoricalCarLabRow() : base(StringComparer.OrdinalIgnoreCase) { }
}

public interface IHistoricalCarLabService
{
    Task<IReadOnlyList<HistoricalCarLabRow>> GetAsync(HistoricalCarLabQuery query, CancellationToken ct = default);
}

/// <summary>Reads historical car-lab requests from Oracle via the Get_Info_Custom_Prc procedure.</summary>
public sealed class HistoricalCarLabService(IConfiguration config, IAppSettingsService settings, ILogger<HistoricalCarLabService> log)
    : IHistoricalCarLabService
{
    public const string ConnectionName = "Oracle";

    /// <summary>AppSettings key holding the comma-separated request statuses passed as PN_REQUESTSTAUS.</summary>
    public const string RequestStatusSetting = "Oracle:RequestStatus";

    public async Task<IReadOnlyList<HistoricalCarLabRow>> GetAsync(HistoricalCarLabQuery q, CancellationToken ct = default)
    {
        var cs = config.GetConnectionString(ConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{ConnectionName} is not configured.");
        // If the procedure lives in a package, set Oracle:Procedure to e.g. "PKG_NAME.Get_Info_Custom_Prc".
        var proc = config["Oracle:Procedure"] ?? "SASO.Get_Info_Custom_Prc";

        var status = q.RequestStatus ?? await settings.GetStringAsync(RequestStatusSetting, ct: ct);

        // Sending to Customs moves the request to Customs:Status, which is not in the search list; without it the
        // record vanishes from the search. Add it whenever approved statuses (above 100) are being searched.
        var sent = (await settings.GetStringAsync(CustomsResendService.StatusSetting, ct: ct))?.Trim();
        if (!string.IsNullOrEmpty(sent) && !string.IsNullOrWhiteSpace(status))
        {
            var codes = status.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!codes.Contains(sent) && codes.Any(c => int.TryParse(c, out var n) && n > 100))
                status = status + "," + sent;
        }

        await using var conn = new OracleConnection(cs);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.CommandText = proc;
        cmd.BindByName = true;

        cmd.Parameters.Add("PN_REQUESTSTAUS", OracleDbType.Varchar2, (object?)status ?? DBNull.Value, ParameterDirection.Input);
        cmd.Parameters.Add("PV_SEARCH", OracleDbType.Varchar2, (object?)q.Search ?? DBNull.Value, ParameterDirection.Input);
        cmd.Parameters.Add("P_RETURN_REC", OracleDbType.RefCursor, ParameterDirection.Output);

        var rows = new List<HistoricalCarLabRow>();
        try
        {
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var row = new HistoricalCarLabRow();
                for (var i = 0; i < reader.FieldCount; i++)
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
        }
        catch (OracleException ex)
        {
            log.LogError(ex, "Oracle {Procedure} failed", proc);
            throw;
        }
        return rows;
    }
}
