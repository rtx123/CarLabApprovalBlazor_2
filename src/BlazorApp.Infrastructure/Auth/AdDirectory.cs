using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BlazorApp.Infrastructure.Auth;

/// <summary>An employee found in Active Directory (EmployeeVM of the SASO ActiveDirectory API).</summary>
public record AdEmployee(
    string? UserName, string? Email, string? DisplayName, string? ArabicName,
    string? JobTitle, string? Department, string? Branch, string? MobileNo,
    bool? IsActive, byte[]? Picture);

public interface IAdDirectory
{
    /// <summary>Searches AD by user name (at least 2 characters).
    /// Throws <see cref="AdServiceException"/> when the directory service cannot be reached.</summary>
    Task<IReadOnlyList<AdEmployee>> SearchAsync(string userName, CancellationToken ct = default);
}

/// <summary>GET /ActiveDirectory/Search?userName=... on the SASO API, with the same service token as sign-in.</summary>
public class SasoAdDirectory(HttpClient http, IOptions<AdOptions> options, ILogger<SasoAdDirectory> logger) : IAdDirectory
{
    private record EmployeeVM(
        int? userId, string? userName, string? userEmail, string? jobTitle, string? branch, string? department,
        string? displayName, bool? isActive, byte[]? userPic, string? mobileNo,
        string? arFirstName, string? arSecondName, string? arFamilyName);

    public async Task<IReadOnlyList<AdEmployee>> SearchAsync(string userName, CancellationToken ct = default)
    {
        userName = userName.Trim();
        if (userName.Length < 2) return [];

        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.ServiceUserName) || string.IsNullOrWhiteSpace(o.ServicePassword))
            throw new AdServiceException("Ad:ServiceUserName / Ad:ServicePassword are not configured.");

        try
        {
            var token = await SasoAdAuthenticator.GetServiceTokenAsync(http, o, logger, ct);
            var url = new Uri(new Uri(o.AdBaseUrl), "/ActiveDirectory/Search?userName=" + Uri.EscapeDataString(userName));
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var res = await http.SendAsync(req, ct);
            // The search text is not logged, only the outcome.
            logger.Log(res.IsSuccessStatusCode || res.StatusCode == HttpStatusCode.NotFound ? LogLevel.Information : LogLevel.Warning,
                "AD search (GET {Host}/ActiveDirectory/Search) returned HTTP {Status}", url.Host, (int)res.StatusCode);

            if (res.StatusCode == HttpStatusCode.NotFound) return [];
            res.EnsureSuccessStatusCode();

            var list = await res.Content.ReadFromJsonAsync<List<EmployeeVM>>(ct) ?? [];
            return list.Select(e => new AdEmployee(
                e.userName, e.userEmail, e.displayName,
                JoinName(e.arFirstName, e.arSecondName, e.arFamilyName),
                e.jobTitle, e.department, e.branch, e.mobileNo, e.isActive, e.userPic)).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new AdServiceException("The directory service is unavailable.", ex);
        }
    }

    private static string? JoinName(params string?[] parts)
    {
        var s = string.Join(" ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));
        return s.Length == 0 ? null : s;
    }
}

/// <summary>Stand-in directory for local runs (Ad:Mode = Dev). Refuses to start outside Development.</summary>
public class DevAdDirectory : IAdDirectory
{
    private readonly string _domain;

    public DevAdDirectory(IOptions<AdOptions> options, IHostEnvironment env)
    {
        if (!env.IsDevelopment())
            throw new InvalidOperationException("Ad:Mode = Dev is only allowed in the Development environment.");
        _domain = options.Value.EmailDomain;
    }

    private IEnumerable<AdEmployee> People() =>
    [
        new("sample.engineer", $"sample.engineer@{_domain}", "Sample Engineer", "مهندس تجريبي", "Vehicle inspection engineer", "Vehicle Labs", "Jeddah", "0500000001", true, null),
        new("sample.head", $"sample.head@{_domain}", "Sample Branch Head", "رئيس فرع تجريبي", "Branch head", "Vehicle Labs", "الرياض", "0500000002", true, null),
        new("sample.left", $"sample.left@{_domain}", "Sample Former Employee", "موظف سابق تجريبي", "Inspector", "Vehicle Labs", "Tabuk", null, false, null),
        new("n.enezi", $"n.enezi@{_domain}", "n.enezi", null, "Developer", "IT", "Riyadh", null, true, null),
    ];

    public Task<IReadOnlyList<AdEmployee>> SearchAsync(string userName, CancellationToken ct = default)
    {
        var s = userName.Trim();
        IReadOnlyList<AdEmployee> hits = s.Length < 2 ? [] : People()
            .Where(p => p.UserName!.Contains(s, StringComparison.OrdinalIgnoreCase)
                        || p.DisplayName!.Contains(s, StringComparison.OrdinalIgnoreCase)
                        || (p.ArabicName?.Contains(s) ?? false))
            .ToList();
        return Task.FromResult(hits);
    }
}
