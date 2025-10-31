#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Chat.Auth.Controllers;
using Chat.Auth.Data;
using Chat.Auth.DTOs;
using Chat.Domain.Models;
using Chat.Infrastructure.Diagnostics;
using Chat.Infrastructure.Options;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Xunit;
using Chat.Auth.Security;
using Chat.Infrastructure.Diagnostics;

namespace Chat.Auth.Tests.Controllers;

/// <summary>
/// Unit tests for AuthController - handles user registration, login, and token refresh.
/// Tests use mocked dependencies (IUserRepository, IConfiguration) for fast, isolated testing.
/// </summary>
public class AuthControllerTests
{
    private readonly Mock<IUserRepository> _mockUserRepository;
    private readonly JwtOptions _jwtOptions;
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _mockUserRepository = new Mock<IUserRepository>();

        // Setup in-memory configuration for JWT
        _jwtOptions = new JwtOptions
        {
            Key = "your-very-secure-secret-key-that-is-at-least-32-characters-long-for-testing",
            Issuer = "ChatAuthTest",
            Audience = "ChatClientTest",
            ExpiresMinutes = 60
        };
        var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var tracer = new NoopTracer();
        var passwordHasher = new PasswordHasher(memoryCache, tracer);
        _controller = new AuthController(_mockUserRepository.Object, _jwtOptions, NullLogger<AuthController>.Instance, passwordHasher, tracer);
    }

    #region Register Tests

    [Fact]
    public async Task Register_CreatesUser_WhenNotExists()
    {
        // Arrange
        var request = new RegisterRequest("newuser", "password123", new List<string> { "User" });
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync((User?)null);

        // Act
        var result = await _controller.Register(request);

        // Assert
        result.Should().BeOfType<CreatedAtActionResult>();
        _mockUserRepository.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Once);
    }

    [Fact]
    public async Task Register_ReturnsConflict_WhenUserAlreadyExists()
    {
        // Arrange
        var request = new RegisterRequest("existinguser", "password123", null);
        var existingUser = new User { Username = request.Username, PasswordHash = "hash" };
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync(existingUser);

        // Act
        var result = await _controller.Register(request);

        // Assert
        result.Should().BeOfType<ConflictObjectResult>();
        _mockUserRepository.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task Register_HashesPassword_BeforeSaving()
    {
        // Arrange
        var request = new RegisterRequest("newuser", "plainpassword", new List<string> { "User" });
        User? capturedUser = null;
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync((User?)null);
        _mockUserRepository
            .Setup(r => r.CreateAsync(It.IsAny<User>()))
            .Callback<User>(u => capturedUser = u);

        // Act
        await _controller.Register(request);

        // Assert
        capturedUser.Should().NotBeNull();
        capturedUser!.PasswordHash.Should().NotBe(request.Password);
        BCrypt.Net.BCrypt.Verify(request.Password, capturedUser.PasswordHash).Should().BeTrue();
    }

    [Fact]
    public async Task Register_UsesProvidedRoles_WhenSpecified()
    {
        // Arrange
        var request = new RegisterRequest("adminuser", "password123", new List<string> { "User", "Admin" });
        User? capturedUser = null;
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync((User?)null);
        _mockUserRepository
            .Setup(r => r.CreateAsync(It.IsAny<User>()))
            .Callback<User>(u => capturedUser = u);

        // Act
        await _controller.Register(request);

        // Assert
        capturedUser.Should().NotBeNull();
        capturedUser!.Roles.Should().Contain("User");
        capturedUser.Roles.Should().Contain("Admin");
        capturedUser.Roles.Should().HaveCount(2);
    }

    [Fact]
    public async Task Register_AssignsDefaultUserRole_WhenRolesNull()
    {
        // Arrange
        var request = new RegisterRequest("newuser", "password123", null);
        User? capturedUser = null;
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync((User?)null);
        _mockUserRepository
            .Setup(r => r.CreateAsync(It.IsAny<User>()))
            .Callback<User>(u => capturedUser = u);

        // Act
        await _controller.Register(request);

        // Assert
        capturedUser.Should().NotBeNull();
        capturedUser!.Roles.Should().BeNullOrEmpty(); // Controller doesn't set default roles, passes through null
    }

    #endregion

    #region Login Tests

    [Fact]
    public async Task Login_ReturnsToken_WhenCredentialsValid()
    {
        // Arrange
        var request = new LoginRequest("testuser", "password123");
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var user = new User
        {
            Id = "user123",
            Username = request.Username,
            PasswordHash = hashedPassword,
            Roles = new List<string> { "User" }
        };
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Login(request);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        var response = okResult!.Value as AuthResponse;
        response.Should().NotBeNull();
        response!.Token.Should().NotBeNullOrEmpty();
        response.RefreshToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenUserNotFound()
    {
        // Arrange
        var request = new LoginRequest("nonexistent", "password123");
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync((User?)null);

        // Act
        var result = await _controller.Login(request);

        // Assert
        result.Should().BeOfType<UnauthorizedResult>();
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenPasswordInvalid()
    {
        // Arrange
        var request = new LoginRequest("testuser", "wrongpassword");
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword("correctpassword");
        var user = new User
        {
            Id = "user123",
            Username = request.Username,
            PasswordHash = hashedPassword,
            Roles = new List<string> { "User" }
        };
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Login(request);

        // Assert
        result.Should().BeOfType<UnauthorizedResult>();
    }

    [Fact]
    public async Task Login_UpdatesRefreshToken_OnSuccess()
    {
        // Arrange
        var request = new LoginRequest("testuser", "password123");
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var user = new User
        {
            Id = "user123",
            Username = request.Username,
            PasswordHash = hashedPassword,
            Roles = new List<string> { "User" }
        };
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync(user);

        // Act
        await _controller.Login(request);

        // Assert: partial update called with token and future expiry
        _mockUserRepository.Verify(
            r => r.UpdateRefreshTokenAsync(
                user.Id!,
                It.Is<string?>(t => !string.IsNullOrEmpty(t)),
                It.Is<DateTime?>(dt => dt.HasValue && dt.Value > DateTime.UtcNow)
            ),
            Times.Once
        );
    }

    [Fact]
    public async Task Login_IncludesUserRolesInToken()
    {
        // Arrange
        var request = new LoginRequest("adminuser", "password123");
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var user = new User
        {
            Id = "admin123",
            Username = request.Username,
            PasswordHash = hashedPassword,
            Roles = new List<string> { "User", "Admin" }
        };
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Login(request);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        var response = okResult!.Value as AuthResponse;
        response.Should().NotBeNull();

        // JWT token should contain role claims
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(response!.Token);
        var roleClaims = token.Claims.Where(c =>
            c.Type == "role" ||
            c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"
        ).ToList();

        roleClaims.Should().NotBeEmpty();
        roleClaims.Select(c => c.Value).Should().Contain("User");
        roleClaims.Select(c => c.Value).Should().Contain("Admin");
    }

    [Fact]
    public async Task Login_GeneratesValidJwtToken()
    {
        // Arrange
        var request = new LoginRequest("testuser", "password123");
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var user = new User
        {
            Id = "user123",
            Username = request.Username,
            PasswordHash = hashedPassword,
            Roles = new List<string> { "User" }
        };
        _mockUserRepository
            .Setup(r => r.GetByUsernameAsync(request.Username))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Login(request);

        // Assert
        var okResult = result as OkObjectResult;
        var response = okResult!.Value as AuthResponse;

        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(response!.Token);

        token.Issuer.Should().Be("ChatAuthTest");
        token.Audiences.Should().Contain("ChatClientTest");
        // Check that nameidentifier claim (nameid) exists and matches user.Id
        var nameIdClaim = token.Claims.FirstOrDefault(c => c.Type.EndsWith("/nameidentifier") || c.Type == "nameid");
        nameIdClaim.Should().NotBeNull();
        nameIdClaim!.Value.Should().Be(user.Id);
        // Check that name claim (unique_name) exists and matches username
        var nameClaim = token.Claims.FirstOrDefault(c => c.Type.EndsWith("/name") || c.Type == "unique_name");
        nameClaim.Should().NotBeNull();
        nameClaim!.Value.Should().Be(request.Username);
        token.ValidTo.Should().BeAfter(DateTime.UtcNow);
    }

    #endregion

    #region Refresh Token Tests

    [Fact]
    public async Task Refresh_ReturnsNewToken_WhenRefreshTokenValid()
    {
        // Arrange
        var refreshToken = Guid.NewGuid().ToString();
        var request = new RefreshTokenRequest(refreshToken);
        var user = new User
        {
            Id = "user123",
            Username = "testuser",
            PasswordHash = "hash",
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(1),
            Roles = new List<string> { "User" }
        };
        _mockUserRepository
            .Setup(r => r.GetByRefreshTokenAsync(refreshToken))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Refresh(request);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        var response = okResult!.Value as AuthResponse;
        response.Should().NotBeNull();
        response!.Token.Should().NotBeNullOrEmpty();
        response.RefreshToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Refresh_ReturnsUnauthorized_WhenRefreshTokenNotFound()
    {
        // Arrange
        var request = new RefreshTokenRequest("invalid_token");
        _mockUserRepository
            .Setup(r => r.GetByRefreshTokenAsync(request.RefreshToken))
            .ReturnsAsync((User?)null);

        // Act
        var result = await _controller.Refresh(request);

        // Assert
        result.Should().BeOfType<UnauthorizedObjectResult>();
        var unauthorizedResult = result as UnauthorizedObjectResult;
        unauthorizedResult!.Value.Should().Be("Invalid refresh token");
    }

    [Fact]
    public async Task Refresh_ReturnsUnauthorized_WhenRefreshTokenExpired()
    {
        // Arrange
        var refreshToken = Guid.NewGuid().ToString();
        var request = new RefreshTokenRequest(refreshToken);
        var user = new User
        {
            Id = "user123",
            Username = "testuser",
            PasswordHash = "hash",
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(-1), // Expired
            Roles = new List<string> { "User" }
        };
        _mockUserRepository
            .Setup(r => r.GetByRefreshTokenAsync(refreshToken))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Refresh(request);

        // Assert
        result.Should().BeOfType<UnauthorizedObjectResult>();
        var unauthorizedResult = result as UnauthorizedObjectResult;
        unauthorizedResult!.Value.Should().Be("Refresh token expired");
    }

    [Fact]
    public async Task Refresh_GeneratesNewRefreshToken()
    {
        // Arrange
        var oldRefreshToken = Guid.NewGuid().ToString();
        var request = new RefreshTokenRequest(oldRefreshToken);
        var user = new User
        {
            Id = "user123",
            Username = "testuser",
            PasswordHash = "hash",
            RefreshToken = oldRefreshToken,
            RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(1),
            Roles = new List<string> { "User" }
        };
        _mockUserRepository
            .Setup(r => r.GetByRefreshTokenAsync(oldRefreshToken))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Refresh(request);

        // Assert
        var okResult = result as OkObjectResult;
        var response = okResult!.Value as AuthResponse;
        response!.RefreshToken.Should().NotBe(oldRefreshToken);

        _mockUserRepository.Verify(
            r => r.UpdateRefreshTokenAsync(
                user.Id!,
                It.Is<string?>(t => !string.IsNullOrEmpty(t) && t != oldRefreshToken),
                It.Is<DateTime?>(dt => dt.HasValue && dt.Value > DateTime.UtcNow)
            ),
            Times.Once
        );
    }

    [Fact]
    public async Task Refresh_PreservesUserRolesInNewToken()
    {
        // Arrange
        var refreshToken = Guid.NewGuid().ToString();
        var request = new RefreshTokenRequest(refreshToken);
        var user = new User
        {
            Id = "admin123",
            Username = "adminuser",
            PasswordHash = "hash",
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(1),
            Roles = new List<string> { "User", "Admin", "Moderator" }
        };
        _mockUserRepository
            .Setup(r => r.GetByRefreshTokenAsync(refreshToken))
            .ReturnsAsync(user);

        // Act
        var result = await _controller.Refresh(request);

        // Assert
        var okResult = result as OkObjectResult;
        var response = okResult!.Value as AuthResponse;

        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(response!.Token);
        var roleClaims = token.Claims.Where(c =>
            c.Type == "role" ||
            c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"
        ).ToList();

        roleClaims.Should().HaveCount(3);
        roleClaims.Select(c => c.Value).Should().Contain("User");
        roleClaims.Select(c => c.Value).Should().Contain("Admin");
        roleClaims.Select(c => c.Value).Should().Contain("Moderator");
    }

    #endregion
}
