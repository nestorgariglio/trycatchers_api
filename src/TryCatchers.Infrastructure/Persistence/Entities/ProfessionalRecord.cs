namespace TryCatchers.Infrastructure.Persistence.Entities;

public sealed class ProfessionalRecord
{
    public string Id { get; set; } = IdGenerator.NewId();

    public string Name { get; set; } = string.Empty;

    public string Specialty { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
