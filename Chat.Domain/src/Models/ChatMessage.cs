using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Chat.Domain.Models;

public class ChatMessage
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string Id { get; set; } = Guid.NewGuid().ToString();


    [BsonElement("chatId")]
    public string ChatId { get; set; } = string.Empty;


    [BsonElement("senderId")]
    public string SenderId { get; set; } = string.Empty;


    [BsonElement("text")]
    public string Text { get; set; } = string.Empty;


    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}