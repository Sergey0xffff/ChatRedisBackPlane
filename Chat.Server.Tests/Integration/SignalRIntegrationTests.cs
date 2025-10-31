using Chat.Domain.Models;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Chat.Server.Tests.Integration;

/// <summary>
/// Integration tests for SignalR ChatHub using real connection.
/// NOTE: These tests require Chat.Server to be running on http://localhost:5000
/// Start the server with: cd Chat.Server && dotnet run
/// </summary>
public class SignalRIntegrationTests : IAsyncLifetime
{
    private HubConnection? _connection;
    private readonly string _hubUrl = "http://localhost:5000/chathub";

    public async Task InitializeAsync()
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(_hubUrl)
            .WithAutomaticReconnect()
            .Build();

        await _connection.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_connection != null)
        {
            await _connection.StopAsync();
            await _connection.DisposeAsync();
        }
    }

    [IntegrationFact]
    public Task Connection_ShouldEstablishSuccessfully()
    {
        // Assert
        _connection.Should().NotBeNull();
        _connection!.State.Should().Be(HubConnectionState.Connected);
        return Task.CompletedTask;
    }

    [IntegrationFact]
    public async Task SendMessage_ShouldTriggerReceiveMessage()
    {
        // Arrange
        var chatId = $"test-chat-{Guid.NewGuid():N}";
        var userId = "TestUser";
        var text = "Test message";
        ChatMessage? receivedMessage = null;
        var tcs = new TaskCompletionSource<bool>();

        _connection!.On<ChatMessage>("ReceiveMessage", msg =>
        {
            receivedMessage = msg;
            tcs.SetResult(true);
        });

        // Act
        await _connection.InvokeAsync("SendMessage", chatId, userId, text);

        // Wait for message with timeout
        await Task.WhenAny(tcs.Task, Task.Delay(5000));

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.SenderId.Should().Be(userId);
        receivedMessage.Text.Should().Be(text);
        receivedMessage.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [IntegrationFact]
    public async Task LoadMessages_ShouldReturnStoredMessages()
    {
        // Arrange
        var chatId = $"test-chat-{Guid.NewGuid():N}";

        // First send some messages
        await _connection!.InvokeAsync("SendMessage", chatId, "User1", "Message 1");
        await _connection.InvokeAsync("SendMessage", chatId, "User2", "Message 2");
        await Task.Delay(500); // Wait for messages to be saved

        // Act
        var messages = await _connection.InvokeAsync<List<ChatMessage>>("LoadMessages", chatId, 1, 50);

        // Assert
        messages.Should().NotBeNull();
        messages.Should().HaveCountGreaterThanOrEqualTo(2);
    }

    [IntegrationFact]
    public async Task MultipleClients_ShouldReceiveSameMessage()
    {
        // Arrange
        var connection2 = new HubConnectionBuilder()
            .WithUrl(_hubUrl)
            .Build();
        await connection2.StartAsync();

        var chatId = $"test-chat-{Guid.NewGuid():N}";
        var username = "TestUser";
        var text = "Broadcast test";

        ChatMessage? message1 = null;
        ChatMessage? message2 = null;
        var tcs1 = new TaskCompletionSource<bool>();
        var tcs2 = new TaskCompletionSource<bool>();

        _connection!.On<ChatMessage>("ReceiveMessage", msg =>
        {
            message1 = msg;
            tcs1.SetResult(true);
        });

        connection2.On<ChatMessage>("ReceiveMessage", msg =>
        {
            message2 = msg;
            tcs2.SetResult(true);
        });

        try
        {
            // Act
            await _connection.InvokeAsync("SendMessage", chatId, username, text);

            // Wait for both messages
            await Task.WhenAll(
                Task.WhenAny(tcs1.Task, Task.Delay(5000)),
                Task.WhenAny(tcs2.Task, Task.Delay(5000))
            );

            // Assert
            message1.Should().NotBeNull();
            message2.Should().NotBeNull();
            message1!.Text.Should().Be(text);
            message2!.Text.Should().Be(text);
        }
        finally
        {
            await connection2.StopAsync();
            await connection2.DisposeAsync();
        }
    }

    [IntegrationFact]
    public async Task Reconnect_ShouldRestoreConnection()
    {
        // Arrange
        var chatId = $"test-chat-{Guid.NewGuid():N}";
        var username = "TestUser";
        var reconnectedTcs = new TaskCompletionSource<bool>();

        _connection!.Reconnected += _ =>
        {
            reconnectedTcs.SetResult(true);
            return Task.CompletedTask;
        };

        // Act
        await _connection.StopAsync();
        await Task.Delay(100);
        await _connection.StartAsync();

        // Send message to verify connection works
        await _connection.InvokeAsync("SendMessage", chatId, username, "Reconnect test");

        // Assert
        _connection.State.Should().Be(HubConnectionState.Connected);
    }

    [IntegrationFact]
    public async Task LoadMessages_WithSearch_ShouldFilterResults()
    {
        // Arrange
        var chatId = $"test-chat-{Guid.NewGuid():N}";

        // Send messages with different content
        await _connection!.InvokeAsync("SendMessage", chatId, "User1", "Hello world");
        await _connection.InvokeAsync("SendMessage", chatId, "User2", "Testing search");
        await _connection.InvokeAsync("SendMessage", chatId, "User3", "Another test");
        await Task.Delay(500);

        // Act
        var allMessages = await _connection.InvokeAsync<List<ChatMessage>>("LoadMessages", chatId, 1, 50, null);
        var filteredMessages = await _connection.InvokeAsync<List<ChatMessage>>("LoadMessages", chatId, 1, 50, "test");

        // Assert
        allMessages.Should().HaveCountGreaterThanOrEqualTo(3);
        filteredMessages.Should().HaveCountLessThan(allMessages.Count);
        filteredMessages.Should().OnlyContain(m => m.Text.Contains("test", StringComparison.OrdinalIgnoreCase));
    }

    [IntegrationFact]
    public async Task SendMessage_WithLargePayload_ShouldSucceed()
    {
        // Arrange
        var chatId = $"test-chat-{Guid.NewGuid():N}";
        var username = "TestUser";
        var largeText = new string('A', 10000); // 10KB message
        ChatMessage? receivedMessage = null;
        var tcs = new TaskCompletionSource<bool>();

        _connection!.On<ChatMessage>("ReceiveMessage", msg =>
        {
            receivedMessage = msg;
            tcs.SetResult(true);
        });

        // Act
        await _connection.InvokeAsync("SendMessage", chatId, username, largeText);
        await Task.WhenAny(tcs.Task, Task.Delay(5000));

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Text.Should().HaveLength(10000);
    }
}
