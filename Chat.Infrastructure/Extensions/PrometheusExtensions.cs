using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Prometheus;

namespace Chat.Infrastructure.Extensions;

/// <summary>
/// Extension methods for configuring Prometheus metrics in ASP.NET Core applications
/// </summary>
public static class PrometheusExtensions
{
    /// <summary>
    /// Adds Prometheus metrics middleware and endpoints to the application pipeline.
    /// This includes:
    /// - HTTP request metrics (duration, count, status codes)
    /// - .NET runtime metrics (GC, threads, memory)
    /// - Process metrics (CPU, memory usage)
    /// </summary>
    /// <param name="app">The application builder</param>
    /// <returns>The application builder for chaining</returns>
    public static IApplicationBuilder UsePrometheusMetrics(this IApplicationBuilder app)
    {
        // Enable HTTP metrics middleware
        // Tracks: http_request_duration_seconds, http_requests_received_total, http_requests_in_progress
        app.UseHttpMetrics();

        return app;
    }

    /// <summary>
    /// Maps the /metrics endpoint for Prometheus to scrape.
    /// Must be called after MapControllers() or similar routing setup.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder</param>
    /// <returns>The endpoint route builder for chaining</returns>
    public static IEndpointRouteBuilder MapPrometheusMetrics(this IEndpointRouteBuilder endpoints)
    {
        // Map /metrics endpoint
        // Available at: http://localhost:PORT/metrics
        endpoints.MapMetrics();

        return endpoints;
    }
}
