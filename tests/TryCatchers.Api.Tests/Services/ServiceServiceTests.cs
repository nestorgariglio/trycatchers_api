using MongoDB.Bson;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Services.DTOs;
using TryCatchers.Application.Services.Services;
using TryCatchers.Domain.Services;

namespace TryCatchers.Api.Tests.Services;

public class ServiceServiceTests
{
    private static ServiceService CreateService(
        InMemoryServiceRepository? repository = null) =>
        new(repository ?? new InMemoryServiceRepository());

    [Fact]
    public async Task CreateAsync_TrimsFields_AndCreatesActiveService()
    {
        var repository = new InMemoryServiceRepository();
        var service = CreateService(repository);

        var created = await service.CreateAsync(new CreateServiceRequest
        {
            CategoryId = "category-1",
            Name = "  Corte de cabello ",
            Description = "  Corte tradicional ",
            DurationMinutes = 30,
            Price = 5000
        });

        Assert.True(ObjectId.TryParse(created.Id, out _));
        Assert.Equal("Corte de cabello", created.Name);
        Assert.Equal("Corte tradicional", created.Description);
        Assert.Equal("category-1", created.CategoryId);
        Assert.Equal(30, created.DurationMinutes);
        Assert.Equal(5000, created.Price);
        Assert.True(created.IsActive);
    }

    [Fact]
    public async Task ListAsync_FiltersBySearchCategoryAndStatus()
    {
        var repository = new InMemoryServiceRepository();

        await repository.SeedAsync(new Service
        {
            Name = "Corte masculino",
            Description = "Corte tradicional",
            CategoryId = "cat-1",
            IsActive = true
        });

        await repository.SeedAsync(new Service
        {
            Name = "Coloracion",
            Description = "Tinte completo",
            CategoryId = "cat-2",
            IsActive = false
        });

        var service = CreateService(repository);

        var active = await service.ListAsync(null, null, false);
        var search = await service.ListAsync("color", null, true);
        var category = await service.ListAsync(null, "cat-1", true);
        var all = await service.ListAsync(null, null, true);

        Assert.Single(active);
        Assert.Equal("Corte masculino", active[0].Name);

        Assert.Single(search);
        Assert.Equal("Coloracion", search[0].Name);

        Assert.Single(category);
        Assert.Equal("Corte masculino", category[0].Name);

        Assert.Equal(2, all.Count);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesFields_AndThrows404WhenMissing()
    {
        var repository = new InMemoryServiceRepository();

        var existing = new Service
        {
            Id = ObjectId.GenerateNewId().ToString(),
            CategoryId = "cat-1",
            Name = "Corte",
            Description = "Tradicional",
            DurationMinutes = 30,
            Price = 4000,
            IsActive = false
        };

        await repository.SeedAsync(existing);

        var service = CreateService(repository);

        var updated = await service.UpdateAsync(existing.Id, new UpdateServiceRequest
        {
            CategoryId = "cat-2",
            Name = "  Corte nuevo ",
            Description = "  Moderno ",
            DurationMinutes = 45,
            Price = 6000
        });

        Assert.Equal(existing.Id, updated.Id);
        Assert.Equal("cat-2", updated.CategoryId);
        Assert.Equal("Corte nuevo", updated.Name);
        Assert.Equal("Moderno", updated.Description);
        Assert.Equal(45, updated.DurationMinutes);
        Assert.Equal(6000, updated.Price);
        Assert.False(updated.IsActive);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateAsync("invalid-id", new UpdateServiceRequest
            {
                CategoryId = "cat-1",
                Name = "No existe",
                Description = "",
                DurationMinutes = 30,
                Price = 1000
            }));

        Assert.Equal("SERVICE_NOT_FOUND", ex.Code);
    }

    [Fact]
    public async Task UpdateStatusAsync_TogglesStatus_AndThrows404WhenMissing()
    {
        var repository = new InMemoryServiceRepository();

        var existing = new Service
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Corte",
            IsActive = true
        };

        await repository.SeedAsync(existing);

        var service = CreateService(repository);

        var deactivated = await service.UpdateStatusAsync(existing.Id, false);
        Assert.False(deactivated.IsActive);

        var activated = await service.UpdateStatusAsync(existing.Id, true);
        Assert.True(activated.IsActive);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateStatusAsync("invalid-id", false));

        Assert.Equal("SERVICE_NOT_FOUND", ex.Code);
    }
}
