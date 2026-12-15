using BlazorApp.Infrastructure.Auth;
using BlazorApp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        // Blazor Server circuits are long-lived, so use a DbContext factory
        // and create a short-lived context per operation.
        services.AddDbContextFactory<AppDbContext>(o =>
            o.UseSqlServer(config.GetConnectionString("Default"), s => s
                .EnableRetryOnFailure()
                // Queries that load several collections run as one query per collection, not one big join.
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
        services.AddSingleton<DataChangeNotifier>();
        services.AddSingleton<IAppSettingsService, AppSettingsService>();
        services.AddScoped<ICustomsResendService, CustomsResendService>();
        services.AddScoped<IHistoricalCarLabService, HistoricalCarLabService>();
        services.AddScoped<IRequestService, RequestService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddScoped<ILogQueryService, LogQueryService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<IUserStatsService, UserStatsService>();
        services.Configure<DashboardOptions>(config.GetSection(DashboardOptions.Section));
        services.AddScoped<BlazorApp.Infrastructure.Pdf.ICertificatePdfService, BlazorApp.Infrastructure.Pdf.CertificatePdfService>();
        services.AddScoped<BlazorApp.Infrastructure.Pdf.IHistoricalCertificatePdfService, BlazorApp.Infrastructure.Pdf.HistoricalCertificatePdfService>();

        services.Configure<AdOptions>(config.GetSection(AdOptions.Section));
        var mode = config.GetSection(AdOptions.Section).Get<AdOptions>()?.Mode ?? "Saso";
        if (string.Equals(mode, "Dev", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IAdAuthenticator, DevAdAuthenticator>();
            services.AddScoped<IAdDirectory, DevAdDirectory>();
        }
        else
        {
            services.AddHttpClient<IAdAuthenticator, SasoAdAuthenticator>(c => c.Timeout = TimeSpan.FromSeconds(15));
            services.AddHttpClient<IAdDirectory, SasoAdDirectory>(c => c.Timeout = TimeSpan.FromSeconds(15));
        }
        services.AddScoped<ISignInService, SignInService>();
        return services;
    }
}
