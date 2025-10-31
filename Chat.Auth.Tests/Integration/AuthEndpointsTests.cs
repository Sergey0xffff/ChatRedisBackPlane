#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Chat.Auth.DTOs;
using Chat.Domain.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Chat.Auth.Tests.Integration;

/// <summary>
/// Integration tests for Auth API endpoints using WebApplicationFactory.
/// NOTE: These tests require MongoDB running on mongodb://localhost:27017
/// Use: docker-compose up -d mongodb
/// </summary>
public class AuthEndpointsTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly string _testUsername;

    public AuthEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = _factory.CreateClient();
        _testUsername = $"testuser_{Guid.NewGuid():N}";
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [IntegrationFact]
    public async Task Register_ShouldCreateNewUser()
    {
        // Arrange
        var request = new RegisterRequest(
            Username: _testUsername,
            Password: "SecurePass123!",
            Roles: new List<string> { "User" }
        );

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        // Parse the response as dynamic object
        var userResponse = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        userResponse.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Object);

        // ASP.NET Core returns JSON with camelCase by default (username, not Username)
        var username = userResponse.GetProperty("username").GetString();
        username.Should().Be(_testUsername);

        var roles = userResponse.GetProperty("roles").EnumerateArray()
            .Select(r => r.GetString()).ToList();
        roles.Should().Contain("User");
    }

    [IntegrationFact]
    public async Task Register_ShouldReturnConflict_WhenUserExists()
    {
        // Arrange
        var request = new RegisterRequest(
            Username: _testUsername,
            Password: "SecurePass123!",
            Roles: null
        );

        // Act - First registration
        await _client.PostAsJsonAsync("/api/auth/register", request);

        // Act - Second registration (duplicate)
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [IntegrationFact]
    public async Task Login_ShouldReturnTokens_WithValidCredentials()
    {
        // Arrange - Register user first
        var registerRequest = new RegisterRequest(
            Username: _testUsername,
            Password: "SecurePass123!",
            Roles: new List<string> { "User" }
        );
        await _client.PostAsJsonAsync("/api/auth/register", registerRequest);

        var loginRequest = new LoginRequest(
            Username: _testUsername,
            Password: "SecurePass123!"
        );

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var authResponse = await response.Content.ReadFromJsonAsync<AuthResponse>();
        authResponse.Should().NotBeNull();
        authResponse!.Token.Should().NotBeNullOrEmpty();
        authResponse.RefreshToken.Should().NotBeNullOrEmpty();
    }

    [IntegrationFact]
    public async Task Login_ShouldReturnUnauthorized_WithInvalidPassword()
    {
        // Arrange - Register user first
        var registerRequest = new RegisterRequest(
            Username: _testUsername,
            Password: "CorrectPass123!",
            Roles: null
        );
        await _client.PostAsJsonAsync("/api/auth/register", registerRequest);

        var loginRequest = new LoginRequest(
            Username: _testUsername,
            Password: "WrongPassword!"
        );

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [IntegrationFact]
    public async Task Login_ShouldReturnUnauthorized_WithNonexistentUser()
    {
        // Arrange
        var loginRequest = new LoginRequest(
            Username: "nonexistent_user_12345",
            Password: "AnyPassword123!"
        );

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [IntegrationFact]
    public async Task Refresh_ShouldReturnNewTokens_WithValidRefreshToken()
    {
        // Arrange - Register and login to get refresh token
        var registerRequest = new RegisterRequest(
            Username: _testUsername,
            Password: "SecurePass123!",
            Roles: new List<string> { "User" }
        );
        await _client.PostAsJsonAsync("/api/auth/register", registerRequest);

        var loginRequest = new LoginRequest(_testUsername, "SecurePass123!");
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);
        var loginData = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var refreshRequest = new RefreshTokenRequest(loginData!.RefreshToken);

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/refresh", refreshRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var authResponse = await response.Content.ReadFromJsonAsync<AuthResponse>();
        authResponse.Should().NotBeNull();
        authResponse!.Token.Should().NotBeNullOrEmpty();
        authResponse.RefreshToken.Should().NotBeNullOrEmpty();
        authResponse.RefreshToken.Should().NotBe(loginData.RefreshToken); // Should be new token
    }

    [IntegrationFact]
    public async Task Refresh_ShouldReturnUnauthorized_WithInvalidRefreshToken()
    {
        // Arrange
        var refreshRequest = new RefreshTokenRequest("invalid_refresh_token_12345");

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/refresh", refreshRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [IntegrationFact]
    public async Task FullAuthFlow_ShouldWork_RegisterLoginRefresh()
    {
        // Step 1: Register
        var registerRequest = new RegisterRequest(
            Username: _testUsername,
            Password: "SecurePass123!",
            Roles: new List<string> { "User", "Admin" }
        );
        var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", registerRequest);
        registerResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        // Step 2: Login
        var loginRequest = new LoginRequest(_testUsername, "SecurePass123!");
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginData = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        loginData.Should().NotBeNull();

        // Step 3: Refresh
        // Wait 1 second to ensure JWT timestamps differ (iat claim)
        await Task.Delay(1000);

        var refreshRequest = new RefreshTokenRequest(loginData!.RefreshToken);
        var refreshResponse = await _client.PostAsJsonAsync("/api/auth/refresh", refreshRequest);
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshData = await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>();
        refreshData.Should().NotBeNull();

        // JWT token should be different after 1 second (different iat/exp claims)
        refreshData!.Token.Should().NotBe(loginData.Token, "JWT should be regenerated with new timestamp");

        // Refresh token should definitely be different (always regenerated)
        refreshData.RefreshToken.Should().NotBe(loginData.RefreshToken, "Refresh token should be regenerated");
    }

    [IntegrationFact]
    public async Task JWT_ShouldContainCorrectClaims()
    {
        // Arrange - Register user with multiple roles
        var registerRequest = new RegisterRequest(
            Username: _testUsername,
            Password: "SecurePass123!",
            Roles: new List<string> { "User", "Admin", "Moderator" }
        );
        await _client.PostAsJsonAsync("/api/auth/register", registerRequest);

        var loginRequest = new LoginRequest(_testUsername, "SecurePass123!");

        // Act
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);
        var authResponse = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        // Assert - Decode JWT and check claims
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(authResponse!.Token);

        // Check for user identifier claim (ASP.NET uses "nameid" by default, not "sub")
        token.Claims.Should().Contain(c =>
            (c.Type == "nameid" || c.Type == "sub") && !string.IsNullOrEmpty(c.Value),
            "JWT should contain user ID claim");

        // Check for username claim
        token.Claims.Should().Contain(c =>
            c.Type == "unique_name" && c.Value == _testUsername,
            "JWT should contain username claim");

        var roleClaims = token.Claims.Where(c =>
            c.Type == "role" ||
            c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"
        ).Select(c => c.Value).ToList();

        roleClaims.Should().Contain("User");
        roleClaims.Should().Contain("Admin");
        roleClaims.Should().Contain("Moderator");
    }

    [IntegrationFact]
    public async Task PasswordHashing_ShouldBeSecure()
    {
        // Arrange
        var password = "MySecurePassword123!";
        var registerRequest = new RegisterRequest(
            Username: _testUsername,
            Password: password,
            Roles: null
        );

        // Act
        await _client.PostAsJsonAsync("/api/auth/register", registerRequest);

        // Assert - Try to login with correct password (should work)
        var loginCorrect = new LoginRequest(_testUsername, password);
        var responseCorrect = await _client.PostAsJsonAsync("/api/auth/login", loginCorrect);
        responseCorrect.StatusCode.Should().Be(HttpStatusCode.OK);

        // Assert - Try to login with slightly different password (should fail)
        var loginWrong = new LoginRequest(_testUsername, password + "x");
        var responseWrong = await _client.PostAsJsonAsync("/api/auth/login", loginWrong);
        responseWrong.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
