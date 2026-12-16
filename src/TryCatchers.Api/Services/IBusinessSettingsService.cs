using TryCatchers.Api.DTOs;

namespace TryCatchers.Api.Services;

public interface IBusinessSettingsService
{
    Task<BusinessSettingsResponse?> GetAsync();

    Task<List<string>> UpdateAsync(UpdateBusinessSettingsRequest request);
}
