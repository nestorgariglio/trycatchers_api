using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Api.Domain;

namespace TryCatchers.Api.Repositories
{
    public class BusinessSettingsRepository : IBusinessSettingsRepository
    {
        private readonly IMongoCollection<BusinessSettings> _businessSettingsCollection;
        public BusinessSettingsRepository(IMongoDatabase database)
        {
            _businessSettingsCollection = database.GetCollection<BusinessSettings>("BusinessSettings");
        }
        public async Task<BusinessSettings?> GetBusinessSettingsAsync()
        {
            return await _businessSettingsCollection
                .Find(Builders<BusinessSettings>.Filter.Empty)
                .FirstOrDefaultAsync();
        }
        public async Task UpdateBusinessSettingsAsync(BusinessSettings businessSettings)
        {
            var filter = Builders<BusinessSettings>.Filter.Eq(bs => bs.Id, businessSettings.Id);
            await _businessSettingsCollection.ReplaceOneAsync(filter, businessSettings);
        }
    }
}
