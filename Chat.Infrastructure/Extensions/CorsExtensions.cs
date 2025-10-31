using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chat.Infrastructure.Extensions;

/// <summary>
/// Extension methods for configuring CORS (Cross-Origin Resource Sharing)
/// </summary>
public static class CorsExtensions
{
    private const string PolicyName = "AllowFrontend";

    private static readonly string[] DefaultOrigins =
    {
        "http://localhost:5173",      // Vite dev server (HTTP)
        "https://localhost:5173",     // Vite dev server (HTTPS)
        "http://127.0.0.1:5173",      // Alt localhost (HTTP)

        // Production reverse proxies / containers
        "http://localhost",
        "http://localhost:80"
    };

    private static string[] ResolveOrigins(IConfiguration configuration)
    {
        var allowedOrigins = DefaultOrigins.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Optional config sources: "Cors:AllowedOrigins" or env variables (CORS__ALLOWED_ORIGINS / CORS_ALLOWED_ORIGINS)
        var configuredOrigins = configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? Array.Empty<string>();

        foreach (var origin in configuredOrigins)
        {
            if (!string.IsNullOrWhiteSpace(origin))
                allowedOrigins.Add(origin.Trim());
        }

        var envOrigins = configuration["CORS__ALLOWED_ORIGINS"] ?? configuration["CORS_ALLOWED_ORIGINS"];
        if (!string.IsNullOrWhiteSpace(envOrigins))
        {
            foreach (var origin in envOrigins.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                allowedOrigins.Add(origin);
            }
        }

        return allowedOrigins.ToArray();
    }

    /// <summary>
    /// Adds CORS services with predefined policy for frontend applications
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="configuration">Application configuration</param>
    public static IServiceCollection AddAppCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = ResolveOrigins(configuration);

        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                policy.WithOrigins(origins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials()
                    .WithExposedHeaders("Access-Control-Allow-Origin", "Access-Control-Allow-Credentials");
            });
        });

        return services;
    }

    /// <summary>
    /// Applies CORS middleware with predefined policy
    /// </summary>
    /// <param name="app">Web application</param>
    public static WebApplication UseAppCors(this WebApplication app)
    {
        app.UseCors(PolicyName);
        return app;
    }
}
