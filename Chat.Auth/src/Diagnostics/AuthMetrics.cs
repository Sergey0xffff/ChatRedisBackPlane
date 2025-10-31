using System.Diagnostics.Metrics;

namespace Chat.Auth.Diagnostics;

public static class AuthMetrics
{
    public const string MeterName = "Chat.Auth";
    public static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> RegistrationSuccess =
        Meter.CreateCounter<long>("auth_registration_success_total", unit: "users", description: "Successful user registrations");

    public static readonly Counter<long> RegistrationConflict =
        Meter.CreateCounter<long>("auth_registration_conflict_total", unit: "users", description: "Registrations that resulted in a conflict (user already exists)");

    public static readonly Counter<long> LoginSuccess =
        Meter.CreateCounter<long>("auth_login_success_total", unit: "attempts", description: "Successful user logins");

    public static readonly Counter<long> LoginFailed =
        Meter.CreateCounter<long>("auth_login_failed_total", unit: "attempts", description: "Failed login attempts");

    public static readonly Counter<long> RefreshSuccess =
        Meter.CreateCounter<long>("auth_refresh_success_total", unit: "attempts", description: "Successful JWT refresh operations");

    public static readonly Counter<long> RefreshFailed =
        Meter.CreateCounter<long>("auth_refresh_failed_total", unit: "attempts", description: "Failed JWT refresh operations");

    // Profiling BCrypt hotspots
    public static readonly Histogram<double> PasswordHashDurationMs =
        Meter.CreateHistogram<double>("auth_password_hash_duration_ms", unit: "ms", description: "Duration of password hashing (BCrypt)");

    public static readonly Histogram<double> PasswordVerifyDurationMs =
        Meter.CreateHistogram<double>("auth_password_verify_duration_ms", unit: "ms", description: "Duration of password verification (BCrypt)");

    public static readonly Histogram<double> PasswordQueueWaitMs =
        Meter.CreateHistogram<double>("auth_password_queue_wait_ms", unit: "ms", description: "Time spent waiting for hashing concurrency gate");
}
