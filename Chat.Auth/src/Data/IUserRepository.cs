using Chat.Domain.Models;

namespace Chat.Auth.Data;

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username);
    Task<User?> GetByRefreshTokenAsync(string refreshToken);
    Task CreateAsync(User user);
    Task UpdateAsync(User user);
    Task UpdateRefreshTokenAsync(string userId, string? refreshToken, DateTime? refreshTokenExpiresAt);
}
