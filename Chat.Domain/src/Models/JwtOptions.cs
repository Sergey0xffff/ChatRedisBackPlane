using System;

namespace Chat.Domain.Models;

[Obsolete("Use Chat.Infrastructure.Options.JwtOptions instead.")]
public record LegacyJwtOptions(string Key, string Issuer, string Audience, int ExpiresMinutes);