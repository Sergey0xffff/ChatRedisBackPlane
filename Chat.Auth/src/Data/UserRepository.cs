using System;
using System.Diagnostics;
using Chat.Auth.Diagnostics;
using Chat.Domain.Models;
using Chat.Infrastructure.Diagnostics;
using Chat.Infrastructure.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;
using Serilog;
using OpenTelemetry.Trace;

namespace Chat.Auth.Data;

public class UserRepository : MongoRepositoryBase<User>, IUserRepository
{
    private readonly IAppTracer _tracer;
    public UserRepository(IMongoDatabase database, IAppTracer tracer)
        : base(database, "users")
    {
        _tracer = tracer;
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        using var activity = _tracer.StartActivity("db.query.get_by_username", ActivityKind.Client);
        activity?.SetTag("db.username", username);

        try
        {
            // Case-insensitive search by username using base.FindOneAsync with collation
            var filter = Builders<User>.Filter.Eq(u => u.Username, username);
            var options = new FindOptions<User> { Collation = new Collation("en", strength: CollationStrength.Secondary) };
            var result = await base.FindOneAsync(filter, options).ConfigureAwait(false);
            activity?.SetTag("db.result_found", result != null);
            return result;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName)])));
            throw;
        }
    }

    public async Task<User?> GetByRefreshTokenAsync(string refreshToken)
    {
        using var activity = _tracer.StartActivity("db.query.get_by_refresh_token", ActivityKind.Client);
        activity?.SetTag("db.refresh_token_length", refreshToken?.Length ?? 0);

        try
        {
            var filter = Builders<User>.Filter.Eq(u => u.RefreshToken, refreshToken);
            var result = await base.FindOneAsync(filter).ConfigureAwait(false);
            activity?.SetTag("db.result_found", result != null);
            return result;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName)])));
            throw;
        }
    }

    public async Task CreateAsync(User user)
    {
        using var activity = _tracer.StartActivity("db.insert.user", ActivityKind.Client);
        activity?.SetTag("db.username", user.Username);

        try
        {
            // Ensure Id is set to a new ObjectId string so tests can update using the same instance
            if (string.IsNullOrWhiteSpace(user.Id))
            {
                user.Id = ObjectId.GenerateNewId().ToString();
            }
            activity?.SetTag("db.user_id", user.Id);

            await base.InsertAsync(user).ConfigureAwait(false);
            activity?.SetStatus(ActivityStatusCode.Ok);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName)])));
            throw;
        }
    }

    public async Task UpdateAsync(User user)
    {
        using var activity = _tracer.StartActivity("db.update.user", ActivityKind.Client);
        activity?.SetTag("db.user_id", user.Id);

        try
        {
            if (string.IsNullOrWhiteSpace(user.Id))
            {
                throw new ArgumentException("User Id cannot be null or empty.", nameof(user));
            }

            // Use base update by id
            var resultTask = base.UpdateAsync(user.Id, user);
            await resultTask.ConfigureAwait(false);
            activity?.SetStatus(ActivityStatusCode.Ok);
            Log.Debug("UserRepository.UpdateAsync executed for {UserId}", user.Id);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName)])));
            throw;
        }
    }

    public async Task UpdateRefreshTokenAsync(string userId, string? refreshToken, DateTime? refreshTokenExpiresAt)
    {
        using var activity = _tracer.StartActivity("db.update.refresh_token", ActivityKind.Client);
        activity?.SetTag("db.user_id", userId);
        activity?.SetTag("db.refresh_token_length", refreshToken?.Length ?? 0);

        try
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("Value cannot be null or whitespace.", nameof(userId));
            }

            var update = Builders<User>.Update
                .Set(u => u.RefreshToken, refreshToken)
                .Set(u => u.RefreshTokenExpiresAt, refreshTokenExpiresAt);

            await base.UpdateFieldsAsync(userId, update).ConfigureAwait(false);
            activity?.SetStatus(ActivityStatusCode.Ok);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName)])));
            throw;
        }
    }
}
