namespace TryCatchers.Infrastructure.Persistence.Entities;

public sealed class ServiceCategoryRecord
{
    public string Id { get; set; } = IdGenerator.NewId();

    public string Name { get; set; } = string.Empty;

    public List<ServiceRecord> Services { get; set; } = [];
}
