using System.Diagnostics;

namespace Chat.Infrastructure.Diagnostics;

/// <summary>
/// Interface for creating Activity instances scoped to a specific service.
/// </summary>
public interface IAppTracer
{
    /// <summary>
    /// Starts a new Activity when tracing is enabled.
    /// </summary>
    Activity? StartActivity(string activityName, ActivityKind kind = ActivityKind.Internal);
}
