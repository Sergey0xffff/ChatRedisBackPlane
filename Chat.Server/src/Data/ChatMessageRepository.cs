using System.Collections.Generic;
using Chat.Domain.Models;
using Chat.Infrastructure.Mongo;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Chat.Server.Data;

public class ChatMessageRepository : MongoRepositoryBase<ChatMessage>, IChatMessageRepository
{
    private readonly ILogger<ChatMessageRepository> _logger;

    public ChatMessageRepository(IMongoDatabase database, ILogger<ChatMessageRepository> logger)
        : base(database, "chat_messages")
    {
        _logger = logger;
    }

    public async Task SaveMessageAsync(ChatMessage message)
    {
        await base.InsertAsync(message);
    }

    // public async Task<List<ChatMessage>> GetMessagesAsync(string chatId, int limit = 50)
    // {
    //     return await _messages
    //         .Find(m => m.ChatId == chatId)
    //         .SortByDescending(m => m.CreatedAt)
    //         .Limit(limit)
    //         .ToListAsync();
    // }
    public async Task<List<ChatMessage>> GetMessagesAsync(string chatId, int page = 1, int pageSize = 20, string? search = null)
    {
        var filter = Builders<ChatMessage>.Filter.Eq(m => m.ChatId, chatId);

        if (!string.IsNullOrEmpty(search))
        {
            filter &= Builders<ChatMessage>.Filter.Regex(m => m.Text, new MongoDB.Bson.BsonRegularExpression(search, "i"));
        }

        _logger.LogDebug("Fetching messages: ChatId={ChatId}, Page={Page}, PageSize={PageSize}, Search={Search}",
            chatId, page, pageSize, search);

        var sort = Builders<ChatMessage>.Sort.Descending(m => m.CreatedAt);
        var skip = Math.Max(0, (page - 1) * pageSize);

        var messages = await base.FindAsync(filter, sort, skip, pageSize);

        _logger.LogDebug("Retrieved {MessageCount} messages for ChatId={ChatId}", messages.Count, chatId);
        return messages;
    }

    public async Task DeleteMessagesForChatAsync(string chatId)
    {
        var filter = Builders<ChatMessage>.Filter.Eq(m => m.ChatId, chatId);
        await base.DeleteManyAsync(filter);
    }

    Task<List<ChatMessage>> IChatMessageRepository.GetMessagesAsync(string chatId, int page, int pageSize, string? search)
    {
        return GetMessagesAsync(chatId, page, pageSize, search);
    }
}