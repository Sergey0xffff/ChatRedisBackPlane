using Chat.Domain.Models;

namespace Chat.Server.Data;

public interface IChatMessageRepository
{
    Task SaveMessageAsync(ChatMessage message);
    Task<List<ChatMessage>> GetMessagesAsync(string chatId, int page = 1, int pageSize = 20, string? search = null);
    Task DeleteMessagesForChatAsync(string chatId);
}