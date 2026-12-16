namespace TryCatchers.Domain.Professionals;

/// <summary>
/// Represents a service provider persisted in the <c>professionals</c> collection.
/// </summary>
public sealed class Professional
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
