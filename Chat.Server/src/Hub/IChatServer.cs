using Chat.Domain.Models;

namespace Chat.Server.Hub;

public interface IChatServer
{
    Task<List<ChatMessage>> LoadMessages(string chatId, int page = 1, int pageSize = 20, string? search = null);
    Task SendMessage(string chatId, string user, string text);
    Task ClearChat(string chatId);
}