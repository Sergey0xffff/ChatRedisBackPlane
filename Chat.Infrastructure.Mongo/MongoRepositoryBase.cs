using MongoDB.Driver;
using MongoDB.Bson;

namespace Chat.Infrastructure.Mongo;

/// <summary>
/// Base repository for MongoDB operations (immediate writes, no buffering)
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
public abstract class MongoRepositoryBase<T> : IAsyncDisposable where T : class
{
    private readonly IMongoCollection<T> _collection;
    protected readonly IMongoDatabase Database;

    protected MongoRepositoryBase(IMongoDatabase database, string collectionName)
    {
        Database = database;
        _collection = database.GetCollection<T>(collectionName, null);
    }

    /// <summary>
    /// Get all entities
    /// </summary>
    public virtual async Task<List<T>> GetAllAsync()
    {
        return await _collection.Find(_ => true).ToListAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Get entity by ID
    /// </summary>
    public virtual async Task<T?> GetByIdAsync(string id)
    {
        var filter = BuildIdFilter(id);
        return await _collection.Find(filter).FirstOrDefaultAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Insert new entity (immediate)
    /// </summary>
    public virtual Task InsertAsync(T entity)
    {
        return _collection.InsertOneAsync(entity);
    }

    /// <summary>
    /// Update existing entity by id (immediate replace)
    /// </summary>
    public virtual Task UpdateAsync(string id, T entity)
    {
        var filter = BuildIdFilter(id);
        return _collection.ReplaceOneAsync(filter, entity, new ReplaceOptions { IsUpsert = false });
    }

    /// <summary>
    /// Partially updates fields of the entity identified by id (immediate)
    /// </summary>
    public virtual Task UpdateFieldsAsync(string id, UpdateDefinition<T> update)
    {
        var filter = BuildIdFilter(id);
        return _collection.UpdateOneAsync(filter, update, new UpdateOptions { IsUpsert = false });
    }

    /// <summary>
    /// Delete entity by ID
    /// </summary>
    public virtual Task DeleteAsync(string id)
    {
        var filter = BuildIdFilter(id);
        return _collection.DeleteOneAsync(filter);
    }

    /// <summary>
    /// Count entities
    /// </summary>
    public virtual Task<long> CountAsync()
    {
        return _collection.CountDocumentsAsync(_ => true);
    }

    /// <summary>
    /// Finds documents matching the specified filter and optional sort
    /// </summary>
    public virtual async Task<List<T>> FindAsync(
        FilterDefinition<T>? filter = null,
        SortDefinition<T>? sort = null,
        int? skip = null,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var findFluent = _collection.Find(filter ?? Builders<T>.Filter.Empty);

        if (sort is not null)
        {
            findFluent = findFluent.Sort(sort);
        }

        if (skip.HasValue)
        {
            findFluent = findFluent.Skip(skip.Value);
        }

        if (limit.HasValue)
        {
            findFluent = findFluent.Limit(limit.Value);
        }

        return await findFluent.ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds a single document matching the provided filter
    /// </summary>
    public virtual async Task<T?> FindOneAsync(
        FilterDefinition<T> filter,
        CancellationToken cancellationToken = default)
    {
        return await _collection.Find(filter).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds a single document matching the provided filter with custom options (e.g., collation)
    /// </summary>
    public virtual async Task<T?> FindOneAsync(
        FilterDefinition<T> filter,
        FindOptions<T, T>? options,
        CancellationToken cancellationToken = default)
    {
        using var cursor = await _collection.FindAsync(filter, options, cancellationToken).ConfigureAwait(false);
        return await cursor.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes all documents that match the provided filter
    /// </summary>
    public virtual async Task<long> DeleteManyAsync(
        FilterDefinition<T> filter,
        CancellationToken cancellationToken = default)
    {
        var result = await _collection.DeleteManyAsync(filter, cancellationToken).ConfigureAwait(false);
        return result.DeletedCount;
    }

    public virtual ValueTask DisposeAsync()
    {
        // No resources to dispose
        return ValueTask.CompletedTask;
    }

    protected static FilterDefinition<T> BuildIdFilter(string id)
    {
        // If id looks like an ObjectId, compare as ObjectId to match Mongo _id type
        return ObjectId.TryParse(id, out var oid)
            ? Builders<T>.Filter.Eq("_id", oid)
            : Builders<T>.Filter.Eq("_id", id);
    }
}
