using BlazorApp.Web.Auth;
using BlazorApp.Infrastructure;
using System.Security.Claims;
using BlazorApp.Infrastructure.Pdf;
using BlazorApp.Infrastructure.Services;
using BlazorApp.Domain.Enums;
using BlazorApp.Web.Components;
using BlazorApp.Web.Logging;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using MudBlazor.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddInfrastructure(builder.Configuration);

// Database logging: ILogger entries -> AppLogs, user activity (sign-in/out, pages, browser, location) -> ActivityLogs.
// Rows are queued in memory and written in batches by a background service.
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<DbLogQueue>();
builder.Services.AddHostedService<DbLogWriter>();
// Daily clean-up of old log rows (LogRetention:AppLogsDays / ActivityLogsDays, 0 = keep forever).
builder.Services.Configure<LogRetentionOptions>(builder.Configuration.GetSection(LogRetentionOptions.Section));
builder.Services.AddHostedService<DbLogRetention>();
builder.Services.AddSingleton<IActivityLogger, ActivityLogger>();
builder.Logging.Services.AddSingleton<ILoggerProvider, DatabaseLoggerProvider>();
// Tags log entries written inside interactive circuits with the signed-in user.
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, UserLogCircuitHandler>();
builder.Services.AddSingleton<OnlineUsersTracker>();
// Development only: show some users from the database as online now (no browsers needed).
if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue("Dev:DemoOnlineUsers", false))
    builder.Services.AddHostedService<DemoOnlineUsers>();
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, OnlineUsersCircuitHandler>();
builder.Services.AddMudServices(config =>
{
    // DGA Notification Toast: bottom-end (keeps the header actions clear), outlined card with a coloured accent edge (styled in app.css).
    config.SnackbarConfiguration.PositionClass = MudBlazor.Defaults.Classes.Position.BottomEnd;
    config.SnackbarConfiguration.SnackbarVariant = MudBlazor.Variant.Outlined;
    config.SnackbarConfiguration.ShowCloseIcon = true;
    config.SnackbarConfiguration.VisibleStateDuration = 5000;
    config.SnackbarConfiguration.PreventDuplicates = false;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/login";
        o.AccessDeniedPath = "/access-denied";   // signed in, but without the role a page needs
        o.Cookie.Name = "CarLabApprovals.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        o.SlidingExpiration = true;
        // Deactivated / deleted users lose their session; role changes apply without signing in again.
        o.Events.OnValidatePrincipal = UserSessionCheck.ValidatePrincipalAsync;
        // A signed-out user who follows a link inside the app (Referer = this site) to a protected page lands on
        // the login page with ?denied=true, which shows an "unauthorized - sign in" message. Opening the site
        // directly (no Referer) shows the plain sign-in form.
        o.Events.OnRedirectToLogin = ctx =>
        {
            var target = ctx.RedirectUri;
            if (Uri.TryCreate(ctx.Request.Headers.Referer.ToString(), UriKind.Absolute, out var referer)
                && string.Equals(referer.Authority, ctx.Request.Host.Value, StringComparison.OrdinalIgnoreCase))
                target += (target.Contains('?') ? "&" : "?") + "denied=true";

            if (string.Equals(ctx.Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.Ordinal))
            {
                ctx.Response.Headers.Location = target;
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            }
            else ctx.Response.Redirect(target);
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<UserSessionCheck>();
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider, UserRevalidatingAuthStateProvider>();

// Bilingual UI: Arabic (default) and English. Culture comes from a cookie, then the browser's Accept-Language.
builder.Services.AddLocalization();
var supportedCultures = new[] { "ar", "en" };
builder.Services.Configure<RequestLocalizationOptions>(o =>
{
    o.SetDefaultCulture("ar")
     .AddSupportedCultures(supportedCultures)
     .AddSupportedUICultures(supportedCultures);
    o.ApplyCurrentCultureToResponseHeaders = true;
});

var app = builder.Build();

// Publish under a sub-path (App:BaseUrl, e.g. https://api.saso.gov.sa/carlabapprovalnew). Under IIS the ASP.NET Core
// Module already sets the path base, so this is then a no-op; it matters when a proxy forwards the full path.
var publicBasePath = (Uri.TryCreate(app.Configuration["App:BaseUrl"], UriKind.Absolute, out var publicBaseUri) ? publicBaseUri.AbsolutePath : "").TrimEnd('/');
if (publicBasePath.Length > 0) app.UsePathBase(publicBasePath);

app.Logger.LogInformation("Environment: {Env}; AD sign-in mode: {Mode}",
    app.Environment.EnvironmentName, app.Configuration["Ad:Mode"] ?? "Saso");

if (app.Environment.IsDevelopment())
    await DevSeeder.SeedAsync(app.Services, app.Configuration.GetValue("Dev:SeedDemoData", false));

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseRequestLocalization();

app.UseAuthentication();
app.UseActivityTracking();   // after authentication (knows the user), before authorization (sees sign-in redirects)
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();

// Result certificate PDF. Shown inline in the viewer dialog, or as a download with ?download=true.
// Branch authorization is enforced in the service; an unauthorized request looks the same as a missing one (404).
app.MapGet("/requests/{id:int}/pdf", async (int id, bool? download, HttpContext ctx, ICertificatePdfService pdf) =>
{
    if (!int.TryParse(ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        return Results.Unauthorized();

    var file = await pdf.GenerateAsync(id, userId, ctx.RequestAborted);
    if (file is null) return Results.NotFound();

    ctx.Response.Headers.CacheControl = "no-store";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    if (download == true)
        return Results.File(file.Content, "application/pdf", file.FileName);

    ctx.Response.Headers.ContentDisposition = $"inline; filename=\"{file.FileName}\"";
    return Results.File(file.Content, "application/pdf");
}).RequireAuthorization();

// Certificate PDF of an approved request that exists only in Oracle (General Search), built from the Oracle result procedure.
app.MapGet("/historical/pdf", async (string certificate, bool? download, HttpContext ctx, IHistoricalCertificatePdfService pdf) =>
{
    if (!int.TryParse(ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        return Results.Unauthorized();

    var file = await pdf.GenerateAsync(certificate, userId, ctx.RequestAborted);
    if (file is null) return Results.NotFound();

    ctx.Response.Headers.CacheControl = "no-store";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    if (download == true)
        return Results.File(file.Content, "application/pdf", file.FileName);

    ctx.Response.Headers.ContentDisposition = $"inline; filename=\"{file.FileName}\"";
    return Results.File(file.Content, "application/pdf");
}).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { Roles = BlazorApp.Domain.Entities.RoleNames.GeneralSearchAccess });

// Language switch: stores the choice in a cookie, then returns to the page the user was on.
// Only known cultures and local return URLs are accepted (no open redirect).
app.MapGet("/culture/set", (HttpContext ctx, string culture, string? returnUrl) =>
{
    if (!supportedCultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
        return Results.BadRequest();

    ctx.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture.ToLowerInvariant())),
        new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax, HttpOnly = true });

    var target = !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !returnUrl.StartsWith("/\\")
        ? "~" + returnUrl : "~/";
    return Results.LocalRedirect(target);
}).AllowAnonymous();

// Sign-out must be a real HTTP request so the cookie can be cleared.
// Binding [FromForm] makes the antiforgery token mandatory.
app.MapPost("/auth/logout", async (HttpContext ctx, [FromForm] string? returnUrl, IActivityLogger activity) =>
{
    activity.Log(ctx, ActivityType.SignOut);
    ctx.Response.Cookies.Delete(ActivityLogger.LocationCookie);
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("~/login");
}).RequireAuthorization();

app.MapActivityEndpoints();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
