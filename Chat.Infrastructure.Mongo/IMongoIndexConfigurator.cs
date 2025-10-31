using MongoDB.Driver;

namespace Chat.Infrastructure.Mongo;

/// <summary>
/// Implementations configure MongoDB indexes during application startup.
/// </summary>
public interface IMongoIndexConfigurator
{
    Task ConfigureAsync(IMongoDatabase database, CancellationToken cancellationToken = default);
}
