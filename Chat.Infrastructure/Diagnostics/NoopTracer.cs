using System.Diagnostics;

namespace Chat.Infrastructure.Diagnostics;

/// <summary>
/// No-op tracer implementation: always returns null for any activity.
/// Useful in tests or when tracing is disabled.
/// </summary>
public sealed class NoopTracer : IAppTracer
{
    public Activity? StartActivity(string activityName, ActivityKind kind = ActivityKind.Internal) => null;
}
