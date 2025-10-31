# Chat.Infrastructure.Mongo

Общая инфраструктура для работы с MongoDB в проекте ChatRedisBackPlane.

## Назначение

Централизованная настройка MongoDB клиента, базы данных и базовых репозиториев для всех микросервисов проекта.

## Возможности

### 1. MongoExtensions

Extension методы для регистрации MongoDB сервисов:

#### AddMongo (полная конфигурация)
```csharp
services.AddMongo(
    config,
    connectionStringName: "chatdb",      // Имя connection string
    databaseName: "chatauth",            // Имя БД
    configureRepositories: s =>          // Регистрация репозиториев
    {
        s.AddScoped<IUserRepository, UserRepository>();
        s.AddScoped<IChatMessageRepository, ChatMessageRepository>();
    });
```

**Регистрирует:**
- `IMongoClient` (singleton)
- `IMongoDatabase` (singleton)
- Пользовательские репозитории через callback

#### AddMongoClient (только клиент)
```csharp
services.AddMongoClient(config, "chatdb");
```

**Регистрирует:**
- `IMongoClient` (singleton)

Полезно когда каждый репозиторий работает с разной БД.

### 2. MongoRepositoryBase<T>

Базовый класс для MongoDB репозиториев с CRUD операциями:

```csharp
public class UserRepository : MongoRepositoryBase<User>, IUserRepository
{
    public UserRepository(IMongoDatabase database) 
        : base(database, "users")
    {
    }

    // Дополнительные методы
    public async Task<User?> GetByUsernameAsync(string username)
    {
        var filter = Builders<User>.Filter.Eq(u => u.Username, username);
        return await Collection.Find(filter).FirstOrDefaultAsync();
    }
}
```

**Встроенные методы:**
- `GetAllAsync()` - получить все документы
- `GetByIdAsync(id)` - получить по ID
- `InsertAsync(entity)` - вставить документ
- `UpdateAsync(id, entity)` - обновить документ
- `DeleteAsync(id)` - удалить по ID
- `CountAsync()` - подсчитать количество

**Защищенные свойства:**
- `Collection` - IMongoCollection<T>
- `Database` - IMongoDatabase

### 3. GetCollection Extension

Удобный метод для получения коллекции:

```csharp
var users = database.GetCollection<User>("users");
// или автоматическое имя: "users" из типа User
var users = database.GetCollection<User>();
```

## Приоритет настроек

### Connection String
1. **Environment variable** `MONGO_CONN` (Docker Compose)
2. **Configuration** с указанным именем (по умолчанию "chatdb")
3. **Configuration** "MongoDB" (fallback)
4. **Default** "mongodb://localhost:27017" (development)

### Database Name
1. **Parameter** `databaseName`
2. **Configuration** "MongoDatabase"
3. **Default** "chatauth"

## Использование

### В Chat.Auth

**Chat.Auth.csproj:**
```xml
<ItemGroup>
  <ProjectReference Include="../Chat.Infrastructure.Mongo/Chat.Infrastructure.Mongo.csproj" />
</ItemGroup>
```

**Program.cs:**
```csharp
using Chat.Infrastructure.Mongo.Extensions;

// Регистрация MongoDB
builder.Services.AddMongo(
    builder.Configuration,
    connectionStringName: "chatdb",
    databaseName: "chatauth",
    configureRepositories: services =>
    {
        services.AddScoped<IUserRepository, UserRepository>();
    });
```

**UserRepository.cs:**
```csharp
using Chat.Infrastructure.Mongo;

public class UserRepository : MongoRepositoryBase<User>, IUserRepository
{
    public UserRepository(IMongoDatabase database) 
        : base(database, "users") { }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        var filter = Builders<User>.Filter.Eq(u => u.Username, username);
        return await Collection.Find(filter).FirstOrDefaultAsync();
    }
}
```

### В Chat.Server

**Chat.Server.csproj:**
```xml
<ItemGroup>
  <ProjectReference Include="../Chat.Infrastructure.Mongo/Chat.Infrastructure.Mongo.csproj" />
</ItemGroup>
```

**Program.cs:**
```csharp
using Chat.Infrastructure.Mongo.Extensions;

// Регистрация MongoDB
builder.Services.AddMongo(
    builder.Configuration,
    databaseName: "chatauth",
    configureRepositories: services =>
    {
        services.AddSingleton<IChatMessageRepository, ChatMessageRepository>();
    });
```

**ChatMessageRepository.cs:**
```csharp
using Chat.Infrastructure.Mongo;

public class ChatMessageRepository : MongoRepositoryBase<ChatMessage>, IChatMessageRepository
{
    public ChatMessageRepository(IMongoDatabase database) 
        : base(database, "messages") { }

    public async Task<List<ChatMessage>> GetByChatIdAsync(string chatId, int page, int pageSize)
    {
        var filter = Builders<ChatMessage>.Filter.Eq(m => m.ChatId, chatId);
        return await Collection.Find(filter)
            .SortByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();
    }
}
```

## Конфигурация

### appsettings.json
```json
{
  "ConnectionStrings": {
    "chatdb": "mongodb://admin:password123@localhost:27017",
    "MongoDB": "mongodb://localhost:27017"
  },
  "MongoDatabase": "chatauth"
}
```

### Environment Variables (Docker Compose)
```yaml
environment:
  - MONGO_CONN=mongodb://admin:password123@mongodb:27017
  - MongoDatabase=chatauth
```

### Aspire Configuration
```csharp
// В Chat.AppHost
var mongodb = builder.AddMongoDB("mongodb")
    .WithMongoExpress();

builder.AddProject<Projects.Chat_Auth>("chat-auth")
    .WithReference(mongodb.WithDatabaseName("chatdb"));
```

## Преимущества

✅ **Единая точка истины** - одна реализация MongoDB конфигурации
✅ **Переиспользование кода** - базовый репозиторий для всех сервисов
✅ **Гибкость** - легко настраивается для разных сценариев
✅ **Консистентность** - все сервисы используют одинаковую логику подключения
✅ **Тестируемость** - легко мокировать IMongoDatabase и IMongoClient

## Зависимости

- MongoDB.Driver 2.30.0
- Microsoft.Extensions.Configuration.Abstractions 9.0.0
- Microsoft.Extensions.DependencyInjection.Abstractions 9.0.0
- .NET 9.0

## Миграция

### Из старого MongoExtensions (Chat.Auth):
```csharp
// Было
services.AddSingleton<IMongoClient>(sp => { ... });
services.AddScoped<IUserRepository, UserRepository>();

// Стало
services.AddMongo(config, configureRepositories: s =>
{
    s.AddScoped<IUserRepository, UserRepository>();
});
```

### Из старого MongoExtensions (Chat.Server):
```csharp
// Было
services.AddSingleton<IMongoClient>(sp => { ... });
services.AddSingleton<IMongoDatabase>(sp => { ... });
services.AddSingleton<IChatMessageRepository, ChatMessageRepository>();

// Стало
services.AddMongo(config, configureRepositories: s =>
{
    s.AddSingleton<IChatMessageRepository, ChatMessageRepository>();
});
```
