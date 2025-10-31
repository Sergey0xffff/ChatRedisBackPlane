using System;
using Orleans;

namespace Chat.Contracts.Models;

[GenerateSerializer]
public struct ChatMessageSurrogate
{
    [Id(0)]
    public string Id { get; set; } = string.Empty;

    [Id(1)]
    public string ChatId { get; set; } = string.Empty;

    [Id(2)]
    public string SenderId { get; set; } = string.Empty;

    [Id(3)]
    public string Text { get; set; } = string.Empty;

    [Id(4)]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ChatMessageSurrogate(string id, string chatId, string senderId, string text, DateTime createdAt)
    {
        Id = id;
        ChatId = chatId;
        SenderId = senderId;
        Text = text;
        CreatedAt = createdAt;
    }
}