using Chat.Server.Data;
using Chat.Server.Grains;
using Chat.Domain.Models;
using FluentAssertions;
using Moq;
using Orleans;
using Orleans.Runtime;
using Xunit;

namespace Chat.Server.Tests.Grains;

public class ChatGrainTests
{
    private readonly Mock<IChatMessageRepository> _mockRepository;
    private readonly ChatGrain _chatGrain;
    private readonly string _chatId = "test-chat-id";

    public ChatGrainTests()
    {
        _mockRepository = new Mock<IChatMessageRepository>();
        _chatGrain = new ChatGrain(_mockRepository.Object);

        // Setup grain context with primary key
        var mockGrainContext = new Mock<IGrainContext>();
        mockGrainContext.Setup(x => x.GrainId).Returns(GrainId.Create("chat", _chatId));
        typeof(Grain).GetProperty("GrainContext")!.SetValue(_chatGrain, mockGrainContext.Object);
    }

    [Fact]
    public async Task SendMessage_ShouldSaveMessageWithCorrectData()
    {
        // Arrange
        var username = "TestUser";
        var text = "Hello World";

        // Act
        await _chatGrain.SendMessage(username, text);

        // Assert
        _mockRepository.Verify(
            repo => repo.SaveMessageAsync(It.Is<ChatMessage>(msg =>
                msg.ChatId == _chatId &&
                msg.SenderId == username &&
                msg.Text == text &&
                msg.CreatedAt <= DateTime.UtcNow
            )),
            Times.Once
        );
    }

    [Fact]
    public async Task GetMessages_WithoutParameters_ShouldReturnPagedMessages()
    {
        // Arrange
        var expectedMessages = new List<ChatMessage>
        {
            new() { Id = "1", ChatId = _chatId, SenderId = "User1", Text = "Message 1", CreatedAt = DateTime.UtcNow.AddMinutes(-5) },
            new() { Id = "2", ChatId = _chatId, SenderId = "User2", Text = "Message 2", CreatedAt = DateTime.UtcNow.AddMinutes(-4) },
            new() { Id = "3", ChatId = _chatId, SenderId = "User3", Text = "Message 3", CreatedAt = DateTime.UtcNow.AddMinutes(-3) }
        };

        _mockRepository
            .Setup(repo => repo.GetMessagesAsync(_chatId, 1, 50, null))
            .ReturnsAsync(expectedMessages);

        // Act
        var result = await _chatGrain.GetMessages(1, 50);

        // Assert
        result.Should().BeEquivalentTo(expectedMessages);
        _mockRepository.Verify(repo => repo.GetMessagesAsync(_chatId, 1, 50, null), Times.Once);
    }

    [Fact]
    public async Task GetMessages_WithSearchString_ShouldPassSearchToRepository()
    {
        // Arrange
        var search = "test";
        var expectedMessages = new List<ChatMessage>
        {
            new() { Id = "1", ChatId = _chatId, SenderId = "User1", Text = "This is a test", CreatedAt = DateTime.UtcNow }
        };

        _mockRepository
            .Setup(repo => repo.GetMessagesAsync(_chatId, 1, 50, search))
            .ReturnsAsync(expectedMessages);

        // Act
        var result = await _chatGrain.GetMessages(1, 50, search);

        // Assert
        result.Should().BeEquivalentTo(expectedMessages);
        _mockRepository.Verify(repo => repo.GetMessagesAsync(_chatId, 1, 50, search), Times.Once);
    }

    [Fact]
    public async Task GetMessages_WithPageAndLimit_ShouldRequestCorrectRange()
    {
        // Arrange
        var page = 2;
        var limit = 20;
        var expectedMessages = new List<ChatMessage>();

        _mockRepository
            .Setup(repo => repo.GetMessagesAsync(_chatId, page, limit, null))
            .ReturnsAsync(expectedMessages);

        // Act
        var result = await _chatGrain.GetMessages(page, limit);

        // Assert
        result.Should().BeEmpty();
        _mockRepository.Verify(repo => repo.GetMessagesAsync(_chatId, page, limit, null), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SendMessage_WithEmptyText_ShouldStillSaveMessage(string text)
    {
        // Arrange
        var username = "TestUser";

        // Act
        await _chatGrain.SendMessage(username, text);

        // Assert
        _mockRepository.Verify(
            repo => repo.SaveMessageAsync(It.Is<ChatMessage>(msg =>
                msg.ChatId == _chatId &&
                msg.SenderId == username &&
                msg.Text == text
            )),
            Times.Once
        );
    }

    [Fact]
    public async Task SendMessage_ShouldSetTimestampToUtcNow()
    {
        // Arrange
        var username = "TestUser";
        var text = "Test message";
        var beforeCall = DateTime.UtcNow;

        // Act
        await _chatGrain.SendMessage(username, text);

        var afterCall = DateTime.UtcNow;

        // Assert
        _mockRepository.Verify(
            repo => repo.SaveMessageAsync(It.Is<ChatMessage>(msg =>
                msg.CreatedAt >= beforeCall &&
                msg.CreatedAt <= afterCall
            )),
            Times.Once
        );
    }
}
