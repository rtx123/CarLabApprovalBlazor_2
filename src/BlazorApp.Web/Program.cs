using BlazorApp.Infrastructure;
using System.Security.Claims;
using BlazorApp.Infrastructure.Pdf;
using BlazorApp.Infrastructure.Services;
using BlazorApp.Web.Components;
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
        o.AccessDeniedPath = "/login";
        o.Cookie.Name = "CarLabApprovals.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        o.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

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

app.Logger.LogInformation("Environment: {Env}; AD sign-in mode: {Mode}",
    app.Environment.EnvironmentName, app.Configuration["Ad:Mode"] ?? "Saso");

if (app.Environment.IsDevelopment())
    await DevSeeder.SeedAsync(app.Services);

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
        ? returnUrl : "/";
    return Results.LocalRedirect(target);
}).AllowAnonymous();

// Sign-out must be a real HTTP request so the cookie can be cleared.
// Binding [FromForm] makes the antiforgery token mandatory.
app.MapPost("/auth/logout", async (HttpContext ctx, [FromForm] string? returnUrl) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).RequireAuthorization();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
