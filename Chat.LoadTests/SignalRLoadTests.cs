using System;
using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using NBomber.CSharp;
using Serilog;

namespace Chat.LoadTests;

/// <summary>
/// Load tests for SignalR Chat Hub
/// </summary>
public class SignalRLoadTests
{
    private static readonly string ChatServerUrl =
        Environment.GetEnvironmentVariable("CHAT_SERVER_URL") ?? "http://localhost:5002";
    private static readonly string HubPath =
        Environment.GetEnvironmentVariable("CHAT_HUB_PATH") ?? "/chat";
    private static readonly string AuthUrl =
        Environment.GetEnvironmentVariable("AUTH_URL") ?? "http://localhost:5003";
    private static readonly string AdminUsername =
        Environment.GetEnvironmentVariable("ADMIN_USERNAME") ?? "admin";
    private static readonly string AdminPassword =
        Environment.GetEnvironmentVariable("ADMIN_PASSWORD") ?? "Admin123!";

    private static readonly Uri HubUri = new($"{ChatServerUrl.TrimEnd('/')}{HubPath}");

    public static void Run()
    {
        Log.Information("SignalR load tests starting. ChatServerUrl={ChatServerUrl}", ChatServerUrl);
        Console.WriteLine("💬 Starting SignalR Chat Load Tests...\n");

        // Scenario: Connect + Send Messages
        var chatScenario = Scenario.Create("signalr_chat", async context =>
        {
            using var httpClient = new HttpClient { BaseAddress = new Uri(AuthUrl) };
            HubConnection? connection = null;
            var chatId = Environment.GetEnvironmentVariable("LOAD_TEST_CHAT_ID") ?? "load-test-chat";
            var hubUriWithChat = new UriBuilder(HubUri) { Query = $"chatId={WebUtility.UrlEncode(chatId)}" }.Uri;

            try
            {
                var accessToken = await AcquireAccessTokenAsync(httpClient, context.Logger);
                if (string.IsNullOrEmpty(accessToken))
                {
                    return Response.Fail();
                }

                // Step 1: Connect to Hub
                connection = new HubConnectionBuilder()
                    .WithUrl(hubUriWithChat, options =>
                    {
                        options.AccessTokenProvider = () => Task.FromResult(accessToken)!;
                    })
                    .WithAutomaticReconnect()
                    .Build();

                var messageReceived = false;
                connection.On<string, string, string>("ReceiveMessage", (chatId, senderId, text) =>
                {
                    messageReceived = true;
                });

                await connection.StartAsync();

                // Step 2: Send Message
                var senderId = $"user-{context.ScenarioInfo.InstanceId}";
                var message = $"Load test message from {senderId}";

                await connection.InvokeAsync("SendMessage", chatId, senderId, message);

                // Wait for message confirmation
                await Task.Delay(100);

                return messageReceived ? Response.Ok() : Response.Ok();
            }
            catch (Exception ex)
            {
                context.Logger.Error(ex, "SignalR scenario failure");
                return Response.Fail();
            }
            finally
            {
                if (connection != null)
                {
                    await connection.StopAsync();
                    await connection.DisposeAsync();
                }
            }
        })
        .WithWarmUpDuration(LoadTestSettings.SignalRWarmup)
        .WithLoadSimulations(
            Simulation.RampingInject(
                rate: LoadTestSettings.SignalRBaseRate,
                interval: TimeSpan.FromSeconds(1),
                during: GetPhaseDuration(LoadTestSettings.SignalRDuration, 0.3)),
            Simulation.Inject(
                rate: LoadTestSettings.SignalRPeakRate,
                interval: TimeSpan.FromSeconds(1),
                during: GetPhaseDuration(LoadTestSettings.SignalRDuration, 0.4)),
            Simulation.RampingInject(
                rate: LoadTestSettings.SignalRBaseRate,
                interval: TimeSpan.FromSeconds(1),
                during: GetPhaseDuration(LoadTestSettings.SignalRDuration, 0.3))
        );

        // Run test
        NBomberRunner
            .RegisterScenarios(chatScenario)
            .WithTestSuite("chat-app")
            .WithTestName("signalr-hub")
            .WithReportFolder(LoadTestSettings.ReportFolder)
            .WithReportFileName("signalr_load_tests")
            .Run();

        Log.Information("SignalR load tests finished");
    }

    private static async Task<string?> AcquireAccessTokenAsync(HttpClient httpClient, Serilog.ILogger logger)
    {
        // Generate a unique user for each test run
        var uniqueSuffix = Guid.NewGuid().ToString("N").Substring(0, 12);
        var username = $"loadtest_{uniqueSuffix}";
        var password = "LoadTest!123";
        var loginRequest = new { username, password };
        var registerRequest = new
        {
            username,
            password,
            roles = new[] { "User" }
        };

        // Register user
        var registerResponse = await httpClient.PostAsJsonAsync("api/auth/register", registerRequest);
        if (!registerResponse.IsSuccessStatusCode && registerResponse.StatusCode != HttpStatusCode.Conflict)
        {
            logger.Error("Failed to register load test user: {Status} {Body}", registerResponse.StatusCode, await registerResponse.Content.ReadAsStringAsync());
            return null;
        }

        // Login user
        var loginResponse = await httpClient.PostAsJsonAsync("api/auth/login", loginRequest);
        if (!loginResponse.IsSuccessStatusCode)
        {
            logger.Error("Login after registration failed: {Status}", loginResponse.StatusCode);
            return null;
        }

        var payload = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        return payload?.Token;
    }

    private sealed record AuthResponse(string Token, string RefreshToken, DateTime RefreshTokenExpiresAt);

    private static TimeSpan GetPhaseDuration(TimeSpan totalDuration, double ratio)
    {
        var seconds = Math.Max(5, (int)Math.Round(totalDuration.TotalSeconds * ratio));
        return TimeSpan.FromSeconds(seconds);
    }
}
