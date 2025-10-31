using Chat.Domain.Models;
using Chat.Infrastructure.Mongo;
using MongoDB.Driver;
using Serilog;

namespace Chat.Auth.Data;

public sealed class UserIndexConfigurator : IMongoIndexConfigurator
{
    public async Task ConfigureAsync(IMongoDatabase database, CancellationToken cancellationToken = default)
    {
        var collection = database.GetCollection<User>("users");

        await CreateIndexAsync(
            collection,
            new CreateIndexModel<User>(
                Builders<User>.IndexKeys.Ascending(u => u.Username),
                new CreateIndexOptions { Name = "idx_username", Unique = true }),
            "username",
            cancellationToken);

        await CreateIndexAsync(
            collection,
            new CreateIndexModel<User>(
                Builders<User>.IndexKeys.Ascending(u => u.RefreshToken),
                new CreateIndexOptions { Name = "idx_refresh_token", Sparse = true }),
            "refresh token",
            cancellationToken);
    }

    private static async Task CreateIndexAsync(
        IMongoCollection<User> collection,
        CreateIndexModel<User> indexModel,
        string indexDescription,
        CancellationToken cancellationToken)
    {
        try
        {
            await collection.Indexes.CreateOneAsync(indexModel, cancellationToken: cancellationToken);
        }
        catch (MongoCommandException ex) when (ex.CodeName == "IndexOptionsConflict")
        {
            Log.Warning(ex, "Mongo index for {Index} already exists with different options.", indexDescription);
        }
        catch (MongoCommandException ex) when (ex.Code == 11000 || ex.Code == 85)
        {
            Log.Error(ex, "Failed to create {Index} index due to duplicate data. Please resolve duplicates and restart.", indexDescription);
            throw;
        }
    }
}
