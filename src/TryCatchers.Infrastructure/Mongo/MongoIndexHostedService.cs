using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace TryCatchers.Infrastructure.Mongo;

/// <summary>
/// Crea los índices de MongoDB requeridos por los invariantes de colección acordados antes de que
/// la aplicación comience a aceptar solicitudes. Los servicios alojados se inician antes de que Kestrel 
/// comience a escuchar; por lo tanto, ninguna operación de escritura puede llegar a una colección sin que 
/// sus índices estén ya establecidos.
/// </summary>
internal sealed class MongoIndexHostedService(
    IMongoDatabase database,
    IHostEnvironment environment,
    ILogger<MongoIndexHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await MongoIndexInitializer.EnsureIndexesAsync(database, cancellationToken);
            logger.LogInformation(
                "MongoDB indexes ensured for database {DatabaseName}.",
                database.DatabaseNamespace.DatabaseName);
        }
        catch (Exception exception) when (!environment.IsProduction())
        {
            logger.LogError(
                exception,
                "MongoDB indexes could not be created for database {DatabaseName}. Continuing outside production.",
                database.DatabaseNamespace.DatabaseName);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
