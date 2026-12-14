using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using TryCatchers.Application.Auth.DTOs;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Auth.Services;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;

namespace TryCatchers.Api.Tests.Auth;

public class AuthServiceTests
{
    private const string TestJwtSecret = "test-super-secret-jwt-key-at-least-32-chars!";

    private static AuthService CreateService(
        InMemoryUserRepository? repository = null,
        IPasswordHasherService? hasher = null,
        IJwtTokenGenerator? tokenGenerator = null)
    {
        return new AuthService(
            repository ?? new InMemoryUserRepository(),
            hasher ?? new IdentityPasswordHasherService(),
            tokenGenerator ?? new JwtTokenGenerator(Options.Create(new JwtOptions
            {
                Secret = TestJwtSecret,
                ExpirationMinutes = 60
            })));
    }

    [Fact]
    public async Task RegisterAsync_NormalizesEmail_ForcesClientRole_AndHashesPassword()
    {
        var repository = new InMemoryUserRepository();
        var hasher = new IdentityPasswordHasherService();
        var service = CreateService(repository, hasher);

        var response = await service.RegisterAsync(new RegisterRequest
        {
            Name = "  Ana Gomez  ",
            Email = "  ANA.GOMEZ@Example.COM ",
            Phone = " +54 379 4000000 ",
            Password = "Password123!"
        });

        Assert.False(string.IsNullOrWhiteSpace(response.Token));
        Assert.Equal("Ana Gomez", response.User.Name);
        Assert.Equal("ana.gomez@example.com", response.User.Email);
        Assert.Equal("+54 379 4000000", response.User.Phone);
        Assert.Equal(UserRoles.Client, response.User.Role);

        var stored = await repository.GetByEmailAsync("ana.gomez@example.com");
        Assert.NotNull(stored);
        Assert.True(stored.IsActive);
        Assert.NotEqual("Password123!", stored.PasswordHash);
        Assert.True(hasher.VerifyPassword(stored, stored.PasswordHash, "Password123!"));
    }

    [Fact]
    public async Task RegisterAsync_ThrowsConflict_WhenEmailAlreadyExists()
    {
        var repository = new InMemoryUserRepository();
        await repository.SeedAsync(new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Existing",
            Email = "dup@example.com",
            Phone = "123456",
            PasswordHash = "hash",
            Role = UserRoles.Client,
            IsActive = true
        });
        var service = CreateService(repository);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RegisterAsync(new RegisterRequest
            {
                Name = "Other",
                Email = "DUP@example.com",
                Phone = "999999",
                Password = "Password123!"
            }));

        Assert.Equal("EMAIL_ALREADY_EXISTS", ex.Code);
    }

    [Fact]
    public async Task LoginAsync_VerifiesPasswordHashCreatedByAdminSeederBsonDocumentHasher()
    {
        var seederHasher = new PasswordHasher<BsonDocument>();
        var seededDoc = new BsonDocument { { "email", "admin@trycatchers.local" } };
        var seededHash = seederHasher.HashPassword(seededDoc, "AdminPass123!");

        var repository = new InMemoryUserRepository();
        await repository.SeedAsync(new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Admin",
            Email = "admin@trycatchers.local",
            Phone = null,
            PasswordHash = seededHash,
            Role = UserRoles.Admin,
            IsActive = true
        });
        var service = CreateService(repository);

        var response = await service.LoginAsync(new LoginRequest
        {
            Email = "ADMIN@trycatchers.local",
            Password = "AdminPass123!"
        });

        Assert.Equal(UserRoles.Admin, response.User.Role);
        Assert.Null(response.User.Phone);
        Assert.False(string.IsNullOrWhiteSpace(response.Token));
    }

    [Fact]
    public async Task LoginAsync_ThrowsUnauthorized_WhenUserMissingOrPasswordInvalid()
    {
        var repository = new InMemoryUserRepository();
        var hasher = new IdentityPasswordHasherService();
        var user = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Client",
            Email = "client@example.com",
            Phone = "123456",
            Role = UserRoles.Client,
            IsActive = true
        };
        user.PasswordHash = hasher.HashPassword(user, "CorrectPass123!");
        await repository.SeedAsync(user);

        var service = CreateService(repository, hasher);

        var missingEx = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.LoginAsync(new LoginRequest { Email = "missing@example.com", Password = "Any" }));
        var wrongEx = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.LoginAsync(new LoginRequest { Email = "client@example.com", Password = "Wrong" }));

        Assert.Equal("INVALID_CREDENTIALS", missingEx.Code);
        Assert.Equal("INVALID_CREDENTIALS", wrongEx.Code);
        Assert.Equal(missingEx.Message, wrongEx.Message);
    }

    [Fact]
    public async Task LoginAsync_ThrowsForbiddenOnlyWhenPasswordMatchesAndAccountDisabled()
    {
        var repository = new InMemoryUserRepository();
        var hasher = new IdentityPasswordHasherService();
        var disabledUser = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Disabled",
            Email = "disabled@example.com",
            Phone = "123456",
            Role = UserRoles.Operator,
            IsActive = false
        };
        disabledUser.PasswordHash = hasher.HashPassword(disabledUser, "CorrectPass123!");
        await repository.SeedAsync(disabledUser);

        var service = CreateService(repository, hasher);

        var wrongPassEx = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.LoginAsync(new LoginRequest { Email = "disabled@example.com", Password = "Wrong" }));
        Assert.Equal("INVALID_CREDENTIALS", wrongPassEx.Code);

        var disabledEx = await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.LoginAsync(new LoginRequest { Email = "disabled@example.com", Password = "CorrectPass123!" }));
        Assert.Equal("ACCOUNT_DISABLED", disabledEx.Code);
    }

    [Fact]
    public async Task GetCurrentUserAsync_ThrowsForbidden_WhenAccountWasDisabled()
    {
        var repository = new InMemoryUserRepository();
        var userId = ObjectId.GenerateNewId().ToString();
        await repository.SeedAsync(new User
        {
            Id = userId,
            Name = "Disabled",
            Email = "disabled@example.com",
            Phone = "123456",
            PasswordHash = "hash",
            Role = UserRoles.Client,
            IsActive = false
        });
        var service = CreateService(repository);

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() => service.GetCurrentUserAsync(userId));
        Assert.Equal("ACCOUNT_DISABLED", ex.Code);
    }
}
