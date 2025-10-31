using System;
using System.ComponentModel.DataAnnotations;

namespace Chat.Infrastructure.Options;

public class JwtOptions
{
    private const int MinimumKeyLength = 32;

    [Required]
    public string Key { get; set; } = string.Empty;

    [Required]
    public string Issuer { get; set; } = "ChatApp";

    [Required]
    public string Audience { get; set; } = "ChatApp";

    [Range(1, int.MaxValue)]
    public int ExpiresMinutes { get; set; } = 60;

    public void ApplyEnvironmentOverrides()
    {
        var key = Environment.GetEnvironmentVariable("JWT_KEY");
        if (!string.IsNullOrWhiteSpace(key))
        {
            Key = key.Trim();
        }

        var issuer = Environment.GetEnvironmentVariable("JWT_ISSUER");
        if (!string.IsNullOrWhiteSpace(issuer))
        {
            Issuer = issuer.Trim();
        }

        var audience = Environment.GetEnvironmentVariable("JWT_AUDIENCE");
        if (!string.IsNullOrWhiteSpace(audience))
        {
            Audience = audience.Trim();
        }

        var expires = Environment.GetEnvironmentVariable("JWT_EXPIRES_MINUTES");
        if (!string.IsNullOrWhiteSpace(expires) && int.TryParse(expires, out var minutes))
        {
            ExpiresMinutes = minutes;
        }
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Key) || Key.Length < MinimumKeyLength)
        {
            throw new InvalidOperationException($"JWT secret key must be at least {MinimumKeyLength} characters long.");
        }

        if (string.IsNullOrWhiteSpace(Issuer))
        {
            throw new InvalidOperationException("JWT issuer must be configured.");
        }

        if (string.IsNullOrWhiteSpace(Audience))
        {
            throw new InvalidOperationException("JWT audience must be configured.");
        }

        if (ExpiresMinutes <= 0)
        {
            throw new InvalidOperationException("JWT expiration must be greater than zero.");
        }
    }
}
