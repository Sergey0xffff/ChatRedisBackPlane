# Chat.Server.Tests

Comprehensive test suite for the Chat.Server project, covering unit tests and integration tests for Orleans grains, SignalR hubs, and MongoDB repository.

## 📋 Test Coverage Summary

| Component | Unit Tests | Integration Tests | Total |
|-----------|-----------|-------------------|-------|
| **ChatGrain** | 7 | - | 7 |
| **ChatHub** | 8 | - | 8 |
| **ChatMessageRepository** | - | 10 | 10 |
| **SignalR Hub** | - | 7 | 7 |
| **TOTAL** | **15** | **17** | **32** |

**Current Status**: ✅ 15 unit tests passing | ⏸️ 17 integration tests (require infrastructure)

## 🧪 Test Categories

### 1. Unit Tests (Grains/)

#### ChatGrainTests.cs
Tests for Orleans grain business logic with mocked dependencies:

- ✅ `SendMessage_ShouldSaveMessageWithCorrectData` - Validates message creation with correct chatId, senderId, text
- ✅ `GetMessages_WithoutParameters_ShouldReturnPagedMessages` - Tests default pagination (page=1, limit=50)
- ✅ `GetMessages_WithSearchString_ShouldPassSearchToRepository` - Validates search parameter forwarding
- ✅ `GetMessages_WithPageAndLimit_ShouldRequestCorrectRange` - Tests custom pagination parameters
- ✅ `SendMessage_WithEmptyText_ShouldStillSaveMessage` - Handles empty/whitespace messages
- ✅ `SendMessage_ShouldSetTimestampToUtcNow` - Validates UTC timestamp creation

**Dependencies**: Mocked `IChatMessageRepository`, Orleans `IGrainContext`

### 2. Unit Tests (Hub/)

#### ChatHubTests.cs
Tests for SignalR hub with mocked dependencies:

- ✅ `SendMessage_ShouldSaveMessageAndNotifyClients` - Validates message persistence and broadcast
- ✅ `LoadMessages_ShouldCallGrainAndReturnMessages` - Tests message retrieval through grain
- ✅ `LoadMessages_WithSearchString_ShouldPassSearchToGrain` - Validates search forwarding
- ✅ `SendMessage_WithEmptyValues_ShouldStillSaveMessage` - Handles empty userId/text
- ✅ `SendMessage_ShouldCreateMessageWithUtcTimestamp` - Validates timestamp creation
- ✅ `LoadMessages_WithDifferentPagination_ShouldRequestCorrectRange` - Tests custom pagination

**Dependencies**: Mocked `IGrainFactory`, `IChatMessageRepository`, `IHubCallerClients<IChatClient>`

### 3. Integration Tests (Integration/)

#### ChatMessageRepositoryTests.cs
Tests real MongoDB interactions (requires MongoDB):

- ⏸️ `SaveMessageAsync_ShouldPersistMessageToDatabase` - Tests message persistence
- ⏸️ `GetMessagesAsync_ShouldReturnMessagesInDescendingOrder` - Validates sort order
- ⏸️ `GetMessagesAsync_WithPagination_ShouldReturnCorrectPage` - Tests pagination logic
- ⏸️ `GetMessagesAsync_WithSearch_ShouldReturnMatchingMessages` - Validates text search
- ⏸️ `GetMessagesAsync_WithCaseInsensitiveSearch_ShouldReturnMatchingMessages` - Tests case-insensitive search
- ⏸️ `DeleteMessagesForChatAsync_ShouldRemoveAllMessages` - Tests deletion
- ⏸️ `SaveMessageAsync_WithSpecialCharacters_ShouldPersistCorrectly` - Validates special character handling
- ⏸️ `GetMessagesAsync_WhenEmpty_ShouldReturnEmptyList` - Tests empty result
- ⏸️ `GetMessagesAsync_WithPageBeyondResults_ShouldReturnEmptyList` - Tests out-of-range pagination

**Requirements**: MongoDB running on `mongodb://localhost:27017`

#### SignalRIntegrationTests.cs
Tests real SignalR connections (requires running server):

- ⏸️ `Connection_ShouldEstablishSuccessfully` - Tests connection establishment
- ⏸️ `SendMessage_ShouldTriggerReceiveMessage` - Tests message sending/receiving
- ⏸️ `LoadMessages_ShouldReturnStoredMessages` - Tests message retrieval
- ⏸️ `MultipleClients_ShouldReceiveSameMessage` - Tests broadcast to multiple clients
- ⏸️ `Reconnect_ShouldRestoreConnection` - Tests reconnection logic
- ⏸️ `LoadMessages_WithSearch_ShouldFilterResults` - Tests search filtering
- ⏸️ `SendMessage_WithLargePayload_ShouldSucceed` - Tests large message (10KB)

**Requirements**: Chat.Server running on `http://localhost:5000`

## 🚀 Running Tests

### Run All Unit Tests
```bash
cd Chat.Server.Tests
dotnet test --filter 'FullyQualifiedName~Grains|FullyQualifiedName~Hub'
```

### Run Specific Test Class
```bash
# ChatGrain tests only
dotnet test --filter 'FullyQualifiedName~ChatGrainTests'

# ChatHub tests only
dotnet test --filter 'FullyQualifiedName~ChatHubTests'
```

### Run All Tests (including integration - requires infrastructure)
```bash
# Start MongoDB first
docker-compose up -d mongodb

# Start Chat.Server
cd ../Chat.Server
dotnet run &

# Run all tests
cd ../Chat.Server.Tests
dotnet test
```

### Run With Coverage
```bash
dotnet test --collect:"XPlat Code Coverage"
```

