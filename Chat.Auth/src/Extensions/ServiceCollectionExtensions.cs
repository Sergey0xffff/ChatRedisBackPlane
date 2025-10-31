
using Microsoft.OpenApi.Models;

namespace Chat.Auth.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddSwaggerAndControllers(this IServiceCollection services)
    {
        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = "Chat Auth API", Version = "v1" });
        });
    }

    public static void UseSwaggerUIWithDocs(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }
}