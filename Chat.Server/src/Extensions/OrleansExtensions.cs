using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Orleans;
using Orleans.Hosting;
using Orleans.Serialization;

namespace Chat.Server.Extensions
{
    public static class OrleansExtensions
    {
        public static WebApplicationBuilder AddOrleansCluster(this WebApplicationBuilder builder)
        {
            builder.Host.UseOrleans(silo =>
            {
                silo.UseLocalhostClustering()
                    .AddMemoryGrainStorage("chat");
            });

            return builder;
        }
    }
}