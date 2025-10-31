using Chat.Server.Data;
using Chat.Domain.Models;
using FluentAssertions;
using MongoDB.Driver;
using Moq;
using Xunit;

namespace Chat.Server.Tests.Integration;

/// <summary>
/// Integration tests for ChatMessageRepository using real MongoDB instance.
/// NOTE: These tests require MongoDB to be running on mongodb://localhost:27017
/// You can start MongoDB with: docker-compose up -d mongodb
/// </summary>
public class ChatMessageRepositoryTests : IAsyncLifetime
{
    private readonly IMongoClient _mongoClient;
    private readonly IMongoDatabase _database;
    private readonly ChatMessageRepository _repository;
    private readonly string _testDatabaseName;
    private readonly string _testChatId = $"test-chat-{Guid.NewGuid():N}";

    public ChatMessageRepositoryTests()
    {
        _testDatabaseName = $"test_chat_db_{Guid.NewGuid():N}";

        // Try to connect to MongoDB with or without authentication
        var connectionString = Environment.GetEnvironmentVariable("MONGODB_CONNECTION_STRING")
                             ?? "mongodb://admin:password123@localhost:27017/?authSource=admin";

        _mongoClient = new MongoClient(connectionString);
        _database = _mongoClient.GetDatabase(_testDatabaseName);

        // Create mock logger for integration tests
        var mockLogger = new Mock<Microsoft.Extensions.Logging.ILogger<ChatMessageRepository>>();
        _repository = new ChatMessageRepository(_database, mockLogger.Object);
    }

    public Task InitializeAsync()
    {
        // Setup runs before each test
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        // Cleanup: drop test database after tests
        await _mongoClient.DropDatabaseAsync(_testDatabaseName);
    }

    [IntegrationFact]
    public async Task SaveMessageAsync_ShouldPersistMessageToDatabase()
    {
        // Arrange
        var message = new ChatMessage
        {
            ChatId = _testChatId,
            SenderId = "TestUser",
            Text = "Test message",
            CreatedAt = DateTime.UtcNow
        };

        // Act
        await _repository.SaveMessageAsync(message);

        // Assert: read via repository to ensure buffered writes are flushed before read
        var messages = await _repository.GetMessagesAsync(_testChatId, 1, 10);
        var savedMessage = messages.FirstOrDefault(m => m.SenderId == "TestUser");

        savedMessage.Should().NotBeNull();
        savedMessage!.SenderId.Should().Be("TestUser");
        savedMessage.Text.Should().Be("Test message");
        savedMessage.CreatedAt.Should().BeCloseTo(message.CreatedAt, TimeSpan.FromSeconds(1));
    }

    [IntegrationFact]
    public async Task GetMessagesAsync_ShouldReturnMessagesInDescendingOrder()
    {
        // Arrange
        var messages = new[]
        {
            new ChatMessage { ChatId = _testChatId, SenderId = "User1", Text = "Message 1", CreatedAt = DateTime.UtcNow.AddMinutes(-10) },
            new ChatMessage { ChatId = _testChatId, SenderId = "User2", Text = "Message 2", CreatedAt = DateTime.UtcNow.AddMinutes(-5) },
            new ChatMessage { ChatId = _testChatId, SenderId = "User3", Text = "Message 3", CreatedAt = DateTime.UtcNow }
        };

        foreach (var msg in messages)
        {
            await _repository.SaveMessageAsync(msg);
        }

        // Act
        var result = await _repository.GetMessagesAsync(_testChatId, 1, 10);

        // Assert
        result.Should().HaveCount(3);
        result[0].Text.Should().Be("Message 3"); // Most recent first
        result[1].Text.Should().Be("Message 2");
        result[2].Text.Should().Be("Message 1");
    }

    [IntegrationFact]
    public async Task GetMessagesAsync_WithPagination_ShouldReturnCorrectPage()
    {
        // Arrange
        for (int i = 1; i <= 15; i++)
        {
            await _repository.SaveMessageAsync(new ChatMessage
            {
                ChatId = _testChatId,
                SenderId = $"User{i}",
                Text = $"Message {i}",
                CreatedAt = DateTime.UtcNow.AddMinutes(-i)
            });
        }

        // Act
        var page1 = await _repository.GetMessagesAsync(_testChatId, 1, 5);
        var page2 = await _repository.GetMessagesAsync(_testChatId, 2, 5);
        var page3 = await _repository.GetMessagesAsync(_testChatId, 3, 5);

        // Assert
        page1.Should().HaveCount(5);
        page2.Should().HaveCount(5);
        page3.Should().HaveCount(5);

        // Verify no overlap
        page1.Select(m => m.Text).Should().NotIntersectWith(page2.Select(m => m.Text));
        page2.Select(m => m.Text).Should().NotIntersectWith(page3.Select(m => m.Text));
    }

