using TryCatchers.Application.BusinessSettings.DTOs;

namespace TryCatchers.Application.BusinessSettings.Interfaces;

public interface IBusinessSettingsService
{
    Task<BusinessSettingsResponse?> GetAsync(
        CancellationToken cancellationToken = default);

    Task<BusinessSettingsResponse> UpdateAsync(
        UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken = default);
}
