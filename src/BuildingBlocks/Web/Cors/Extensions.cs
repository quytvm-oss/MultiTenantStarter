using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Web.Cors;

public static class Extensions
{
    private const string PolicyName = "CorsPolicy";
    
    // x-signalr-user-agent: sent by the SignalR JS client on negotiate.
    private static readonly string[] RequiredHeaders =
        ["Content-Type", "tenant", "X-Requested-With", "x-signalr-user-agent"];

     public static IServiceCollection AddCorsPolicy(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton<IValidateOptions<CorsSettings>, CorsSettingsValidator>();
        services.AddOptions<CorsSettings>()
            .Bind(configuration.GetSection(nameof(CorsSettings)))
            .Validate(s => s.AllowAll || s.AllowedOrigins.Length > 0,
                "CorsSettings: AllowedOrigins are required when AllowAll is false.")
            .Validate(s => s.AllowAll || s.AllowedMethods.Length > 0,
                "CorsSettings: AllowedMethods are required when AllowAll is false.")
            .Validate(s => s.AllowedOrigins.All(IsValidOrigin),
                "CorsSettings: each origin must be scheme://host[:port], no trailing slash, no path, no query, no wildcard.")
            .ValidateOnStart();

        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IOptions<CorsSettings>>((opt, settingsOptions) =>
            {
                var settings = settingsOptions.Value;

                opt.AddPolicy(PolicyName, builder =>
                {
                    if (settings.AllowAll)
                    {
                        // Dev only. Echo the request origin (not `*`): the spec forbids `*` with credentials.
                        builder
                            .SetIsOriginAllowed(_ => true)
                            .AllowAnyHeader()
                            .AllowAnyMethod()
                            .AllowCredentials()
                            .WithExposedHeaders(settings.ExposedHeaders);
                        return;
                    }

                    var headers = settings.AllowedHeaders
                        .Concat(RequiredHeaders)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray();

                    builder
                        .WithOrigins(settings.AllowedOrigins)
                        .WithHeaders(headers)
                        .WithMethods(settings.AllowedMethods)
                        .WithExposedHeaders(settings.ExposedHeaders)
                        .AllowCredentials()
                        .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
                });
            });

        return services;
    }

    public static void UseCorsPolicy(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseCors(PolicyName);
    }

    private static bool IsValidOrigin(string origin) =>
        !string.IsNullOrWhiteSpace(origin)
        && !origin.Contains('*')
        && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase);
}