    [IntegrationFact]
    public async Task GetMessagesAsync_WithSearch_ShouldReturnMatchingMessages()
    {
        // Arrange
        var messages = new[]
        {
            new ChatMessage { ChatId = _testChatId, SenderId = "User1", Text = "Hello world", CreatedAt = DateTime.UtcNow.AddMinutes(-3) },
            new ChatMessage { ChatId = _testChatId, SenderId = "User2", Text = "Testing search", CreatedAt = DateTime.UtcNow.AddMinutes(-2) },
            new ChatMessage { ChatId = _testChatId, SenderId = "User3", Text = "Another test message", CreatedAt = DateTime.UtcNow.AddMinutes(-1) }
        };

        foreach (var msg in messages)
        {
            await _repository.SaveMessageAsync(msg);
        }

        // Act
        var result = await _repository.GetMessagesAsync(_testChatId, 1, 10, "test");

        // Assert
        result.Should().HaveCount(2);
        result.Should().Contain(m => m.Text.Contains("Testing"));
        result.Should().Contain(m => m.Text.Contains("test message"));
    }

    [IntegrationFact]
    public async Task GetMessagesAsync_WithCaseInsensitiveSearch_ShouldReturnMatchingMessages()
    {
        // Arrange
        var message = new ChatMessage
        {
            ChatId = _testChatId,
            SenderId = "User1",
            Text = "Hello World",
            CreatedAt = DateTime.UtcNow
        };
        await _repository.SaveMessageAsync(message);

        // Act
        var result = await _repository.GetMessagesAsync(_testChatId, 1, 10, "hello");

        // Assert
        result.Should().HaveCount(1);
        result[0].Text.Should().Be("Hello World");
    }

    [IntegrationFact]
    public async Task DeleteMessagesForChatAsync_ShouldRemoveAllMessages()
    {
        // Arrange
        var messages = new[]
        {
            new ChatMessage { ChatId = _testChatId, SenderId = "User1", Text = "Message 1", CreatedAt = DateTime.UtcNow },
            new ChatMessage { ChatId = _testChatId, SenderId = "User2", Text = "Message 2", CreatedAt = DateTime.UtcNow },
            new ChatMessage { ChatId = _testChatId, SenderId = "User3", Text = "Message 3", CreatedAt = DateTime.UtcNow }
        };

        foreach (var msg in messages)
        {
            await _repository.SaveMessageAsync(msg);
        }

        // Act
        await _repository.DeleteMessagesForChatAsync(_testChatId);

        // Assert
        var result = await _repository.GetMessagesAsync(_testChatId, 1, 10);
        result.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task SaveMessageAsync_WithSpecialCharacters_ShouldPersistCorrectly()
    {
        // Arrange
        var message = new ChatMessage
        {
            ChatId = _testChatId,
            SenderId = "User@#$%",
            Text = "Special chars: <>&\"'{}[]",
            CreatedAt = DateTime.UtcNow
        };

        // Act
        await _repository.SaveMessageAsync(message);

        // Assert
        var result = await _repository.GetMessagesAsync(_testChatId, 1, 10);
        result.Should().HaveCount(1);
        result[0].SenderId.Should().Be("User@#$%");
        result[0].Text.Should().Be("Special chars: <>&\"'{}[]");
    }

    [IntegrationFact]
    public async Task GetMessagesAsync_WhenEmpty_ShouldReturnEmptyList()
    {
        // Act
        var result = await _repository.GetMessagesAsync(_testChatId, 1, 10);

        // Assert
        result.Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task GetMessagesAsync_WithPageBeyondResults_ShouldReturnEmptyList()
    {
        // Arrange
        await _repository.SaveMessageAsync(new ChatMessage
        {
            ChatId = _testChatId,
            SenderId = "User1",
            Text = "Only message",
            CreatedAt = DateTime.UtcNow
        });

        // Act
        var result = await _repository.GetMessagesAsync(_testChatId, 10, 10); // Page far beyond data

        // Assert
        result.Should().BeEmpty();
    }
}
