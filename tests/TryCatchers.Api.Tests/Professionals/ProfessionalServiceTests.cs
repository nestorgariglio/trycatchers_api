using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Professionals.DTOs;
using TryCatchers.Application.Professionals.Services;
using TryCatchers.Domain.Professionals;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Api.Tests.Professionals;

public class ProfessionalServiceTests
{
    private static ProfessionalService CreateService(InMemoryProfessionalRepository? repository = null) =>
        new(repository ?? new InMemoryProfessionalRepository());

    [Fact]
    public async Task CreateAsync_TrimsFields_AndForcesIsActiveTrue()
    {
        var repository = new InMemoryProfessionalRepository();
        var service = CreateService(repository);

        var created = await service.CreateAsync(new CreateProfessionalRequest
        {
            Name = "  Lucas Mendez  ",
            Specialty = "  Barbero Master ",
            Phone = " +54 379 4521889 "
        });

        Assert.False(string.IsNullOrWhiteSpace(created.Id));
        Assert.Equal(24, created.Id.Length);
        Assert.True(created.Id.All(Uri.IsHexDigit));
        Assert.Equal("Lucas Mendez", created.Name);
        Assert.Equal("Barbero Master", created.Specialty);
        Assert.Equal("+54 379 4521889", created.Phone);
        Assert.True(created.IsActive);

        var all = await repository.ListAsync(includeInactive: true);
        Assert.Single(all);
        Assert.True(all[0].IsActive);
    }

    [Fact]
    public async Task ListAsync_ReturnsOnlyActiveProfessionals_UnlessIncludeInactiveIsTrue()
    {
        var repository = new InMemoryProfessionalRepository();
        await repository.SeedAsync(new Professional
        {
            Name = "Zoe Activa",
            Specialty = "Estetica",
            Phone = "3794000001",
            IsActive = true
        });
        await repository.SeedAsync(new Professional
        {
            Name = "Ana Inactiva",
            Specialty = "Barberia",
            Phone = "3794000002",
            IsActive = false
        });
        var service = CreateService(repository);

        var activeOnly = await service.ListAsync(includeInactive: false);
        var withInactive = await service.ListAsync(includeInactive: true);

        Assert.Single(activeOnly);
        Assert.Equal("Zoe Activa", activeOnly[0].Name);

        Assert.Equal(2, withInactive.Count);
        Assert.Equal("Ana Inactiva", withInactive[0].Name);
        Assert.Equal("Zoe Activa", withInactive[1].Name);
    }

    [Fact]
    public async Task UpdateAsync_TrimsFields_PreservesIsActive_AndThrows404WhenMissing()
    {
        var repository = new InMemoryProfessionalRepository();
        var inactive = new Professional
        {
            Id = IdGenerator.NewId(),
            Name = "Camila Paredes",
            Specialty = "Estilista",
            Phone = "3794111111",
            IsActive = false
        };
        await repository.SeedAsync(inactive);
        var service = CreateService(repository);

        var updated = await service.UpdateAsync(inactive.Id, new UpdateProfessionalRequest
        {
            Name = "  Camila Paredes S. ",
            Specialty = " Colorista ",
            Phone = " 3794222222 "
        });

        Assert.Equal(inactive.Id, updated.Id);
        Assert.Equal("Camila Paredes S.", updated.Name);
        Assert.Equal("Colorista", updated.Specialty);
        Assert.Equal("3794222222", updated.Phone);
        Assert.False(updated.IsActive);

        var missingEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateAsync(IdGenerator.NewId(), new UpdateProfessionalRequest
            {
                Name = "No Existe",
                Specialty = "Barberia",
                Phone = "3794000000"
            }));
        Assert.Equal("PROFESSIONAL_NOT_FOUND", missingEx.Code);

        var invalidIdEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateAsync("invalid-id", new UpdateProfessionalRequest
            {
                Name = "No Existe",
                Specialty = "Barberia",
                Phone = "3794000000"
            }));
        Assert.Equal("PROFESSIONAL_NOT_FOUND", invalidIdEx.Code);
    }

    [Fact]
    public async Task UpdateStatusAsync_TogglesIsActive_AndThrows404WhenMissing()
    {
        var repository = new InMemoryProfessionalRepository();
        var pro = new Professional
        {
            Id = IdGenerator.NewId(),
            Name = "Martin Gomez",
            Specialty = "Kinesiologo",
            Phone = "3794333333",
            IsActive = true
        };
        await repository.SeedAsync(pro);
        var service = CreateService(repository);

        var deactivated = await service.UpdateStatusAsync(pro.Id, new UpdateProfessionalStatusRequest { IsActive = false });
        Assert.Equal(pro.Id, deactivated.Id);
        Assert.False(deactivated.IsActive);

        var reactivated = await service.UpdateStatusAsync(pro.Id, new UpdateProfessionalStatusRequest { IsActive = true });
        Assert.Equal(pro.Id, reactivated.Id);
        Assert.True(reactivated.IsActive);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateStatusAsync("not-an-object-id", new UpdateProfessionalStatusRequest { IsActive = false }));
        Assert.Equal("PROFESSIONAL_NOT_FOUND", ex.Code);
    }
}
