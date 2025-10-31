using Chat.Server.Data;
using Chat.Server.Grains;
using Chat.Server.Hub;
using Chat.Domain.Models;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Moq;
using Orleans;
using Xunit;
using Chat.Infrastructure.Diagnostics;

namespace Chat.Server.Tests.Hub;

public class ChatHubTests
{
    private readonly Mock<IGrainFactory> _mockGrainFactory;
    private readonly Mock<IChatMessageRepository> _mockRepository;
    private readonly Mock<IHubCallerClients<IChatClient>> _mockClients;
    private readonly Mock<HubCallerContext> _mockContext;
    private readonly Mock<IChatClient> _mockCaller;
    private readonly Mock<IChatClient> _mockGroupClients;
    private readonly ChatHub _chatHub;

    public ChatHubTests()
    {
        _mockGrainFactory = new Mock<IGrainFactory>();
        _mockRepository = new Mock<IChatMessageRepository>();
        _mockClients = new Mock<IHubCallerClients<IChatClient>>();
        _mockContext = new Mock<HubCallerContext>();
        _mockCaller = new Mock<IChatClient>();
        _mockGroupClients = new Mock<IChatClient>();
        var tracerMock = new Mock<IAppTracer>();

        // Setup Clients property
        _mockClients.Setup(c => c.Caller).Returns(_mockCaller.Object);
        _mockClients.Setup(c => c.All).Returns(_mockGroupClients.Object);
        _mockClients.Setup(c => c.Group(It.IsAny<string>())).Returns(_mockGroupClients.Object);

        // Setup Context
        _mockContext.Setup(c => c.ConnectionId).Returns("test-connection-id");

        _chatHub = new ChatHub(_mockGrainFactory.Object, _mockRepository.Object, tracerMock.Object)
        {
            Clients = _mockClients.Object,
            Context = _mockContext.Object
        };
    }

    [Fact]
    public async Task SendMessage_ShouldSaveMessageAndNotifyClients()
    {
        // Arrange
        var chatId = "test-chat";
        var userId = "TestUser";
        var text = "Hello World";

        // Act
        await _chatHub.SendMessage(chatId, userId, text);

        // Assert
        _mockRepository.Verify(
            repo => repo.SaveMessageAsync(It.Is<ChatMessage>(msg =>
                msg.ChatId == chatId &&
                msg.SenderId == userId &&
                msg.Text == text
            )),
            Times.Once
        );

        _mockGroupClients.Verify(
            c => c.ReceiveMessage(It.Is<ChatMessage>(msg =>
                msg.ChatId == chatId &&
                msg.SenderId == userId &&
                msg.Text == text &&
                msg.CreatedAt <= DateTime.UtcNow
            )),
            Times.Once
        );
    }

    [Fact]
    public async Task LoadMessages_ShouldCallGrainAndReturnMessages()
    {
        // Arrange
        var chatId = "test-chat";
        var page = 1;
        var limit = 50;
        var expectedMessages = new List<ChatMessage>
        {
            new() { Id = "1", ChatId = chatId, SenderId = "User1", Text = "Message 1", CreatedAt = DateTime.UtcNow.AddMinutes(-5) },
            new() { Id = "2", ChatId = chatId, SenderId = "User2", Text = "Message 2", CreatedAt = DateTime.UtcNow.AddMinutes(-4) }
        };

        var mockGrain = new Mock<IChatGrain>();
        mockGrain
            .Setup(g => g.GetMessages(page, limit, null))
            .ReturnsAsync(expectedMessages);

        _mockGrainFactory
            .Setup(f => f.GetGrain<IChatGrain>(chatId, null))
            .Returns(mockGrain.Object);

        // Act
        var result = await _chatHub.LoadMessages(chatId, page, limit);

        // Assert
        result.Should().BeEquivalentTo(expectedMessages);
        mockGrain.Verify(g => g.GetMessages(page, limit, null), Times.Once);
    }

    [Fact]
    public async Task LoadMessages_WithSearchString_ShouldPassSearchToGrain()
    {
        // Arrange
        var chatId = "test-chat";
        var page = 1;
        var limit = 50;
        var search = "test";
        var expectedMessages = new List<ChatMessage>
        {
            new() { Id = "1", ChatId = chatId, SenderId = "User1", Text = "This is a test", CreatedAt = DateTime.UtcNow }
        };

        var mockGrain = new Mock<IChatGrain>();
        mockGrain
            .Setup(g => g.GetMessages(page, limit, search))
            .ReturnsAsync(expectedMessages);

        _mockGrainFactory
            .Setup(f => f.GetGrain<IChatGrain>(chatId, null))
            .Returns(mockGrain.Object);

        // Act
        var result = await _chatHub.LoadMessages(chatId, page, limit, search);

        // Assert
        result.Should().BeEquivalentTo(expectedMessages);
        mockGrain.Verify(g => g.GetMessages(page, limit, search), Times.Once);
    }

    [Theory]
    [InlineData("", "text")]
    [InlineData("user", "")]
    [InlineData("", "")]
    public async Task SendMessage_WithEmptyValues_ShouldStillSaveMessage(string userId, string text)
    {
        // Arrange
        var chatId = "test-chat";

        // Act
        await _chatHub.SendMessage(chatId, userId, text);

        // Assert
        _mockRepository.Verify(
            repo => repo.SaveMessageAsync(It.Is<ChatMessage>(msg =>
                msg.ChatId == chatId &&
                msg.SenderId == userId &&
                msg.Text == text
            )),
            Times.Once
        );
    }

    [Fact]
    public async Task SendMessage_ShouldCreateMessageWithUtcTimestamp()
    {
        // Arrange
        var chatId = "test-chat";
        var userId = "TestUser";
        var text = "Test message";
        var beforeCall = DateTime.UtcNow;

        // Act
        await _chatHub.SendMessage(chatId, userId, text);

        var afterCall = DateTime.UtcNow;

        // Assert
        _mockGroupClients.Verify(
            c => c.ReceiveMessage(It.Is<ChatMessage>(msg =>
                msg.CreatedAt >= beforeCall &&
                msg.CreatedAt <= afterCall
            )),
            Times.Once
        );
    }

    [Fact]
    public async Task LoadMessages_WithDifferentPagination_ShouldRequestCorrectRange()
    {
        // Arrange
        var chatId = "test-chat";
        var page = 3;
        var limit = 25;
        var expectedMessages = new List<ChatMessage>();

        var mockGrain = new Mock<IChatGrain>();
        mockGrain
            .Setup(g => g.GetMessages(page, limit, null))
            .ReturnsAsync(expectedMessages);

        _mockGrainFactory
            .Setup(f => f.GetGrain<IChatGrain>(chatId, null))
            .Returns(mockGrain.Object);

        // Act
        var result = await _chatHub.LoadMessages(chatId, page, limit);

        // Assert
        result.Should().BeEmpty();
        mockGrain.Verify(g => g.GetMessages(page, limit, null), Times.Once);
    }
}
