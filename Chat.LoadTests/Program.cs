using Chat.LoadTests;

using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var reportFolder = LoadTestSettings.ReportFolder;
Directory.CreateDirectory(reportFolder);

var logFilePath = Path.Combine(reportFolder, "loadtests.log");

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("NBomber", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("application", "chat-loadtests")
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(new CompactJsonFormatter(), logFilePath, rollingInterval: RollingInterval.Day, shared: true)
    .CreateLogger();

var authUrl = Environment.GetEnvironmentVariable("AUTH_URL") ?? "http://localhost:5003";
var chatServerUrl = Environment.GetEnvironmentVariable("CHAT_SERVER_URL") ?? "http://localhost:5002";
var chatHubPath = Environment.GetEnvironmentVariable("CHAT_HUB_PATH") ?? "/chat";

try
{
    Console.WriteLine("╔════════════════════════════════════════════════════════╗");
    Console.WriteLine("║     Chat Application - Load Testing Suite             ║");
    Console.WriteLine("╚════════════════════════════════════════════════════════╝");
    Console.WriteLine();

    Log.Information("Load testing suite started. AuthUrl={AuthUrl}, ChatHubUrl={ChatHubUrl}", authUrl, $"{chatServerUrl}{chatHubPath}");

    Console.WriteLine($"Auth API URL: {authUrl}");
    Console.WriteLine($"Chat Hub URL: {chatServerUrl}{chatHubPath}");
    Console.WriteLine();

    RunAllTests();
    Finish();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Load testing suite terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

static void RunAllTests()
{
    Log.Information("Starting Auth load tests");
    Console.WriteLine("════════════════════════════════════════════════════════");
    AuthLoadTests.Run();

    Log.Information("Starting SignalR load tests");
    Console.WriteLine("\n════════════════════════════════════════════════════════\n");
    SignalRLoadTests.Run();
}

static void Finish()
{
    Log.Information("Load tests completed successfully. ReportsDirectory={ReportDir}", LoadTestSettings.ReportFolder);
    Console.WriteLine($"\n✅ Load tests completed! Check '{LoadTestSettings.ReportFolder}' folder for detailed results.");
}
