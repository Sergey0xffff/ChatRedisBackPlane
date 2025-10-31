using System;
using Xunit;

namespace Chat.Server.Tests;

/// <summary>
/// Custom fact attribute that skips tests unless ENABLE_INTEGRATION_TESTS environment variable is set.
/// Usage: [IntegrationFact] instead of [Fact(Skip = "...")]
/// </summary>
public class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        var enableIntegrationTests = Environment.GetEnvironmentVariable("ENABLE_INTEGRATION_TESTS");

        if (string.IsNullOrEmpty(enableIntegrationTests) ||
            !bool.TryParse(enableIntegrationTests, out var enabled) ||
            !enabled)
        {
            Skip = "Integration tests are disabled. Set ENABLE_INTEGRATION_TESTS=true to run them.";
        }
    }
}
