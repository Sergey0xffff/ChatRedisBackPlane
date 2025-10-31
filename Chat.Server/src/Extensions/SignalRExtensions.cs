using StackExchange.Redis;
using Microsoft.AspNetCore.SignalR;

namespace Chat.Server.Extensions;

public static class SignalRExtensions
{
    // SignalR + Redis Backplane
    public static void AddChatSignalR(this IServiceCollection services, IConfiguration configuration)
    {
        // Aspire uses "redis" as connection string name
        // Docker Compose uses "Redis"
        var redisConnectionString = configuration.GetConnectionString("redis") ?? configuration.GetConnectionString("Redis") ?? "localhost:6379";

        services.AddSignalR()
            .AddStackExchangeRedis(redisConnectionString, options =>
            {
                options.Configuration.ChannelPrefix = RedisChannel.Literal("ChatApp");
            });
    }
}