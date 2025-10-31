using Chat.Server.Data;
using Chat.Domain.Models;

namespace Chat.Server.Grains;

// ----------------------
// Grains
// ----------------------


public class ChatGrain : Grain, IChatGrain
{
    private readonly IChatMessageRepository _collection;

    public ChatGrain(IChatMessageRepository collection)
    {
        _collection = collection;
    }

    public async Task SendMessage(string user, string message)
    {
        var msg = new ChatMessage
        {
            ChatId = this.GetPrimaryKeyString(),
            SenderId = user,
            Text = message,
            CreatedAt = DateTime.UtcNow
        };

        await _collection.SaveMessageAsync(msg);
    }

    public async Task<List<ChatMessage>> GetMessages(int page = 1, int pageSize = 20, string? search = null)
    {
        var chatId = this.GetPrimaryKeyString();
        return await _collection.GetMessagesAsync(chatId, page, pageSize, search);
    }
}