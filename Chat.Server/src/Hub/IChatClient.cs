using Chat.Domain.Models;

namespace Chat.Server.Hub;

public interface IChatClient
{
    Task ReceiveHistory(List<ChatMessage> messages);
    Task ReceiveMessage(ChatMessage message);
}