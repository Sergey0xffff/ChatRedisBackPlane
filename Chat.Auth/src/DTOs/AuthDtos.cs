namespace Chat.Auth.DTOs;

public record RegisterRequest(string Username, string Password, List<string>? Roles = null);
public record LoginRequest(string Username, string Password);
public record AuthResponse(string Token, string RefreshToken, DateTime RefreshTokenExpiresAt);
public record RefreshTokenRequest(string RefreshToken);
