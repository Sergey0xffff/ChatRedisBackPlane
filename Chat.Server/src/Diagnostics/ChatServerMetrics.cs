using System.Diagnostics.Metrics;

namespace Chat.Server.Diagnostics;

public static class ChatServerMetrics
{
    public const string MeterName = "Chat.Server";
    public static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> MessagesSent =
        Meter.CreateCounter<long>("chat_messages_sent_total", unit: "messages", description: "Number of messages sent via SignalR");

    public static readonly Counter<long> MessagesPersisted =
        Meter.CreateCounter<long>("chat_messages_persisted_total", unit: "messages", description: "Messages successfully persisted in the database");

    public static readonly Counter<long> HistoryRequests =
        Meter.CreateCounter<long>("chat_history_requests_total", unit: "requests", description: "Number of message history requests");

    public static readonly Counter<long> ClearOperations =
        Meter.CreateCounter<long>("chat_clear_operations_total", unit: "operations", description: "Number of chat clear commands");

    public static readonly UpDownCounter<long> ActiveConnections =
        Meter.CreateUpDownCounter<long>("chat_active_connections", unit: "connections", description: "Current count of active SignalR connections");

    public static readonly Histogram<double> MessagePersistenceDuration =
        Meter.CreateHistogram<double>("chat_message_persist_duration_ms", unit: "ms", description: "Time taken to persist a message in MongoDB");
}
