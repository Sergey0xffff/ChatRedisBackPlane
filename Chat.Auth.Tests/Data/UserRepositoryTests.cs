#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Chat.Auth.Data;
using Chat.Auth.Tests;
using Chat.Infrastructure.Diagnostics;
using Chat.Domain.Models;
using FluentAssertions;
using MongoDB.Bson; // for ObjectId
using MongoDB.Driver;
using Xunit;

namespace Chat.Auth.Tests.Data;

/// <summary>
/// Integration tests for UserRepository using real MongoDB instance.
/// NOTE: These tests require MongoDB to be running on mongodb://localhost:27017
/// You can start MongoDB with: docker-compose up -d mongodb
/// </summary>
public class UserRepositoryTests : IAsyncLifetime
{
    private readonly IMongoClient _mongoClient;
    private readonly IMongoDatabase _database;
    private readonly UserRepository _repository;
    private readonly string _testDatabaseName;

    public UserRepositoryTests()
    {
        _testDatabaseName = $"test_auth_db_{Guid.NewGuid():N}";

        // Try to connect to MongoDB with or without authentication
        var connectionString = Environment.GetEnvironmentVariable("MONGODB_CONNECTION_STRING")
                             ?? "mongodb://admin:password123@localhost:27017/?authSource=admin";

        _mongoClient = new MongoClient(connectionString);
        _database = _mongoClient.GetDatabase(_testDatabaseName);

        _repository = new UserRepository(_database, new NoopTracer());
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _mongoClient.DropDatabaseAsync(_testDatabaseName);
    }

    [IntegrationFact]
    public async Task CreateAsync_ShouldPersistUser()
    {
        // Arrange
        var user = new User
        {
            Username = "testuser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("password123"),
            Roles = new List<string> { "User" }
        };

        // Act
        await _repository.CreateAsync(user);

        // Assert
        var savedUser = await _repository.GetByUsernameAsync("testuser");
        savedUser.Should().NotBeNull();
        savedUser!.Username.Should().Be("testuser");
        savedUser.Roles.Should().Contain("User");
    }

    [IntegrationFact]
    public async Task GetByUsernameAsync_ShouldReturnUser()
    {
        // Arrange
        var user = new User
        {
            Username = "existinguser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("password"),
            Roles = new List<string> { "User", "Admin" }
        };
        await _repository.CreateAsync(user);

        // Act
        var result = await _repository.GetByUsernameAsync("existinguser");

        // Assert
        result.Should().NotBeNull();
        result!.Username.Should().Be("existinguser");
        result.Roles.Should().HaveCount(2);
        result.Roles.Should().Contain("User");
        result.Roles.Should().Contain("Admin");
    }

    [IntegrationFact]
    public async Task GetByUsernameAsync_ShouldReturnNull_WhenUserNotFound()
    {
        // Act
        var result = await _repository.GetByUsernameAsync("nonexistent");

        // Assert
        result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task UpdateAsync_ShouldUpdateUserData()
    {
        // Arrange
        var user = new User
        {
            Username = "updateuser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("oldpass"),
            Roles = new List<string> { "User" }
        };
        await _repository.CreateAsync(user);

        // Act
        user.Roles = new List<string> { "User", "Admin" };
        user.RefreshToken = "new_refresh_token";
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(7);
        await _repository.UpdateAsync(user);

        // Assert
        var updated = await _repository.GetByUsernameAsync("updateuser");
        updated.Should().NotBeNull();
        updated!.Roles.Should().Contain("Admin");
        updated.RefreshToken.Should().Be("new_refresh_token");
        updated.RefreshTokenExpiresAt.Should().NotBeNull();
    }

    [IntegrationFact]
    public async Task GetByRefreshTokenAsync_ShouldReturnUser()
    {
        // Arrange
        var refreshToken = Guid.NewGuid().ToString();
        var user = new User
        {
            Username = "tokenuser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pass"),
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(7)
        };
        await _repository.CreateAsync(user);

        // Act
        var result = await _repository.GetByRefreshTokenAsync(refreshToken);

        // Assert
        result.Should().NotBeNull();
        result!.Username.Should().Be("tokenuser");
        result.RefreshToken.Should().Be(refreshToken);
    }

