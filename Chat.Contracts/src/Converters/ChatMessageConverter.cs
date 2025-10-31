using Chat.Contracts.Models;
using Chat.Domain.Models;
using Orleans;

namespace Chat.Contracts.Converters;

[RegisterConverter]
public class ChatMessageConverter : IConverter<ChatMessage, ChatMessageSurrogate>
{
    public ChatMessageSurrogate ConvertToSurrogate(in ChatMessage value)
    {
        return new ChatMessageSurrogate
        {
            Id = value.Id,
            ChatId = value.ChatId,
            SenderId = value.SenderId,
            Text = value.Text,
            CreatedAt = value.CreatedAt
        };
    }

    public ChatMessage ConvertFromSurrogate(in ChatMessageSurrogate surrogate)
    {
        return new ChatMessage
        {
            Id = surrogate.Id,
            ChatId = surrogate.ChatId,
            SenderId = surrogate.SenderId,
            Text = surrogate.Text,
            CreatedAt = surrogate.CreatedAt
        };
    }
}