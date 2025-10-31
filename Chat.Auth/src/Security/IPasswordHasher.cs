namespace Chat.Auth.Security;

public interface IPasswordHasher
{
    Task<string> HashAsync(string password, CancellationToken cancellationToken = default);
    Task<bool> VerifyAsync(string password, string passwordHash, CancellationToken cancellationToken = default);
}

