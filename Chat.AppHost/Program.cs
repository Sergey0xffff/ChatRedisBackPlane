var builder = DistributedApplication.CreateBuilder(args);

// === Infrastructure ===

// MongoDB database for authentication and chat storage
// Using Aspire-managed MongoDB with persistent volume to preserve data
var mongodb = builder.AddMongoDB("mongodb")
    .WithMongoExpress() // Adds web UI for MongoDB management
    .WithDataVolume("mongodb-data") // Persist data across restarts
    .AddDatabase("chatdb"); // Database name: chat_db (actual name), resource name: chatdb (Aspire requirement)

// Redis for SignalR backplane and caching
var redis = builder.AddRedis("redis")
    .WithRedisCommander() // Adds web UI for Redis management
    .WithDataVolume("redis-data"); // Persist data across restarts

// === JWT Configuration ===
var jwtSecret = builder.AddParameter("jwt-secret", secret: true);

// === Chat.Auth Service ===
var chatAuth = builder.AddProject<Projects.Chat_Auth>("chat-auth")
    .WithReference(mongodb)
    .WithEnvironment("MongoDatabase", "chat_db")
    .WithEnvironment("JwtConfig__SecretKey", jwtSecret)
    .WithEnvironment("JwtConfig__Issuer", "ChatApp")
    .WithEnvironment("JwtConfig__Audience", "ChatApp")
    .WithEnvironment("JwtConfig__ExpiryInMinutes", "60")
    .WithEnvironment("ADMIN_USERNAME", "admin")
    .WithEnvironment("ADMIN_PASSWORD", builder.AddParameter("admin-password", secret: true))
    .WithEnvironment("ADMIN_ROLES", "Admin,User")
    // Optional: increase min thread pool to reduce queuing of lightweight tasks
    .WithEnvironment("DOTNET_ThreadPool_MinThreads", "100");

// === Chat.Server Service ===
var chatServer = builder.AddProject<Projects.Chat_Server>("chat-server")
    .WithReference(mongodb)
    .WithReference(redis)
    .WithReference(chatAuth) // Service-to-service reference
    .WithEnvironment("MongoDatabase", "chat_db")
    .WithEnvironment("JwtConfig__SecretKey", jwtSecret)
    .WithEnvironment("JwtConfig__Issuer", "ChatApp")
    .WithEnvironment("JwtConfig__Audience", "ChatApp")
    .WithEnvironment("Orleans__ClusterId", "chat-cluster")
    .WithEnvironment("Orleans__ServiceId", "chat-service");

// === Chat.Client (Optional - if you want to serve React app via Aspire) ===
// Uncomment if you want to integrate the React frontend
/*
var chatClient = builder.AddNpmApp("chat-client", "../Chat.Client")
    .WithReference(chatAuth)
    .WithReference(chatServer)
    .WithEnvironment("VITE_AUTH_URL", chatAuth.GetEndpoint("http"))
    .WithEnvironment("VITE_SERVER_URL", chatServer.GetEndpoint("http"))
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints()
    .PublishAsDockerFile();
*/

builder.Build().Run();
