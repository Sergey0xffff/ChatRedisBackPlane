using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;
using Chat.Server.Data;
using Chat.Server.Diagnostics;
using Chat.Server.Grains;
using Chat.Domain.Models;
using Chat.Contracts.Models;
using Chat.Contracts.Converters;
using Chat.Infrastructure.Diagnostics;

namespace Chat.Server.Hub;

[Authorize]
public class ChatHub : Hub<IChatClient>, IChatServer
{
    private readonly IGrainFactory _grains;
    private readonly IChatMessageRepository _repository;
    private readonly IAppTracer _tracer;

    public ChatHub(IGrainFactory grains, IChatMessageRepository repository, IAppTracer tracer)
    {
        _grains = grains;
        _repository = repository;
        _tracer = tracer;
    }

    public async Task SendMessage(string chatId, string userId, string message)
    {
        using var activity = _tracer.StartActivity("chat.send_message", ActivityKind.Server);
        activity?.SetTag("chat.id", chatId);
        activity?.SetTag("chat.user_id", userId);
        activity?.SetTag("chat.message.length", message?.Length ?? 0);

        var chatMessage = new ChatMessage
        {
            Id = Guid.NewGuid().ToString(),
            ChatId = chatId,
            SenderId = userId,
            Text = message ?? string.Empty
        };

        var stopwatch = Stopwatch.StartNew();

        await _repository.SaveMessageAsync(chatMessage);
        ChatServerMetrics.MessagePersistenceDuration.Record(stopwatch.Elapsed.TotalMilliseconds);
        ChatServerMetrics.MessagesPersisted.Add(1);

        await Clients.Group(chatId).ReceiveMessage(chatMessage);
        ChatServerMetrics.MessagesSent.Add(1);
    }

    // Example admin-only method
    [Authorize(Roles = "Admin")]
    public async Task ClearChat(string chatId)
    {
        // Only admins can clear messages
        using var activity = _tracer.StartActivity("chat.clear", ActivityKind.Server);
        activity?.SetTag("chat.id", chatId);

        await _repository.DeleteMessagesForChatAsync(chatId);
        await Clients.Group(chatId).ReceiveMessage(new ChatMessage { Id = Guid.NewGuid().ToString(), ChatId = chatId, SenderId = "system", Text = "Chat cleared by admin." });
        ChatServerMetrics.ClearOperations.Add(1);
    }

    public async Task<List<ChatMessage>> LoadMessages(string chatId, int page = 1, int pageSize = 20, string? search = null)
    {
        using var activity = _tracer.StartActivity("chat.load_messages", ActivityKind.Server);
        activity?.SetTag("chat.id", chatId);
        activity?.SetTag("chat.page", page);
        activity?.SetTag("chat.page_size", pageSize);
        if (!string.IsNullOrWhiteSpace(search))
        {
            activity?.SetTag("chat.search", search);
        }

        var chatGrain = _grains.GetGrain<IChatGrain>(chatId);
        var messages = await chatGrain.GetMessages(page, pageSize, search);
        ChatServerMetrics.HistoryRequests.Add(1);
        activity?.SetTag("chat.messages.count", messages.Count);
        return messages;
    }

    public override async Task OnConnectedAsync()
    {
        var chatIdRaw = Context.GetHttpContext()?.Request.Query["chatId"].ToString();
        var chatId = string.IsNullOrWhiteSpace(chatIdRaw) ? "global" : chatIdRaw;
        using var activity = _tracer.StartActivity("chat.connection", ActivityKind.Server);
        activity?.SetTag("chat.id", chatId);
        activity?.SetTag("chat.connection_id", Context.ConnectionId);

        await Groups.AddToGroupAsync(Context.ConnectionId, chatId);

        ChatServerMetrics.ActiveConnections.Add(1);

        var chatGrain = _grains.GetGrain<IChatGrain>(chatId);
        var history = await chatGrain.GetMessages(page: 1, pageSize: 20);
        await Clients.Caller.ReceiveHistory(history);
        ChatServerMetrics.HistoryRequests.Add(1);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        using var activity = _tracer.StartActivity("chat.disconnect", ActivityKind.Server);
        activity?.SetTag("chat.connection_id", Context.ConnectionId);
        if (exception != null)
        {
            activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
        }

        ChatServerMetrics.ActiveConnections.Add(-1);
        await base.OnDisconnectedAsync(exception);
    }
}
