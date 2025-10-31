using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Chat.Infrastructure;

public static class SerilogExtensions
{
    public static IHostBuilder AddSerilog(this IHostBuilder builder, string serviceName)
    {
        return builder.UseSerilog((context, services, configuration) =>
        {
            configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("ServiceName", serviceName)
                .Enrich.WithMachineName()
                .Enrich.WithEnvironmentName()
                .WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {ServiceName} {SourceContext} {Message:lj}{NewLine}{Exception}")
                .WriteTo.File(
                    new CompactJsonFormatter(),
                    path: $"logs/{serviceName}-.json",
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 7,
                    restrictedToMinimumLevel: LogEventLevel.Information)
                .WriteTo.File(
                    path: $"logs/{serviceName}-.log",
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 7,
                    restrictedToMinimumLevel: LogEventLevel.Warning,
                    outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz}] [{Level:u3}] {ServiceName} {Message:lj}{NewLine}{Exception}");

            // Set minimum level based on environment
            var minimumLevel = context.HostingEnvironment.IsDevelopment()
                ? LogEventLevel.Debug
                : LogEventLevel.Information;

            configuration.MinimumLevel.Is(minimumLevel);
            configuration.MinimumLevel.Override("Microsoft", LogEventLevel.Warning);
            configuration.MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information);
            configuration.MinimumLevel.Override("System", LogEventLevel.Warning);
        });
    }
}
