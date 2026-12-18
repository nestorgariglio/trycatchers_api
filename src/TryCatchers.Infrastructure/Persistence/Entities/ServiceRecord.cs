namespace TryCatchers.Infrastructure.Persistence.Entities;

public sealed class ServiceRecord
{
    public string Id { get; set; } = IdGenerator.NewId();

    public string CategoryId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal Price { get; set; }

    public int DurationMinutes { get; set; }

    public bool IsActive { get; set; } = true;

    public ServiceCategoryRecord Category { get; set; } = null!;
}