## 🛠️ Test Infrastructure

### Technologies Used
- **xUnit** 2.9.2 - Test framework
- **Moq** 4.20.72 - Mocking framework
- **FluentAssertions** 6.12.1 - Fluent assertion library (last free Apache 2.0 version)
- **Microsoft.AspNetCore.SignalR.Client** 9.0.10 - SignalR client for integration tests
- **Microsoft.AspNetCore.TestHost** 9.0.10 - In-memory test server
- **Microsoft.Orleans.TestingHost** 9.2.1 - Orleans testing utilities

> **Note**: Using FluentAssertions 6.12.1 (Apache License 2.0) instead of 7.x+ to avoid Xceed commercial license warnings.

### Project References
- **Chat.Server** - Main project under test
- **Chat.Domain** - Domain models (ChatMessage)
- **Chat.Infrastructure.Mongo** - MongoDB integration
- **Chat.Contracts** - Shared contracts

## 📊 Test Execution Results

```
Test summary: total: 15, failed: 0, succeeded: 15, skipped: 0
Build succeeded in 3.0s
```

### Unit Tests Breakdown
- **ChatGrainTests**: 7/7 passing ✅
- **ChatHubTests**: 8/8 passing ✅

### Integration Tests Status
- **ChatMessageRepositoryTests**: 10 tests created, marked as Skip (require MongoDB) ⏸️
- **SignalRIntegrationTests**: 7 tests created, marked as Skip (require running server) ⏸️

## 🔧 Configuration

### Integration Test Prerequisites

#### MongoDB
```bash
# Using docker-compose
docker-compose up -d mongodb

# Or standalone
docker run -d -p 27017:27017 mongo:latest
```

#### Chat.Server
```bash
cd ../Chat.Server
dotnet run
# Server starts on http://localhost:5000
```

### Enable Integration Tests
To run integration tests, remove the `Skip` attribute from test methods:

```csharp
// Before
[Fact(Skip = "Requires running MongoDB instance")]

// After
[Fact]
```

## 📝 Test Best Practices

### Mocking Strategy
- **ChatGrain**: Mocks `IChatMessageRepository` to isolate business logic
- **ChatHub**: Mocks `IGrainFactory`, `IChatMessageRepository`, and SignalR clients
- **Integration Tests**: Use real dependencies (MongoDB, SignalR) for end-to-end validation

### Naming Convention
- `MethodName_Scenario_ExpectedBehavior`
- Example: `SendMessage_WithEmptyText_ShouldStillSaveMessage`

### Test Data
- Unique chat IDs using `Guid.NewGuid():N` format
- Timestamp validation using `DateTime.UtcNow` with tolerance
- Isolated test databases in MongoDB integration tests

## 🐛 Debugging Tests

### View Detailed Output
```bash
dotnet test --logger "console;verbosity=detailed"
```

### Debug Single Test
```bash
dotnet test --filter "FullyQualifiedName~SendMessage_ShouldSaveMessageWithCorrectData"
```

### Common Issues

#### "Cannot resolve IChatMessageRepository"
- Ensure Chat.Server reference is added: `dotnet add reference ../Chat.Server/Chat.Server.csproj`

#### "MongoDB connection failed"
- Check MongoDB is running: `docker ps | grep mongo`
- Verify connection string: `mongodb://localhost:27017`

#### "SignalR connection timeout"
- Ensure Chat.Server is running on port 5000
- Check CORS configuration allows test connections

## 📈 Future Improvements

### Planned Enhancements
- [ ] Add Testcontainers for MongoDB (eliminates manual setup)
- [ ] Implement WebApplicationFactory for SignalR tests (in-memory server)
- [ ] Add mutation testing with Stryker.NET
- [ ] Code coverage reports with ReportGenerator
- [ ] Performance benchmarks with BenchmarkDotNet
- [ ] Continuous integration tests in GitHub Actions

### Additional Test Coverage
- [ ] Admin-only methods (ClearChat with role authorization)
- [ ] Error handling scenarios (connection failures, timeouts)
- [ ] Concurrent message sending (race conditions)
- [ ] Message ordering guarantees
- [ ] Memory leak tests for long-running connections

## 📚 Documentation

### Related Documentation
- [Chat.Server Architecture](../Chat.Server/README.md)
- [Orleans Grains Documentation](https://learn.microsoft.com/en-us/dotnet/orleans/)
- [SignalR Testing Guide](https://learn.microsoft.com/en-us/aspnet/core/signalr/testing)
- [xUnit Documentation](https://xunit.net/)

### Test Coverage Report
Generated with: `dotnet test --collect:"XPlat Code Coverage"`
Location: `TestResults/*/coverage.cobertura.xml`

## 🤝 Contributing

### Adding New Tests
1. Create test file in appropriate directory (Grains/, Hub/, Integration/)
2. Follow naming convention: `{ComponentName}Tests.cs`
3. Use Arrange-Act-Assert pattern
4. Add FluentAssertions for readable assertions
5. Document test purpose in comments
6. Update this README with new test count

### Test Review Checklist
- [ ] Test has clear name describing scenario
- [ ] Test is isolated (no shared state)
- [ ] Mocks are properly configured
- [ ] Assertions are specific and meaningful
- [ ] Test data is self-contained
- [ ] Integration tests are marked with Skip attribute

## 📝 License

This test suite is part of the ChatRedisBackPlane project and follows the same license terms.

---

**Last Updated**: December 2024  
**Total Test Count**: 32 (15 unit + 17 integration)  
**Current Pass Rate**: 100% (15/15 unit tests)
