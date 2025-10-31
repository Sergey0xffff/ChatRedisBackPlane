using Chat.Infrastructure.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Chat.Infrastructure.Extensions;

public static class DiagnosticsExtensions
{
    /// <summary>
    /// Registers IAppTracer as a singleton in DI container.
    /// </summary>
    /// <param name="services">Services collection.</param>
    /// <param name="sourceName">Source name for tracing (for example, "Chat.Auth").</param>
    public static IServiceCollection AddAppTracer(this IServiceCollection services, string sourceName)
    {
        if (TracingFactory.IsTracingEnabled)
        {
            services.AddSingleton<IAppTracer>(new AppTracer(sourceName));
        }
        else
        {
            services.AddSingleton<IAppTracer, NoopTracer>();
        }
        return services;
    }
}
