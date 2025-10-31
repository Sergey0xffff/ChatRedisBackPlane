using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Chat.Infrastructure.Mongo;

/// <summary>
/// Hosted service that ensures MongoDB indexes declared by <see cref="IMongoIndexConfigurator"/> implementations exist.
/// </summary>
public sealed class MongoIndexInitializerHostedService : IHostedService
{
    private readonly IEnumerable<IMongoIndexConfigurator> _configurators;
    private readonly IMongoDatabase _database;
    private readonly ILogger<MongoIndexInitializerHostedService> _logger;

    public MongoIndexInitializerHostedService(
        IEnumerable<IMongoIndexConfigurator> configurators,
        IMongoDatabase database,
        ILogger<MongoIndexInitializerHostedService> logger)
    {
        _configurators = configurators;
        _database = database;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_configurators.Any())
        {
            _logger.LogDebug("No Mongo index configurators registered; skipping index initialization.");
            return;
        }

        foreach (var configurator in _configurators)
        {
            var configuratorType = configurator.GetType().Name;
            try
            {
                _logger.LogInformation("Configuring Mongo indexes via {Configurator}", configuratorType);
                await configurator.ConfigureAsync(_database, cancellationToken);
                _logger.LogInformation("Mongo index configuration completed for {Configurator}", configuratorType);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Mongo index configuration failed in {Configurator}", configuratorType);
                throw;
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
