using Chat.Infrastructure.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Chat.Infrastructure.Mongo.Extensions;

/// <summary>
/// Extension methods for configuring MongoDB services
/// </summary>
public static class MongoExtensions
{
    /// <summary>
    /// Adds MongoDB client and database to the service collection
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="config">Configuration</param>
    /// <param name="connectionStringName">Connection string name (default: "chatdb")</param>
    /// <param name="databaseName">Database name (default: "chat_db")</param>
    /// <param name="configureRepositories">Optional action to register repositories</param>
    public static IServiceCollection AddMongo(
        this IServiceCollection services,
        IConfiguration config,
        string connectionStringName = "chatdb",
        string? databaseName = null,
        Action<IServiceCollection>? configureRepositories = null)
    {
        // Prepare MongoDB options
        var mongoOptions = new MongoOptions();
        config.GetSection("Mongo").Bind(mongoOptions);
        mongoOptions.ConnectionString = config.GetConnectionString(connectionStringName)
            ?? config.GetConnectionString("MongoDB")
            ?? mongoOptions.ConnectionString;
        mongoOptions.Database = databaseName
            ?? config.GetValue<string>("MongoDatabase")
            ?? mongoOptions.Database;
        mongoOptions.ApplyEnvironmentOverrides();
        mongoOptions.Validate();

        services.AddSingleton(mongoOptions);

        // Register MongoClient as singleton
        services.AddSingleton<IMongoClient>(sp =>
        {
            // Build MongoClientSettings from connection string so we can tune pool settings
            var settings = MongoClientSettings.FromConnectionString(mongoOptions.ConnectionString);

            // Allow tuning pool size via environment variables
            var maxPoolEnv = Environment.GetEnvironmentVariable("MONGO_MAX_POOL_SIZE");
            if (int.TryParse(maxPoolEnv, out var maxPool) && maxPool > 0)
            {
                settings.MaxConnectionPoolSize = maxPool;
            }
            else
            {
                // sensible default for load tests
                settings.MaxConnectionPoolSize = 200;
            }

            var minPoolEnv = Environment.GetEnvironmentVariable("MONGO_MIN_POOL_SIZE");
            if (int.TryParse(minPoolEnv, out var minPool) && minPool >= 0)
            {
                settings.MinConnectionPoolSize = minPool;
            }

            // Optional: reduce wait queue timeout to fail fast under extreme load (configurable)
            var waitQueueMsEnv = Environment.GetEnvironmentVariable("MONGO_WAIT_QUEUE_TIMEOUT_MS");
            if (int.TryParse(waitQueueMsEnv, out var waitQueueMs) && waitQueueMs > 0)
            {
                settings.WaitQueueTimeout = TimeSpan.FromMilliseconds(waitQueueMs);
            }

            return new MongoClient(settings);
        });

        // Register IMongoDatabase as singleton
        services.AddSingleton<IMongoDatabase>(sp =>
        {
            var client = sp.GetRequiredService<IMongoClient>();
            return client.GetDatabase(mongoOptions.Database);
        });

        // Allow caller to register custom repositories and index configurators
        configureRepositories?.Invoke(services);

        // Ensure registered indexes are created on application startup
        services.AddHostedService<MongoIndexInitializerHostedService>();

        return services;
    }

    /// <summary>
    /// Adds MongoDB client only (without IMongoDatabase)
    /// Useful when each repository needs different database
    /// </summary>
    public static IServiceCollection AddMongoClient(
        this IServiceCollection services,
        IConfiguration config,
        string connectionStringName = "chatdb")
    {
        services.AddSingleton<IMongoClient>(sp =>
        {
            var envConn = Environment.GetEnvironmentVariable("MONGO_CONN");
            var conn = envConn
                ?? config.GetConnectionString(connectionStringName)
                ?? config.GetConnectionString("MongoDB")
                ?? "mongodb://localhost:27017";

            return new MongoClient(conn);
        });

        return services;
    }

    /// <summary>
    /// Gets a typed MongoDB collection
    /// </summary>
    public static IMongoCollection<T> GetCollection<T>(this IMongoDatabase database, string? collectionName = null)
    {
        var name = collectionName ?? typeof(T).Name.ToLower() + "s";
        return database.GetCollection<T>(name);
    }
}
