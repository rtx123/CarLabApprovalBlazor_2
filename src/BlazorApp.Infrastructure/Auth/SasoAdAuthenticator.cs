using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BlazorApp.Infrastructure.Auth;

/// <summary>Validates credentials against Active Directory through the SASO REST API
/// (same two-step flow as the legacy app: get a service token, then IsAuthenticated).</summary>
public class SasoAdAuthenticator(HttpClient http, IOptions<AdOptions> options, ILogger<SasoAdAuthenticator> logger) : IAdAuthenticator
{
    private record Credentials(string userName, string password);
    private record Profile(string? userFullName, string? userEmail);

    public async Task<AdUser?> AuthenticateAsync(string userName, string password, CancellationToken ct = default)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.ServiceUserName) || string.IsNullOrWhiteSpace(o.ServicePassword))
            throw new AdServiceException("Ad:ServiceUserName / Ad:ServicePassword are not configured.");

        try
        {
            var token = await GetServiceTokenAsync(http, o, logger, ct);

            using var req = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(o.AdBaseUrl), "/ActiveDirectory/IsAuthenticated"))
            {
                Content = JsonContent.Create(new Credentials(userName, password))
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var res = await http.SendAsync(req, ct);

            // Log only the status (never credentials) so a rejected login can be told
            // apart from a misconfigured or mismatched endpoint.
            logger.Log(res.IsSuccessStatusCode ? LogLevel.Information : LogLevel.Warning,
                "AD check (POST {Host}/ActiveDirectory/IsAuthenticated) returned HTTP {Status}",
                new Uri(o.AdBaseUrl).Host, (int)res.StatusCode);

            // The SASO API answers 404 (not 401) when the user name or password is wrong.
            if (res.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                or HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
                return null;
            res.EnsureSuccessStatusCode();

            var profile = await res.Content.ReadFromJsonAsync<Profile>(ct);
            if (profile is null) logger.LogWarning("AD check succeeded (HTTP 200) but the response had no profile body");
            return profile is null ? null : new AdUser(profile.userFullName, profile.userEmail);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new AdServiceException("The directory service is unavailable.", ex);
        }
    }

    /// <summary>Gets a service token for the SASO API (shared with <see cref="SasoAdDirectory"/>).</summary>
    internal static async Task<string> GetServiceTokenAsync(HttpClient http, AdOptions o, ILogger logger, CancellationToken ct)
    {
        using var res = await http.PostAsJsonAsync(new Uri(new Uri(o.TokenBaseUrl), "/Users/Authenticate"),
            new Credentials(o.ServiceUserName!, o.ServicePassword!), ct);
        logger.Log(res.IsSuccessStatusCode ? LogLevel.Information : LogLevel.Warning,
            "Service token request (POST {Host}/Users/Authenticate) returned HTTP {Status}",
            new Uri(o.TokenBaseUrl).Host, (int)res.StatusCode);
        res.EnsureSuccessStatusCode();

        var body = (await res.Content.ReadAsStringAsync(ct)).Trim();
        var token = ExtractToken(body, out var shape);
        // Shape only (type, length, property names) - never the token value.
        logger.Log(string.IsNullOrEmpty(token) ? LogLevel.Warning : LogLevel.Information,
            "Service token response: content-type {ContentType}, body shape {Shape}, token extracted: {Found}",
            res.Content.Headers.ContentType?.MediaType, shape, !string.IsNullOrEmpty(token));

        return string.IsNullOrEmpty(token)
            ? throw new AdServiceException("Directory service returned no token (see the 'Service token response' log line for the body shape).")
            : token;
    }

    /// <summary>Accepts a JSON string ("abc"), a JSON object with a token-like property, or a bare JWT.</summary>
    private static string? ExtractToken(string body, out string shape)
    {
        shape = $"empty(len={body.Length})";
        if (body.Length == 0) return null;

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(body);
            var root = doc.RootElement;
            switch (root.ValueKind)
            {
                case System.Text.Json.JsonValueKind.String:
                    shape = $"json-string(len={root.GetString()?.Length})";
                    return root.GetString();

                case System.Text.Json.JsonValueKind.Object:
                    var names = root.EnumerateObject().Select(p => p.Name).ToList();
                    shape = $"json-object({string.Join(",", names)})";
                    foreach (var p in root.EnumerateObject())
                    {
                        var n = p.Name.ToLowerInvariant();
                        if (p.Value.ValueKind == System.Text.Json.JsonValueKind.String &&
                            (n.Contains("token") || n is "jwt" or "id" or "accesstoken" or "access_token"))
                            return p.Value.GetString();
                    }
                    return null;

                default:
                    shape = $"json-{root.ValueKind}";
                    return null;
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // Not JSON: a bare JWT looks like three dot-separated base64url segments.
            var looksLikeJwt = body.Count(c => c == '.') == 2 && !body.Contains(' ') && !body.Contains('<');
            shape = looksLikeJwt ? $"bare-jwt(len={body.Length})" : $"non-json-text(len={body.Length}, starts-with-angle={body.StartsWith('<')})";
            return looksLikeJwt ? body : null;
        }
    }
}
