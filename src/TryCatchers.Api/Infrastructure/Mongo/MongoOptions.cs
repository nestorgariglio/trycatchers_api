namespace TryCatchers.Api.Infrastructure.Mongo;

public sealed class MongoOptions
{
    public const string ConnectionStringKey = "MONGODB_URI";
    public const string DatabaseNameKey = "MONGODB_DATABASE";

    public string ConnectionString { get; init; } = string.Empty;

    public string DatabaseName { get; init; } = string.Empty;
}
