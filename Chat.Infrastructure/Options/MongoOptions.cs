using System;
using System.ComponentModel.DataAnnotations;

namespace Chat.Infrastructure.Options;

public class MongoOptions
{
    [Required]
    public string ConnectionString { get; set; } = "mongodb://localhost:27017";

    [Required]
    public string Database { get; set; } = "chat_db";

    public void ApplyEnvironmentOverrides()
    {
        var connectionString = Environment.GetEnvironmentVariable("MONGO_CONN")
            ?? Environment.GetEnvironmentVariable("MONGODB_CONNECTION")
            ?? Environment.GetEnvironmentVariable("CONNECTIONSTRINGS__MONGODB")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__MongoDB");

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            ConnectionString = connectionString.Trim();
        }

        var database = Environment.GetEnvironmentVariable("MONGO_DATABASE")
            ?? Environment.GetEnvironmentVariable("MONGODB_DATABASE");

        if (!string.IsNullOrWhiteSpace(database))
        {
            Database = database.Trim();
        }
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new InvalidOperationException("MongoDB connection string must be provided.");
        }

        if (string.IsNullOrWhiteSpace(Database))
        {
            throw new InvalidOperationException("MongoDB database name must be provided.");
        }
    }
}
