using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using NBomber.CSharp;
using Serilog;
using System.IO; // added for path and directory operations
using System.Collections.Concurrent; // for user pool
using System.Diagnostics;

namespace Chat.LoadTests;

/// <summary>
/// Load tests for Auth API with fully isolated scenarios.
/// </summary>
public class AuthLoadTests
{
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("AUTH_URL") ?? "http://localhost:5003";
    private static readonly Uri BaseUri = new(BaseUrl);

    private static readonly Lazy<HttpClient> HttpClientFactory = new(() =>
    {
        var httpClient = new HttpClient
        {
            BaseAddress = BaseUri,
            Timeout = TimeSpan.FromSeconds(30)
        };
        return httpClient;
    });

    // Optional pre-seeded users pool to avoid registration on each iteration
    private static readonly ConcurrentQueue<(string Username, string Password)> s_userPool = new();
    private static volatile bool s_seeded;

    // Structure to collect stats per endpoint
    private class EndpointStats
    {
        public int Total;
        public int Success;
        public int Fail;
        public int Skipped;
        public int Timeout;
        public long TotalMs;
    }

    // Counters for API endpoints statistics
    private static readonly EndpointStats s_registerStats = new();
    private static readonly EndpointStats s_loginStats = new();
    private static readonly EndpointStats s_refreshStats = new();
    private static int s_scenarioTimeout;

