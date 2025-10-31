using Chat.Server.Data;
using Chat.Server.Extensions;
using Chat.Server.Hub;
using Microsoft.AspNetCore.HttpOverrides;
using Chat.Contracts.Models;
using Chat.Contracts.Converters;
using Chat.Infrastructure;
using Chat.Infrastructure.Extensions;
using Chat.Infrastructure.Mongo.Extensions;
using Serilog;
using Microsoft.Extensions.Hosting;
using Orleans.Hosting;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// === Serilog configuration ===
builder.Host.AddSerilog("Chat.Server");

// === Aspire Service Defaults (service discovery, health checks, telemetry) ===
builder.AddServiceDefaults();

// === Service configuration ===
builder.Services.AddMongo(
    builder.Configuration,
    configureRepositories: services =>
    {
        services.AddSingleton<IChatMessageRepository, ChatMessageRepository>();
    });
// Configure server URLs from environment (ASPNETCORE_URLS) or default to 5002 to avoid conflicts with Auth service
string urlsEnv = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://localhost:5002";
if (!string.IsNullOrEmpty(urlsEnv))
{
    builder.WebHost.UseUrls(urlsEnv);
}
var redisConnectionString = builder.Configuration.GetConnectionString("Redis");
if (string.IsNullOrEmpty(redisConnectionString))
{
    throw new InvalidOperationException("Redis connection string is not configured.");
}
builder.Services.AddJwt(builder.Configuration); // Replaces AddJwtIfConfigured
builder.Services.AddOrleans(siloBuilder =>
{
    siloBuilder.AddActivityPropagation();
    siloBuilder.UseRedisClustering(redisConnectionString);
});
// Configure Redis grain storage using OptionsBuilder overload
builder.Services.AddRedisGrainStorage("chat", ob =>
{
    ob.Configure(opts =>
    {
        opts.ConfigurationOptions = ConfigurationOptions.Parse(redisConnectionString);
    });
});
builder.Services.AddAppTracer("Chat.Server");
builder.Services.AddAppCors(builder.Configuration);
// Replace custom extension with standard Swagger + Controllers registration
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add ForwardedHeaders for reverse proxy support
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                               Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto |
                               Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedHost;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.AddOrleansCluster();
builder.Services.AddChatSignalR(builder.Configuration);

var app = builder.Build();

// === Middleware ===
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
app.UseForwardedHeaders();
app.UseRouting();
app.UseAppCors();
app.UseAuthorization();

// === Prometheus Metrics ===
app.UsePrometheusMetrics();

// === Aspire health checks ===
app.MapDefaultEndpoints();

// === Hubs ===
var hub = app.MapHub<ChatHub>("/chat").RequireCors("AllowFrontend");
hub.RequireAuthorization();

// === Prometheus /metrics endpoint ===
app.MapPrometheusMetrics();

try
{
    Log.Information("Starting Chat.Server");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Chat.Server terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
