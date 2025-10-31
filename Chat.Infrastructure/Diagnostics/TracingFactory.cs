using System;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace Chat.Infrastructure.Diagnostics;

/// <summary>
/// Factory for creating and managing ActivitySource with a shared feature flag for tracing.
/// </summary>
public static class TracingFactory
{
    private static readonly ConcurrentDictionary<string, ActivitySource> Sources = new();
    
    /// <summary>
    /// Enables or disables tracing based on the ENABLE_JAEGER_TRACING environment variable.
    /// </summary>
    public static bool IsTracingEnabled { get; } = 
        Environment.GetEnvironmentVariable("ENABLE_JAEGER_TRACING")?.ToLowerInvariant() == "true";

    /// <summary>
    /// Gets or creates a singleton ActivitySource for the specified name.
    /// </summary>
    public static ActivitySource GetSource(string name) => Sources.GetOrAdd(name, key => new ActivitySource(key));

    /// <summary>
    /// Starts a new Activity if tracing is enabled.
    /// </summary>
    /// <param name="sourceName">Source name (for example, "Chat.Auth").</param>
    /// <param name="activityName">Operation name.</param>
    /// <param name="kind">Activity kind.</param>
    /// <returns>A new Activity or null when tracing is disabled.</returns>
    public static Activity? StartActivity(string sourceName, string activityName, ActivityKind kind = ActivityKind.Internal)
    {
        if (!IsTracingEnabled)
        {
            return null;
        }
        return GetSource(sourceName).StartActivity(activityName, kind);
    }
}
