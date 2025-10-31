using System.Diagnostics;

namespace Chat.Infrastructure.Diagnostics;

/// <summary>
/// IAppTracer implementation that uses TracingFactory to create Activity instances.
/// </summary>
public class AppTracer : IAppTracer
{
    private readonly string _sourceName;

    public AppTracer(string sourceName)
    {
        _sourceName = sourceName;
    }

    public Activity? StartActivity(string activityName, ActivityKind kind = ActivityKind.Internal)
    {
        return TracingFactory.StartActivity(_sourceName, activityName, kind);
    }
}
