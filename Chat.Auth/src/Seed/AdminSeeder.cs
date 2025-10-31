using Chat.Auth.Data;
using Chat.Domain.Models;
using MongoDB.Driver;
using Microsoft.Extensions.Logging;
using Chat.Auth.Security;

namespace Chat.Auth.Seed;

public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        try
        {
            var username = Environment.GetEnvironmentVariable("ADMIN_USERNAME") ?? "admin";
            var user = await repo.GetByUsernameAsync(username);
            if (user != null) return;

            var password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
            if (string.IsNullOrEmpty(password))
            {
                logger.LogWarning("Admin not created: missing ADMIN_PASSWORD environment variable");
                return;
            }

            var roles = (Environment.GetEnvironmentVariable("ADMIN_ROLES") ?? "Admin")
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(r => r.Trim()).ToList();

            var admin = new User
            {
                Username = username,
                PasswordHash = await hasher.HashAsync(password),
                Roles = roles
            };

            await repo.CreateAsync(admin);
            logger.LogInformation("Admin user '{Username}' created with roles: {Roles}", username, string.Join(", ", roles));
        }
        catch (MongoCommandException mex)
        {
            logger.LogError(mex, "MongoDB command failed during admin seed");
        }
        catch (MongoAuthenticationException aex)
        {
            logger.LogError(aex, "MongoDB authentication failed during admin seed");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error during admin seed");
        }
    }
}