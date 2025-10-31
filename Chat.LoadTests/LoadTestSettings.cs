using System.Diagnostics;
using System.Globalization;

namespace Chat.LoadTests;

internal static class LoadTestSettings
{
    public static int AuthLifecycleRate { get; } = 50; 
    public static readonly TimeSpan AuthWarmup = GetSeconds("LOAD_TEST_AUTH_WARMUP_SECONDS", 5);
    public static readonly TimeSpan AuthDuration = GetSeconds("LOAD_TEST_AUTH_DURATION_SECONDS", 60);
    public static readonly int AuthRegisterRate = GetInt("LOAD_TEST_AUTH_REGISTER_RPS", 15);
    public static readonly int AuthLoginRate = GetInt("LOAD_TEST_AUTH_LOGIN_RPS", 40);
    public static readonly int AuthSeedUsers = GetInt("LOAD_TEST_AUTH_SEED_USERS", 5000);
    public static readonly bool AuthUsePreseed = GetBool("LOAD_TEST_AUTH_USE_PRESEED", false);

    public static readonly TimeSpan SignalRWarmup = GetSeconds("LOAD_TEST_SIGNALR_WARMUP_SECONDS", 10);
    public static readonly TimeSpan SignalRDuration = GetSeconds("LOAD_TEST_SIGNALR_DURATION_SECONDS", 90);
    public static readonly int SignalRBaseRate = GetInt("LOAD_TEST_SIGNALR_BASE_RPS", 10);
    public static readonly int SignalRPeakRate = GetInt("LOAD_TEST_SIGNALR_PEAK_RPS", 30);

    public static readonly bool NonInteractive =
        string.Equals(Environment.GetEnvironmentVariable("LOAD_TEST_NON_INTERACTIVE"), "true", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

    public static readonly string ReportFolder = Environment.GetEnvironmentVariable("LOAD_TEST_REPORT_FOLDER") ?? "load_test_reports";

    private static TimeSpan GetSeconds(string key, int defaultValue)
    {
        var value = Environment.GetEnvironmentVariable(key);
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) && seconds > 0)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        return TimeSpan.FromSeconds(defaultValue);
    }

    private static int GetInt(string key, int defaultValue)
    {
        var value = Environment.GetEnvironmentVariable(key);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result > 0
            ? result
            : defaultValue;
    }

    private static bool GetBool(string key, bool defaultValue)
    {
        var value = Environment.GetEnvironmentVariable(key);
        if (string.IsNullOrEmpty(value)) return defaultValue;
        return value.Equals("1") || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase);
    }
}