    public static void Run()
    {
        Log.Information("Auth Lifecycle load test starting. BaseUrl={BaseUrl}", BaseUrl);
        Console.WriteLine("🔐 Starting Auth API Lifecycle Load Test...\n");

        // Ensure report folder exists and use absolute path in case this method is run directly (bypassing Program.cs)
        var configuredFolder = string.IsNullOrWhiteSpace(LoadTestSettings.ReportFolder)
            ? "load_test_reports"
            : LoadTestSettings.ReportFolder;
        var fullReportFolder = Path.GetFullPath(configuredFolder);
        Directory.CreateDirectory(fullReportFolder);
        Log.Information("NBomber reports will be saved to {Folder}", fullReportFolder);

        // Optional: pre-seed users to reduce per-iteration registration overhead
        if (LoadTestSettings.AuthUsePreseed && !s_seeded)
        {
            try
            {
                Console.WriteLine($"👥 Pre-seeding users: count={LoadTestSettings.AuthSeedUsers}...");
                SeedUsersIfNeeded().GetAwaiter().GetResult();
                Console.WriteLine($"✅ Pre-seeded users: {s_userPool.Count}");
                s_seeded = true;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to pre-seed users");
            }
        }

        var scenario = Scenario.Create("auth_full_lifecycle", async context =>
            {
                try
                {
                    var httpClient = HttpClientFactory.Value;
                    string username;
                    string password;
                    bool usingPreseed = false;
                    bool registerOk = false;
                    bool loginOk = false;

                    // --- REGISTER ---
                    Interlocked.Increment(ref s_registerStats.Total);
                    if (LoadTestSettings.AuthUsePreseed && s_userPool.TryDequeue(out var creds))
                    {
                        username = creds.Username;
                        password = creds.Password;
                        usingPreseed = true;
                        registerOk = true; // count as successful register when using pre-seeded credentials
                        Interlocked.Increment(ref s_registerStats.Skipped); // skip actual registration
                    }
                    else
                    {
                        username = $"loadtest_user_{Guid.NewGuid():N}";
                        password = "LoadTest123!";
                        try
                        {
                            var swRegister = Stopwatch.StartNew();
                            var registerResponse = await httpClient.PostAsJsonAsync(
                                "api/auth/register",
                                new { username, password, roles = new[] { "User" } });
                            swRegister.Stop();
                            Interlocked.Add(ref s_registerStats.TotalMs, swRegister.ElapsedMilliseconds);
                            if (registerResponse.IsSuccessStatusCode)
                            {
                                Interlocked.Increment(ref s_registerStats.Success);
                                registerOk = true;
                            }
                            else
                            {
                                Interlocked.Increment(ref s_registerStats.Fail);
                                context.Logger.Error("Lifecycle step 1 (Register) failed: {Status}",
                                    registerResponse.StatusCode);
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            Interlocked.Increment(ref s_registerStats.Timeout);
                            Interlocked.Increment(ref s_scenarioTimeout);
                            context.Logger.Warning("Register: timeout");
                            return Response.Fail(statusCode: "01_REGISTER_TIMEOUT");
                        }
                        catch (Exception ex)
                        {
                            Interlocked.Increment(ref s_registerStats.Fail);
                            context.Logger.Error(ex, "Register: exception");
                        }
                    }

                    // --- LOGIN ---
                    Interlocked.Increment(ref s_loginStats.Total);
                    if (!registerOk)
                    {
                        Interlocked.Increment(ref s_loginStats.Skipped);
                        Interlocked.Increment(ref s_refreshStats.Skipped);
                        return Response.Fail(statusCode: "01_REGISTER_FAIL");
                    }
                    
                    HttpResponseMessage loginResponse = null;
                    try
                    {
                        var swLogin = Stopwatch.StartNew();
                        loginResponse = await httpClient.PostAsJsonAsync(
                            "api/auth/login",
                            new { username, password });
                        swLogin.Stop();
                        Interlocked.Add(ref s_loginStats.TotalMs, swLogin.ElapsedMilliseconds);
                        if (loginResponse.IsSuccessStatusCode)
                        {
                            Interlocked.Increment(ref s_loginStats.Success);
                            loginOk = true;
                        }
                        else
                        {
                            Interlocked.Increment(ref s_loginStats.Fail);
                            context.Logger.Error("Lifecycle step 2 (Login) failed: {Status}",
                                loginResponse.StatusCode);
                            Interlocked.Increment(ref s_refreshStats.Skipped);
                            return Response.Fail(statusCode: "02_LOGIN_FAIL");
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        Interlocked.Increment(ref s_loginStats.Timeout);
                        Interlocked.Increment(ref s_scenarioTimeout);
                        Interlocked.Increment(ref s_refreshStats.Skipped);
                        context.Logger.Warning("Login: timeout");
                        return Response.Fail(statusCode: "02_LOGIN_TIMEOUT");
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref s_loginStats.Fail);
                        Interlocked.Increment(ref s_refreshStats.Skipped);
                        context.Logger.Error(ex, "Login: exception");
                        return Response.Fail(statusCode: "02_LOGIN_EXCEPTION");
                    }

                    // --- REFRESH ---
                    Interlocked.Increment(ref s_refreshStats.Total);
                    string refreshToken;
                    try
                    {
                        var payload = await loginResponse.Content.ReadFromJsonAsync<AuthPayload>();
                        if (payload?.RefreshToken is null)
                        {
                            context.Logger.Error("Lifecycle step 3 (Get Token) failed: RefreshToken was null");
                            Interlocked.Increment(ref s_refreshStats.Fail);
                            return Response.Fail(statusCode: "03_TOKEN_MISSING");
                        }
                        refreshToken = payload.RefreshToken;
                    }
                    catch (Exception ex)
                    {
                        context.Logger.Error(ex, "Lifecycle step 3 (Parse Token) failed");
                        Interlocked.Increment(ref s_refreshStats.Fail);
                        return Response.Fail(statusCode: "03_TOKEN_PARSE");
                    }

                    await Task.Delay(20);

                    try
                    {
                        var swRefresh = Stopwatch.StartNew();
                        var refreshRequest = new RefreshTokenRequest(refreshToken);
                        var refreshResponse = await httpClient.PostAsJsonAsync(
                            "api/auth/refresh",
                            refreshRequest);
                        swRefresh.Stop();
                        Interlocked.Add(ref s_refreshStats.TotalMs, swRefresh.ElapsedMilliseconds);
                        if (refreshResponse.IsSuccessStatusCode)
                        {
                            Interlocked.Increment(ref s_refreshStats.Success);
                        }
                        else
                        {
                            Interlocked.Increment(ref s_refreshStats.Fail);
                            context.Logger.Warning("Refresh attempt 1 failed: {Status}", refreshResponse.StatusCode);
                            await Task.Delay(80);
                            
                            swRefresh = Stopwatch.StartNew();
                            refreshResponse = await httpClient.PostAsJsonAsync("api/auth/refresh", refreshRequest);
                            swRefresh.Stop();
                            Interlocked.Add(ref s_refreshStats.TotalMs, swRefresh.ElapsedMilliseconds);
                            if (refreshResponse.IsSuccessStatusCode)
                            {
                                Interlocked.Increment(ref s_refreshStats.Success);
                            }
                            else
                            {
                                Interlocked.Increment(ref s_refreshStats.Fail);
                                context.Logger.Error("Lifecycle step 4 (Refresh) failed: {Status}",
                                    refreshResponse.StatusCode);
                                return Response.Fail(statusCode: "04_REFRESH_FAIL");
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        Interlocked.Increment(ref s_refreshStats.Timeout);
                        Interlocked.Increment(ref s_scenarioTimeout);
                        context.Logger.Warning("Refresh: timeout");
                        return Response.Fail(statusCode: "04_REFRESH_TIMEOUT");
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref s_refreshStats.Fail);
                        context.Logger.Error(ex, "Refresh: exception");
                        return Response.Fail(statusCode: "04_REFRESH_EXCEPTION");
                    }

                    // --- LOGIN EXISTING ---
                    try
                    {
                        var loginExistingResponse = await httpClient.PostAsJsonAsync(
                            "api/auth/login",
                            new { username, password });
                        if (!loginExistingResponse.IsSuccessStatusCode)
                        {
                            context.Logger.Error("Lifecycle step 5 (Login Existing) failed: {Status}",
                                loginExistingResponse.StatusCode);
                            return Response.Fail(statusCode: "05_LOGIN_EXISTING");
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        context.Logger.Warning("Login Existing: timeout");
                        return Response.Fail(statusCode: "05_LOGIN_EXISTING_TIMEOUT");
                    }
                    catch (Exception ex)
                    {
                        context.Logger.Error(ex, "Login Existing: exception");
                        return Response.Fail(statusCode: "05_LOGIN_EXISTING_EXCEPTION");
                    }

                    _ = usingPreseed;
                    return Response.Ok();
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref s_scenarioTimeout);
                    context.Logger.Error(ex, "Unhandled exception in scenario");
                    return Response.Fail(statusCode: "00_UNHANDLED_EXCEPTION");
                }
            })
            .WithWarmUpDuration(System.Diagnostics.Debugger.IsAttached ? TimeSpan.Zero : LoadTestSettings.AuthWarmup)
            .WithLoadSimulations(
                Simulation.Inject(
                    rate: System.Diagnostics.Debugger.IsAttached ? 1 : LoadTestSettings.AuthLifecycleRate,
                    interval: System.Diagnostics.Debugger.IsAttached ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(1),
                    during: System.Diagnostics.Debugger.IsAttached ? TimeSpan.FromSeconds(30) : LoadTestSettings.AuthDuration)
                );

        NBomberRunner
            .RegisterScenarios(scenario)
            .WithTestSuite("chat-app")
            .WithTestName("auth-service-lifecycle")
            .WithReportFolder(fullReportFolder)
            .WithReportFileName("auth_lifecycle_test")
            .Run();

        // Print extended stats per endpoint
        Console.WriteLine("\n--- Auth API Endpoint Call Statistics ---");
        PrintEndpointStats("Register", s_registerStats);
        PrintEndpointStats("Login", s_loginStats);
        PrintEndpointStats("Refresh", s_refreshStats);
        Console.WriteLine($"Scenario: timeout={s_scenarioTimeout}");
        Log.Information("Auth lifecycle load test finished. ReportFolder={Folder}", fullReportFolder);
    }

    private static void PrintEndpointStats(string endpointName, EndpointStats stats)
    {
        var avg = stats.Success > 0 ? Math.Round((double)stats.TotalMs / stats.Success, 2) : 0.0;
        Console.WriteLine($"{endpointName,-10}: total={stats.Total}, success={stats.Success}, fail={stats.Fail}, skipped={stats.Skipped}, timeout={stats.Timeout}, avg={avg} ms");
    }

    private static async Task SeedUsersIfNeeded()
    {
        if (s_seeded || !LoadTestSettings.AuthUsePreseed) return;
        var httpClient = HttpClientFactory.Value;
        var total = LoadTestSettings.AuthSeedUsers;
        var batchSize = Math.Clamp(Environment.ProcessorCount * 4, 8, 128);
        var created = 0;

        for (int i = 0; i < total; i += batchSize)
        {
            var toCreate = Math.Min(batchSize, total - i);
            var tasks = new Task[toCreate];
            for (int j = 0; j < toCreate; j++)
            {
                var uname = $"seed_user_{Guid.NewGuid():N}";
                const string pwd = "LoadTest123!";
                tasks[j] = Task.Run(async () =>
                {
                    var resp = await httpClient.PostAsJsonAsync("api/auth/register", new { username = uname, password = pwd, roles = new[] { "User" } });
                    if (resp.IsSuccessStatusCode || (int)resp.StatusCode == 409)
                    {
                        s_userPool.Enqueue((uname, pwd));
                        Interlocked.Increment(ref created);
                    }
                    else
                    {
                        var body = await resp.Content.ReadAsStringAsync();
                        Log.Warning("Seed register failed: {Status} {Body}", resp.StatusCode, body);
                    }
                });
            }
            await Task.WhenAll(tasks);
            await Task.Delay(50);
        }
        Log.Information("Seeded users created: {Count}", created);
        s_seeded = true;
    }

    private sealed record AuthPayload(string Token, string RefreshToken, DateTime RefreshTokenExpiresAt);
    private sealed record RefreshTokenRequest(string RefreshToken);
}