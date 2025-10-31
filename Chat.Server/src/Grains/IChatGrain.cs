using Chat.Domain.Models;

namespace Chat.Server.Grains;

public interface IChatGrain : IGrainWithStringKey
{
    Task SendMessage(string user, string message);
    Task<List<ChatMessage>> GetMessages(int page = 1, int pageSize = 20, string? search = null);
}