    [IntegrationFact]
    public async Task GetByRefreshTokenAsync_ShouldReturnNull_WhenTokenNotFound()
    {
        // Act
        var result = await _repository.GetByRefreshTokenAsync("invalid_token");

        // Assert
        result.Should().BeNull();
    }

    [IntegrationFact]
    public async Task Username_ShouldBeCaseInsensitive()
    {
        // Arrange
        var user = new User
        {
            Username = "TestUser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pass")
        };
        await _repository.CreateAsync(user);

        // Act
        var result1 = await _repository.GetByUsernameAsync("testuser");
        var result2 = await _repository.GetByUsernameAsync("TESTUSER");
        var result3 = await _repository.GetByUsernameAsync("TestUser");

        // Assert
        result1.Should().NotBeNull();
        result2.Should().NotBeNull();
        result3.Should().NotBeNull();
        result1!.Id.Should().Be(result2!.Id).And.Be(result3!.Id);
    }

    [IntegrationFact]
    public async Task CreateAsync_WithSpecialCharactersInUsername_ShouldWork()
    {
        // Arrange
        var user = new User
        {
            Username = "user@email.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pass")
        };

        // Act
        await _repository.CreateAsync(user);

        // Assert
        var result = await _repository.GetByUsernameAsync("user@email.com");
        result.Should().NotBeNull();
        result!.Username.Should().Be("user@email.com");
    }

    [IntegrationFact]
    public async Task RefreshToken_ShouldBeUpdatable()
    {
        // Arrange
        var user = new User
        {
            Username = "refreshuser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pass"),
            RefreshToken = "old_token",
            RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(1)
        };
        await _repository.CreateAsync(user);

        // Act - Update with new token
        user.RefreshToken = "new_token";
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(7);
        await _repository.UpdateAsync(user);

        // Assert
        var oldResult = await _repository.GetByRefreshTokenAsync("old_token");
        var newResult = await _repository.GetByRefreshTokenAsync("new_token");

        oldResult.Should().BeNull();
        newResult.Should().NotBeNull();
        newResult!.Username.Should().Be("refreshuser");
    }

    [IntegrationFact]
    public async Task UpdateAsync_ShouldPersist_RefreshFields_WhenIdIsObjectIdString()
    {
        // Arrange: create user (Mongo will assign ObjectId to _id)
        var user = new User
        {
            Username = $"objid_user_{Guid.NewGuid():N}",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pass")
        };
        await _repository.CreateAsync(user);

        // Fetch back to ensure Id is populated and convertible to ObjectId
        var created = await _repository.GetByUsernameAsync(user.Username);
        created.Should().NotBeNull();
        created!.Id.Should().NotBeNullOrEmpty();
        ObjectId.TryParse(created.Id, out var oid).Should().BeTrue();

        // Act: update refresh fields and call UpdateAsync
        var newToken = Guid.NewGuid().ToString("N");
        var newExpiry = DateTime.UtcNow.AddDays(3);
        created.RefreshToken = newToken;
        created.RefreshTokenExpiresAt = newExpiry;
        await _repository.UpdateAsync(created);

        // Assert: read directly by _id(ObjectId) to ensure replace matched and fields persisted
        var collection = _database.GetCollection<User>("users");
        var dbUser = await collection.Find(Builders<User>.Filter.Eq("_id", oid)).FirstOrDefaultAsync();
        dbUser.Should().NotBeNull();
        dbUser!.RefreshToken.Should().Be(newToken);
        dbUser.RefreshTokenExpiresAt.Should().NotBeNull();
        dbUser.RefreshTokenExpiresAt!.Value.ToUniversalTime().Should().BeCloseTo(newExpiry, TimeSpan.FromSeconds(2));
    }
}
