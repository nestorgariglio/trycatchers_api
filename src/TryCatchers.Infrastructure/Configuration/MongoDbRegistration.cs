using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace TryCatchers.Infrastructure.Configuration;

public sealed class MongoDbOptions
{
    [Required(ErrorMessage = "Missing required configuration: MONGODB_URI.")]
    public string Uri { get; set; } = string.Empty;

    [Required(ErrorMessage = "Missing required configuration: MONGODB_DATABASE.")]
    public string DatabaseName { get; set; } = string.Empty;
}

/// <summary>
/// Registers MongoDB client and database instances as singletons so connection pooling is reused across requests.
/// </summary>
public static class MongoDbRegistration
{
    public static IServiceCollection AddMongoDb(this IServiceCollection services)
    {
        services.AddOptions<MongoDbOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.Uri = config["MONGODB_URI"] ?? string.Empty;
                options.DatabaseName = config["MONGODB_DATABASE"] ?? string.Empty;
            })
            .ValidateDataAnnotations()
            .Validate(options =>
            {
                try
                {
                    MongoClientSettings.FromConnectionString(options.Uri);
                    return true;
                }
                catch
                {
                    return false;
                }
            }, "Invalid configuration: MONGODB_URI is not a valid MongoDB connection string.")
            .ValidateOnStart();

        services.AddSingleton<IMongoClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MongoDbOptions>>().Value;
            var settings = MongoClientSettings.FromConnectionString(options.Uri);
            settings.ServerApi = new ServerApi(ServerApiVersion.V1);
            return new MongoClient(settings);
        });

        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MongoDbOptions>>().Value;
            return sp.GetRequiredService<IMongoClient>().GetDatabase(options.DatabaseName);
        });

        return services;
    }
}
