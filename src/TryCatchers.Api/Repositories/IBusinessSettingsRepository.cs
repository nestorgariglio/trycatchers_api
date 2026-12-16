using TryCatchers.Api.Domain;


namespace TryCatchers.Api.Repositories;

public interface IBusinessSettingsRepository
{
    Task<BusinessSettings?> GetBusinessSettingsAsync();
    Task UpdateBusinessSettingsAsync(BusinessSettings businessSettings);
}