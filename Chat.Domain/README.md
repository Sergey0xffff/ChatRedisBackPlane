# Chat.Domain

Проект содержит общие модели предметной области для всех микросервисов чат-приложения.

## Структура

```
Chat.Domain/
├── src/
│   └── Models/
│       ├── ChatMessage.cs    # Модель сообщения чата
│       ├── User.cs          # Модель пользователя
│       └── JwtOptions.cs    # Настройки JWT
└── Chat.Domain.csproj
```

## Модели

### ChatMessage
Представляет сообщение в чате с поддержкой Orleans сериализации и MongoDB.

### User
Модель пользователя с аутентификационными данными.

### JwtOptions
Конфигурация JWT токенов.

## Зависимости

- MongoDB.Bson - для работы с MongoDB
- Microsoft.Orleans.Core.Abstractions - для Orleans
- Microsoft.Orleans.Serialization.Abstractions - для сериализации Orleans

Этот проект используется всеми микросервисами для обеспечения консистентности моделей данных.