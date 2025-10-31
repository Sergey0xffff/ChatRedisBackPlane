using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Chat.Auth.Data;
using Chat.Auth.Diagnostics;
using Chat.Auth.DTOs;
using Chat.Domain.Models;
using Chat.Infrastructure.Options;
using Chat.Auth.Security;
using Chat.Infrastructure.Diagnostics;
using OpenTelemetry.Trace;

namespace Chat.Auth.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUserRepository _repo;
    private readonly JwtOptions _jwtOptions;
    private readonly ILogger<AuthController> _logger;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAppTracer _tracer;

    public AuthController(IUserRepository repo, JwtOptions jwtOptions, ILogger<AuthController> logger, IPasswordHasher passwordHasher, IAppTracer tracer)
    {
        _repo = repo;
        _jwtOptions = jwtOptions;
        _logger = logger;
        _passwordHasher = passwordHasher;
        _tracer = tracer;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest req)
    {
        using var activity = _tracer.StartActivity("auth.register", ActivityKind.Server);
        activity?.SetTag("auth.username", req.Username);

        try
        {
            // Check if user exists
            using (_tracer.StartActivity("auth.register.check_existing"))
            {
                var existing = await _repo.GetByUsernameAsync(req.Username);
                if (existing != null)
                {
                    AuthMetrics.RegistrationConflict.Add(1);
                    activity?.SetStatus(ActivityStatusCode.Error, "UserExists");
                    return Conflict("User exists");
                }
            }

            var roles = req.Roles?.Take(5).ToList();

            // Hash password via concurrency-limited service
            string passwordHash;
            using (_tracer.StartActivity("auth.register.hash_password"))
            {
                passwordHash = await _passwordHasher.HashAsync(req.Password);
            }

            // Create user object
            var user = new User
            {
                Username = req.Username,
                PasswordHash = passwordHash,
                Roles = roles
            };

            // Insert into database
            using (_tracer.StartActivity("auth.register.insert_user"))
            {
                await _repo.CreateAsync(user);
            }

            AuthMetrics.RegistrationSuccess.Add(1);
            activity?.SetStatus(ActivityStatusCode.Ok);
            activity?.SetTag("auth.user_id", user.Id);

            // Return the created user (without password hash for security)
            var userResponse = new
            {
                user.Id,
                user.Username,
                user.Roles
            };

            return CreatedAtAction(nameof(Register), new { id = user.Id }, userResponse);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Register failed for user {Username}", req.Username);
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            if (TracingFactory.IsTracingEnabled)
                activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName), new KeyValuePair<string, object?>("exception.message", ex.Message)])));
            throw;
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        using var activity = _tracer.StartActivity("auth.login", ActivityKind.Server);
        activity?.SetTag("auth.username", req.Username);

        try
        {
            // Find user by username
            User? user;
            using (_tracer.StartActivity("auth.login.get_user"))
            {
                user = await _repo.GetByUsernameAsync(req.Username);
            }

            if (user == null)
            {
                AuthMetrics.LoginFailed.Add(1);
                activity?.SetStatus(ActivityStatusCode.Error, "UserNotFound");
                return Unauthorized();
            }

            activity?.SetTag("auth.user_id", user.Id);

            // Verify password
            bool passwordValid;
            using (_tracer.StartActivity("auth.login.verify_password"))
            {
                passwordValid = await _passwordHasher.VerifyAsync(req.Password, user.PasswordHash);
            }

            if (!passwordValid)
            {
                AuthMetrics.LoginFailed.Add(1);
                activity?.SetStatus(ActivityStatusCode.Error, "InvalidPassword");
                return Unauthorized();
            }

            // Generate JWT token
            string tokenString;
            using (var tokenActivity = _tracer.StartActivity("auth.login.generate_token"))
            {
                var key = Encoding.UTF8.GetBytes(_jwtOptions.Key);
                var tokenHandler = new JwtSecurityTokenHandler();
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id ?? string.Empty),
                    new Claim(ClaimTypes.Name, user.Username)
                };

                if (user.Roles != null)
                {
                    foreach (var role in user.Roles.Take(5))
                    {
                        claims.Add(new Claim(ClaimTypes.Role, role));
                    }
                }

                var tokenDescriptor = new SecurityTokenDescriptor
                {
                    Subject = new ClaimsIdentity(claims),
                    Expires = DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiresMinutes),
                    Issuer = _jwtOptions.Issuer,
                    Audience = _jwtOptions.Audience,
                    SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
                };

                var token = tokenHandler.CreateToken(tokenDescriptor);
                tokenString = tokenHandler.WriteToken(token);
                tokenActivity?.SetTag("auth.token_length", tokenString.Length);
            }

            // Generate and save refresh token
            string refreshToken;
            DateTime refreshTokenExpiresAt;
            using (_tracer.StartActivity("auth.login.generate_refresh_token"))
            {
                refreshToken = GenerateRefreshToken();
                refreshTokenExpiresAt = DateTime.UtcNow.AddDays(7);
            }

            // Update user with refresh token
            using (_tracer.StartActivity("auth.login.save_refresh_token"))
            {
                if (!string.IsNullOrEmpty(user.Id))
                {
                    await _repo.UpdateRefreshTokenAsync(user.Id, refreshToken, refreshTokenExpiresAt);
                }
                else
                {
                    user.RefreshToken = refreshToken;
                    user.RefreshTokenExpiresAt = refreshTokenExpiresAt;
                    await _repo.UpdateAsync(user);
                }
            }

            AuthMetrics.LoginSuccess.Add(1);
            activity?.SetStatus(ActivityStatusCode.Ok);
            return Ok(new AuthResponse(tokenString, refreshToken, refreshTokenExpiresAt));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Login failed for user {Username}", req.Username);
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            if (TracingFactory.IsTracingEnabled)
                activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName), new KeyValuePair<string, object?>("exception.message", ex.Message)])));
            throw;
        }
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshTokenRequest req)
    {
        using var activity = _tracer.StartActivity("auth.refresh", ActivityKind.Server);

        try
        {
            // Find user by refresh token
            User? user;
            using (_tracer.StartActivity("auth.refresh.get_user_by_token"))
            {
                user = await _repo.GetByRefreshTokenAsync(req.RefreshToken);
            }

            if (user == null)
            {
                const string failureReason = "invalid_refresh_token";
                AuthMetrics.RefreshFailed.Add(1, KeyValuePair.Create<string, object?>("reason", failureReason));
                activity?.SetStatus(ActivityStatusCode.Error, "RefreshTokenInvalid");
                activity?.SetTag("auth.refresh.failure_reason", failureReason);
                _logger.LogWarning("Refresh failed: refresh token not found");
                return Unauthorized("Invalid refresh token");
            }

            activity?.SetTag("auth.user_id", user.Id);

            // Check token expiration
            using (_tracer.StartActivity("auth.refresh.validate_expiration"))
            {
                if (user.RefreshTokenExpiresAt == null || user.RefreshTokenExpiresAt < DateTime.UtcNow)
                {
                    const string failureReason = "refresh_token_expired";
                    AuthMetrics.RefreshFailed.Add(1, KeyValuePair.Create<string, object?>("reason", failureReason));
                    activity?.SetStatus(ActivityStatusCode.Error, "RefreshTokenExpired");
                    activity?.SetTag("auth.refresh.failure_reason", failureReason);
                    _logger.LogWarning("Refresh failed for user {UserId}: refresh token expired at {ExpiresAt}", user.Id, user.RefreshTokenExpiresAt);
                    return Unauthorized("Refresh token expired");
                }
            }

            // Generate new JWT token
            string tokenString;
            using (var tokenActivity = _tracer.StartActivity("auth.refresh.generate_token"))
            {
                var key = Encoding.UTF8.GetBytes(_jwtOptions.Key);
                var tokenHandler = new JwtSecurityTokenHandler();
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id ?? string.Empty),
                    new Claim(ClaimTypes.Name, user.Username)
                };

                if (user.Roles != null)
                {
                    foreach (var role in user.Roles.Take(5))
                    {
                        claims.Add(new Claim(ClaimTypes.Role, role));
                    }
                }

                var tokenDescriptor = new SecurityTokenDescriptor
                {
                    Subject = new ClaimsIdentity(claims),
                    Expires = DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiresMinutes),
                    Issuer = _jwtOptions.Issuer,
                    Audience = _jwtOptions.Audience,
                    SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
                };

                var token = tokenHandler.CreateToken(tokenDescriptor);
                tokenString = tokenHandler.WriteToken(token);
                tokenActivity?.SetTag("auth.token_length", tokenString.Length);
            }

            // Generate new refresh token
            string newRefreshToken;
            DateTime newRefreshTokenExpiresAt;
            using (_tracer.StartActivity("auth.refresh.generate_new_refresh_token"))
            {
                newRefreshToken = GenerateRefreshToken();
                newRefreshTokenExpiresAt = DateTime.UtcNow.AddDays(7);
            }

            // Save new refresh token
            using (_tracer.StartActivity("auth.refresh.update_refresh_token"))
            {
                if (!string.IsNullOrEmpty(user.Id))
                {
                    await _repo.UpdateRefreshTokenAsync(user.Id, newRefreshToken, newRefreshTokenExpiresAt);
                }
                else
                {
                    user.RefreshToken = newRefreshToken;
                    user.RefreshTokenExpiresAt = newRefreshTokenExpiresAt;
                    await _repo.UpdateAsync(user);
                }
            }

            AuthMetrics.RefreshSuccess.Add(1, KeyValuePair.Create<string, object?>("reason", "ok"));
            activity?.SetStatus(ActivityStatusCode.Ok);
            activity?.SetTag("auth.refresh.user_id", user.Id);
            _logger.LogInformation("Refresh succeeded for user {UserId}", user.Id);
            return Ok(new AuthResponse(tokenString, newRefreshToken, newRefreshTokenExpiresAt));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Refresh failed");
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            if (TracingFactory.IsTracingEnabled)
                activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection([new KeyValuePair<string, object?>("exception.type", ex.GetType().FullName), new KeyValuePair<string, object?>("exception.message", ex.Message)])));
            throw;
        }
    }

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke(RefreshTokenRequest req)
    {
        using var activity = _tracer.StartActivity("auth.revoke", ActivityKind.Server);

        var user = await _repo.GetByRefreshTokenAsync(req.RefreshToken);
        if (user == null)
        {
            AuthMetrics.RefreshFailed.Add(1);
            activity?.SetStatus(ActivityStatusCode.Error, "RefreshTokenInvalid");
            return NotFound("Invalid refresh token");
        }

        user.RefreshToken = null;
        user.RefreshTokenExpiresAt = null;
        if (!string.IsNullOrEmpty(user.Id))
        {
            await _repo.UpdateRefreshTokenAsync(user.Id, null, null);
        }
        else
        {
            await _repo.UpdateAsync(user);
        }

        activity?.SetStatus(ActivityStatusCode.Ok);
        return Ok(new { message = "Refresh token revoked" });
    }

    private static string GenerateRefreshToken()
    {
        var randomNumber = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);
        return Convert.ToBase64String(randomNumber);
    }
}
