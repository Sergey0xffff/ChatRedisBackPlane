# Chat.Auth.Tests

Comprehensive test suite for the Chat.Auth authentication service.

## Overview

This test project provides **35 tests** covering:
- **16 Unit Tests** (fast, run by default)
- **19 Integration Tests** (require MongoDB, skipped by default)

## Test Structure

```
Chat.Auth.Tests/
├── Controllers/
│   └── AuthControllerTests.cs          # 16 unit tests for AuthController
├── Data/
│   └── UserRepositoryTests.cs          # 10 integration tests for UserRepository
└── Integration/
    └── AuthEndpointsTests.cs           # 11 integration tests for Auth API endpoints
```

## Running Tests

### Run All Unit Tests (Fast)
```bash
cd Chat.Auth.Tests
dotnet test
```

**Result**: 16 tests pass, 19 integration tests skipped (require MongoDB)

### Run All Tests Including Integration Tests
```bash
# Start MongoDB first
docker-compose up -d mongodb

# Run all tests
cd Chat.Auth.Tests
dotnet test --filter "FullyQualifiedName!=Skip"
```

### Run Specific Test Categories
```bash
# Only unit tests for AuthController
dotnet test --filter "FullyQualifiedName~Controllers.AuthControllerTests"

# Only integration tests for UserRepository
dotnet test --filter "FullyQualifiedName~Data.UserRepositoryTests"

# Only integration tests for Auth API endpoints
dotnet test --filter "FullyQualifiedName~Integration.AuthEndpointsTests"
```

## Test Coverage

### Controllers/AuthControllerTests.cs (16 tests)

**Register Endpoint (5 tests)**
- ✅ `Register_CreatesUser_WhenNotExists` - Successful user registration
- ✅ `Register_ReturnsConflict_WhenUserAlreadyExists` - Duplicate username validation
- ✅ `Register_HashesPassword_BeforeSaving` - BCrypt password hashing
- ✅ `Register_UsesProvidedRoles_WhenSpecified` - Custom roles support
- ✅ `Register_AssignsDefaultUserRole_WhenRolesNull` - Default role handling

**Login Endpoint (6 tests)**
- ✅ `Login_ReturnsToken_WhenCredentialsValid` - Successful authentication
- ✅ `Login_ReturnsUnauthorized_WhenUserNotFound` - Invalid username handling
- ✅ `Login_ReturnsUnauthorized_WhenPasswordInvalid` - Wrong password handling
- ✅ `Login_UpdatesRefreshToken_OnSuccess` - Refresh token generation
- ✅ `Login_IncludesUserRolesInToken` - JWT role claims validation
- ✅ `Login_GeneratesValidJwtToken` - JWT structure and claims validation

**Refresh Token Endpoint (5 tests)**
- ✅ `Refresh_ReturnsNewToken_WhenRefreshTokenValid` - Successful token refresh
- ✅ `Refresh_ReturnsUnauthorized_WhenRefreshTokenNotFound` - Invalid token handling
- ✅ `Refresh_ReturnsUnauthorized_WhenRefreshTokenExpired` - Expired token handling
- ✅ `Refresh_GeneratesNewRefreshToken` - New refresh token generation
- ✅ `Refresh_PreservesUserRolesInNewToken` - Role persistence across refresh

### Data/UserRepositoryTests.cs (10 integration tests)

**MongoDB Integration Tests**
- ⏭️ `CreateAsync_ShouldPersistUser` - User creation in MongoDB
- ⏭️ `GetByUsernameAsync_ShouldReturnUser` - User retrieval by username
- ⏭️ `GetByUsernameAsync_ShouldReturnNull_WhenUserNotFound` - Missing user handling
- ⏭️ `UpdateAsync_ShouldUpdateUserData` - User data updates
- ⏭️ `GetByRefreshTokenAsync_ShouldReturnUser` - User retrieval by refresh token
- ⏭️ `GetByRefreshTokenAsync_ShouldReturnNull_WhenTokenNotFound` - Missing token handling
- ⏭️ `Username_ShouldBeCaseInsensitive` - Case-insensitive username matching
- ⏭️ `CreateAsync_WithSpecialCharactersInUsername_ShouldWork` - Special character support (e.g., emails)
- ⏭️ `RefreshToken_ShouldBeUpdatable` - Refresh token updates

### Integration/AuthEndpointsTests.cs (11 integration tests)

