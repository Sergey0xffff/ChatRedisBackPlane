using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Chat.Infrastructure.Options;

namespace Chat.Infrastructure.Extensions;

public static class JwtExtensions
{
    public static void AddJwt(this IServiceCollection services, IConfiguration config, string sectionName = "Jwt")
    {
        var jwtSection = config.GetSection(sectionName);
        var jwtOptions = new JwtOptions();
        jwtSection.Bind(jwtOptions);
        jwtOptions.ApplyEnvironmentOverrides();
        jwtOptions.Validate();

        services.AddSingleton(jwtOptions);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key));

        services.AddAuthentication(auth =>
        {
            auth.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            auth.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(configure =>
        {
            configure.RequireHttpsMetadata = false;
            configure.SaveToken = true;
            configure.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtOptions.Issuer,
                ValidAudience = jwtOptions.Audience,
                IssuerSigningKey = key
            };

            // Allow token in query for SignalR websockets
            configure.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var accessToken = context.Request.Query["access_token"].ToString();
                    if (!string.IsNullOrEmpty(accessToken) &&
                        context.HttpContext.Request.Path.StartsWithSegments("/chat"))
                    {
                        context.Token = accessToken;
                    }
                    return Task.CompletedTask;
                }
            };
        });

        services.AddAuthorization();
    }
}
