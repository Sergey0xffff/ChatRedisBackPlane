using System;
using Chat.Auth.Data;
using Chat.Auth.Extensions;
using Chat.Auth.Seed;
using Chat.Infrastructure;
using Chat.Infrastructure.Extensions;
using Chat.Infrastructure.Mongo;
using Chat.Infrastructure.Mongo.Extensions;
using Serilog;
// using Chat.ServiceDefaults;
using Chat.Auth.Security;
using MongoDB.Driver;
using Chat.Infrastructure.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// === Aspire Service Defaults (service discovery, health checks, telemetry) ===
builder.AddServiceDefaults();

// === Serilog configuration ===
builder.Host.AddSerilog("Chat.Auth");

// === Configuration ===
var urls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
if (string.IsNullOrWhiteSpace(urls))
{
    var runningInContainer = string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase);
    urls = runningInContainer ? "http://0.0.0.0:5000" : "http://localhost:5003";
}

builder.WebHost.UseUrls(urls);

builder.Services.AddJwt(builder.Configuration);
builder.Services.AddMongo(
    builder.Configuration,
    configureRepositories: services =>
    {
        services.AddSingleton<IUserRepository>(sp => 
            new UserRepository(
                sp.GetRequiredService<IMongoDatabase>(),
                sp.GetRequiredService<IAppTracer>()
            )
        );
        services.AddSingleton<Chat.Infrastructure.Mongo.IMongoIndexConfigurator>(_ => new UserIndexConfigurator());
    });
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
builder.Services.AddAppTracer("Chat.Auth");
builder.Services.AddAppCors(builder.Configuration);
builder.Services.AddSwaggerAndControllers();

var app = builder.Build();

// === Middleware ===
var disableRequestLogging = string.Equals(Environment.GetEnvironmentVariable("DISABLE_REQUEST_LOGGING"), "true", StringComparison.OrdinalIgnoreCase);
if (!disableRequestLogging)
{
    app.UseSerilogRequestLogging(options =>
    {
        options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value ?? "unknown");
            diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
            diagnosticContext.Set("RemoteIP", httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
            diagnosticContext.Set("UserAgent", httpContext.Request.Headers.UserAgent.ToString());
            diagnosticContext.Set("QueryString", httpContext.Request.QueryString.Value ?? "");
            diagnosticContext.Set("ContentType", httpContext.Request.ContentType ?? "");

            // Log request body size
            if (httpContext.Request.ContentLength.HasValue)
            {
                diagnosticContext.Set("RequestContentLength", httpContext.Request.ContentLength);
            }

            // Log response body size
            if (httpContext.Response.ContentLength.HasValue)
            {
                diagnosticContext.Set("ResponseContentLength", httpContext.Response.ContentLength);
            }

            // Record whether the Authorization header is present
            if (httpContext.Request.Headers.ContainsKey("Authorization"))
            {
                diagnosticContext.Set("HasAuthorization", true);
            }
        };
    });
}

if (app.Environment.IsDevelopment())
    app.UseSwaggerUIWithDocs();

app.UseAppCors();
app.UseAuthentication();
app.UseAuthorization();

// === Prometheus Metrics ===
app.UsePrometheusMetrics();

app.MapControllers();
app.MapPrometheusMetrics(); // Expose /metrics endpoint
app.MapDefaultEndpoints(); // Aspire health checks

// Seed admin
await AdminSeeder.SeedAsync(app.Services);

try
{
    Log.Information("Starting Chat.Auth");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Chat.Auth terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

// Make Program accessible for integration tests
public partial class Program { }