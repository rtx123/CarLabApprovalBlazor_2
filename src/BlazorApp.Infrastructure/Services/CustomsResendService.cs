using System.Data;
using BlazorApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;

namespace BlazorApp.Infrastructure.Services;

public enum CustomsResendResult { Sent, NotAllowed, NotConfigured, Failed }

public interface ICustomsResendService
{
    /// <summary>Sends an approved result to Customs again by calling the Oracle send procedure for this document and chassis. When a certificate number is given, each attempt is also logged for the timeline.</summary>
    Task<CustomsResendResult> ResendAsync(int userId, string? docRef, string? chassis, string? certificateNo = null, CancellationToken ct = default);
}

/// <summary>
/// Calls the same Oracle procedure the sender uses (Pv_Docrefno, Pv_Chassisno, Pn_Req_Status).
/// The procedure name and status come from the AppSettings table: Customs:Procedure, Customs:Status
/// and, optionally, Customs:CommandTimeoutSeconds (default 60).
/// </summary>
public sealed class CustomsResendService(
    IDbContextFactory<AppDbContext> dbFactory, IAppSettingsService settings, IConfiguration config,
    ILogger<CustomsResendService> log) : ICustomsResendService
{
    public const string ProcedureSetting = "Customs:Procedure";
    public const string StatusSetting = "Customs:Status";
    public const string TimeoutSetting = "Customs:CommandTimeoutSeconds";

    public async Task<CustomsResendResult> ResendAsync(int userId, string? docRef, string? chassis, string? certificateNo = null, CancellationToken ct = default)
    {
        // Same right as approving: an active user with an approver role.
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var canApprove = await db.Users.AnyAsync(u => u.Id == userId && u.IsActive
                && u.Roles.Any(r => r.Role!.CanApprove), ct);
            if (!canApprove) return CustomsResendResult.NotAllowed;
        }

        var procedure = await settings.GetStringAsync(ProcedureSetting, ct: ct);
        var status = await settings.GetStringAsync(StatusSetting, ct: ct);
        var cs = config.GetConnectionString(HistoricalCarLabService.ConnectionName);
        if (string.IsNullOrWhiteSpace(procedure) || string.IsNullOrWhiteSpace(status) || string.IsNullOrWhiteSpace(cs))
            return CustomsResendResult.NotConfigured;
        _ = int.TryParse(await settings.GetStringAsync(TimeoutSetting, "60", ct), out var timeout);

        try
        {
            await using var oracle = new OracleConnection(cs);
            await oracle.OpenAsync(ct);

            await using var proc = oracle.CreateCommand();
            proc.CommandText = procedure;
            proc.CommandType = CommandType.StoredProcedure;
            proc.CommandTimeout = timeout > 0 ? timeout : 60;
            proc.BindByName = true;
            proc.Parameters.Add("Pv_Docrefno", OracleDbType.Varchar2, (object?)docRef ?? DBNull.Value, ParameterDirection.Input);
            proc.Parameters.Add("Pv_Chassisno", OracleDbType.Varchar2, (object?)chassis ?? DBNull.Value, ParameterDirection.Input);
            proc.Parameters.Add("Pn_Req_Status", OracleDbType.Varchar2, status, ParameterDirection.Input);
            await proc.ExecuteNonQueryAsync(ct);

            await LogAttemptAsync(userId, docRef, chassis, certificateNo, true);
            log.LogInformation("User {UserId} resent to Customs: docRef {DocRef}, chassis {Chassis}", userId, docRef, chassis);
            return CustomsResendResult.Sent;
        }
        catch (Exception ex) when (ex is OracleException or InvalidOperationException)
        {
            await LogAttemptAsync(userId, docRef, chassis, certificateNo, false);
            log.LogError(ex, "Resend to Customs failed via {Procedure} for docRef {DocRef}, chassis {Chassis}", procedure, docRef, chassis);
            return CustomsResendResult.Failed;
        }
    }

    // Kept apart from the request tables; a failure to log must never change the send result.
    private async Task LogAttemptAsync(int userId, string? docRef, string? chassis, string? certificateNo, bool succeeded)
    {
        if (string.IsNullOrWhiteSpace(certificateNo)) return;
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            db.CustomsSendLogs.Add(new CustomsSendLog
            {
                CertificateNo = certificateNo.Trim(), DocRefNo = docRef, ChassisNo = chassis, UserId = userId, Succeeded = succeeded
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex) { log.LogError(ex, "Could not log the Customs send for certificate {Certificate}", certificateNo); }
    }
}
