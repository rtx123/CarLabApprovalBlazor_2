namespace BlazorApp.Infrastructure.Auth;

public class AdOptions
{
    public const string Section = "Ad";

    /// <summary>"Saso" (real AD through the SASO API) or "Dev" (Development environment only).</summary>
    public string Mode { get; set; } = "Saso";

    /// <summary>Appended to a bare user name to build the e-mail used to find the app user.</summary>
    public string EmailDomain { get; set; } = "saso.gov.sa";

    public string TokenBaseUrl { get; set; } = "https://api.saso.gov.sa";
    public string AdBaseUrl { get; set; } = "https://api.saso.gov.sa";

    /// <summary>Service account for the SASO API. Keep these in user-secrets / environment variables, never in appsettings.json.</summary>
    public string? ServiceUserName { get; set; } = "NAPP";
    public string? ServicePassword { get; set; } = "Id4152278@@";

    /// <summary>Only used when Mode = Dev.</summary>
    public string? DevPassword { get; set; }
}
