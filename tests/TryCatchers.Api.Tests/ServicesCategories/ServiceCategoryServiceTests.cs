using MongoDB.Bson;
using TryCatchers.Api.Tests.Services;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.ServiceCategories.DTOs;
using TryCatchers.Application.ServiceCategories.Services;
using TryCatchers.Domain.ServiceCategories;
using TryCatchers.Domain.Services;

namespace TryCatchers.Api.Tests.ServiceCategories;

public class ServiceCategoryServiceTests
{
    private static ServiceCategoryService CreateService(
        InMemoryServiceCategoryRepository? repository = null) =>
        new(repository ?? new InMemoryServiceCategoryRepository());

    [Fact]
    public async Task CreateAsync_TrimsName_AndReturnsCreatedCategory()
    {
        var repository = new InMemoryServiceCategoryRepository();
        var service = CreateService(repository);

        var created = await service.CreateAsync(new CreateServiceCategoryRequest
        {
            Name = "  Peluqueria  "
        });

        Assert.False(string.IsNullOrWhiteSpace(created.Id));
        Assert.True(ObjectId.TryParse(created.Id, out _));
        Assert.Equal("Peluqueria", created.Name);

        var all = await repository.ListAsync();
        Assert.Single(all);
        Assert.Equal("Peluqueria", all[0].Name);
    }

    [Fact]
    public async Task ListAsync_ReturnsAllCategories()
    {
        var repository = new InMemoryServiceCategoryRepository();

        await repository.SeedAsync(new ServiceCategory { Name = "Barberia" });
        await repository.SeedAsync(new ServiceCategory { Name = "Estetica" });

        var service = CreateService(repository);

        var result = await service.ListAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, c => c.Name == "Barberia");
        Assert.Contains(result, c => c.Name == "Estetica");
    }

    [Fact]
    public async Task UpdateAsync_UpdatesName_AndThrows404WhenMissing()
    {
        var repository = new InMemoryServiceCategoryRepository();
        var category = new ServiceCategory
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Peluqueria"
        };

        await repository.SeedAsync(category);

        var service = CreateService(repository);

        var updated = await service.UpdateAsync(
            category.Id,
            new UpdateServiceCategoryRequest { Name = "  Barberia  " });

        Assert.Equal(category.Id, updated.Id);
        Assert.Equal("Barberia", updated.Name);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateAsync(
                ObjectId.GenerateNewId().ToString(),
                new UpdateServiceCategoryRequest { Name = "Otra" }));

        Assert.Equal("CATEGORY_NOT_FOUND", ex.Code);
    }

    [Fact]
    public async Task DeleteAsync_DeletesCategory_AndThrows404WhenMissing()
    {
        var repository = new InMemoryServiceCategoryRepository();
        var category = new ServiceCategory
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Peluqueria"
        };

        await repository.SeedAsync(category);

        var service = CreateService(repository);

        await service.DeleteAsync(category.Id);

        Assert.Empty(await repository.ListAsync());

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeleteAsync(ObjectId.GenerateNewId().ToString()));

        Assert.Equal("CATEGORY_NOT_FOUND", ex.Code);
    }
    [Fact]
    public async Task DeleteAsync_Throws409WhenCategoryHasServices()
    {
        var serviceRepository = new InMemoryServiceRepository();
        var categoryRepository = new InMemoryServiceCategoryRepository(serviceRepository);

        var category = new ServiceCategory
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Peluqueria"
        };

        await categoryRepository.SeedAsync(category);

        await serviceRepository.SeedAsync(new Service
        {
            Id = ObjectId.GenerateNewId().ToString(),
            CategoryId = category.Id,
            Name = "Corte de cabello",
            Description = "Corte",
            DurationMinutes = 30,
            Price = 5000,
            IsActive = false
        });

        var service = new ServiceCategoryService(categoryRepository);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeleteAsync(category.Id));

        Assert.Equal("CATEGORY_HAS_SERVICES", ex.Code);
    }
}