**Full Auth API Flow Tests**
- ⏭️ `Register_ShouldCreateNewUser` - POST /api/auth/register
- ⏭️ `Register_ShouldReturnConflict_WhenUserExists` - Duplicate registration
- ⏭️ `Login_ShouldReturnTokens_WithValidCredentials` - POST /api/auth/login
- ⏭️ `Login_ShouldReturnUnauthorized_WithInvalidPassword` - Invalid credentials
- ⏭️ `Login_ShouldReturnUnauthorized_WithNonexistentUser` - Missing user
- ⏭️ `Refresh_ShouldReturnNewTokens_WithValidRefreshToken` - POST /api/auth/refresh
- ⏭️ `Refresh_ShouldReturnUnauthorized_WithInvalidRefreshToken` - Invalid refresh token
- ⏭️ `FullAuthFlow_ShouldWork_RegisterLoginRefresh` - Complete auth flow (Register → Login → Refresh)
- ⏭️ `JWT_ShouldContainCorrectClaims` - JWT claims validation
- ⏭️ `PasswordHashing_ShouldBeSecure` - BCrypt security validation

## Technologies Used

- **xUnit 2.9.2** - Test framework
- **Moq 4.20.72** - Mocking library for unit tests
- **FluentAssertions 6.12.1** - Fluent assertion library (free Apache 2.0 version)
- **Microsoft.AspNetCore.Mvc.Testing 9.0.10** - WebApplicationFactory for integration tests
- **Microsoft.AspNetCore.TestHost 9.0.10** - In-memory test server
- **BCrypt.Net** - Password hashing (tested in Auth service)
- **MongoDB.Driver** - Database integration tests

## Key Testing Patterns

### Unit Tests
```csharp
// Mock dependencies with Moq
var mockUserRepository = new Mock<IUserRepository>();
mockUserRepository.Setup(r => r.GetByUsernameAsync(username)).ReturnsAsync(user);

// Use in-memory configuration for JWT settings
var configData = new Dictionary<string, string?>
{
    { "Jwt:Key", "test-key-at-least-32-characters-long" },
    { "Jwt:Issuer", "ChatAuthTest" }
};
var configuration = new ConfigurationBuilder()
    .AddInMemoryCollection(configData)
    .Build();

// Assert with FluentAssertions
result.Should().BeOfType<OkObjectResult>();
response!.Token.Should().NotBeNullOrEmpty();
```

### Integration Tests
```csharp
// Use WebApplicationFactory for full HTTP testing
public class AuthEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact(Skip = "Requires running MongoDB instance")]
    public async Task Login_ShouldReturnTokens_WithValidCredentials()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
```

## Important Notes

### FluentAssertions Version
This project uses **FluentAssertions 6.12.1** (last free Apache 2.0 version). Versions 7.0+ require a commercial Xceed license and will show license warnings during test runs.

### Integration Tests
Integration tests are marked with `[Fact(Skip = "Requires running MongoDB instance")]` and won't run by default. To run them:

1. Start MongoDB:
   ```bash
   docker-compose up -d mongodb
   ```

2. Remove the Skip attribute or run specific tests:
   ```bash
   dotnet test --filter "FullyQualifiedName~Integration"
   ```

3. Integration tests use isolated test databases that are automatically cleaned up after each test.

### JWT Token Testing
JWT tokens are validated by:
- Decoding with `JwtSecurityTokenHandler`
- Checking issuer, audience, and expiration
- Validating claims (username, roles, etc.)
- Ensuring proper signing

### Password Security
All password tests verify:
- BCrypt hashing before storage
- Password verification on login
- No plain-text passwords in database

## Test Results

```
Test summary: total: 35, failed: 0, succeeded: 16, skipped: 19
Build succeeded in ~7s
```

- **16 unit tests** pass in ~3.5 seconds
- **19 integration tests** skipped (require MongoDB)
- **0 failures** - all tests passing ✅

## Contributing

When adding new tests:
1. Follow existing naming conventions: `MethodName_ExpectedBehavior_Scenario`
2. Use FluentAssertions for all assertions
3. Mark integration tests with `[Fact(Skip = "Requires running MongoDB instance")]`
4. Add XML documentation comments for test classes
5. Group related tests using `#region` blocks
6. Keep unit tests fast (< 1 second each)

## CI/CD Integration

For CI pipelines:
```yaml
# Only run unit tests (fast)
- run: dotnet test --filter "FullyQualifiedName!~Integration&FullyQualifiedName!~Data.UserRepositoryTests"

# Or run all tests if MongoDB is available
services:
  mongodb:
    image: mongo:latest
    ports:
      - 27017:27017
steps:
  - run: dotnet test
```
