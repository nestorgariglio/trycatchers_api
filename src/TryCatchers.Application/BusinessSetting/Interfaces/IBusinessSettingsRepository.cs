using BusinessSettingsEntity = TryCatchers.Domain.Settings.BusinessSettings;

namespace TryCatchers.Application.BusinessSettings.Interfaces;

public interface IBusinessSettingsRepository
{
    Task<BusinessSettingsEntity?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default);

    Task UpdateBusinessSettingsAsync(
        BusinessSettingsEntity businessSettings,
        CancellationToken cancellationToken = default);
}
