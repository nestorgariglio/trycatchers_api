namespace TryCatchers.Domain.ServiceCategories;

/// <summary>
/// Represents a service category persisted in the service_categories collection.
/// </summary>
public sealed class ServiceCategory
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}