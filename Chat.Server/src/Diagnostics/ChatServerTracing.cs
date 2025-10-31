using System.Diagnostics;

namespace Chat.Server.Diagnostics;

public static class ChatServerTracing
{
    public const string ActivitySourceName = "Chat.Server";
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
}
