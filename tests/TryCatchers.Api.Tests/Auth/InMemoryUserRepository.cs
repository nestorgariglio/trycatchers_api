using System.Collections.Concurrent;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Api.Tests.Auth;

internal sealed class InMemoryUserRepository : IUserRepository
{
    private readonly ConcurrentDictionary<string, User> _usersById = new();

    public Task SeedAsync(User user)
    {
        _usersById[user.Id] = Clone(user);
        return Task.CompletedTask;
    }

    public Task SetActiveAsync(string email, bool isActive)
    {
        var target = _usersById.Values.FirstOrDefault(u => u.Email == email);
        if (target is not null)
        {
            target.IsActive = isActive;
        }

        return Task.CompletedTask;
    }

    public Task UpdateRoleAsync(string email, string role)
    {
        var target = _usersById.Values.FirstOrDefault(u => u.Email == email);
        if (target is not null)
        {
            target.Role = role;
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string email)
    {
        var target = _usersById.Values.FirstOrDefault(u => u.Email == email);
        if (target is not null)
        {
            _usersById.TryRemove(target.Id, out _);
        }

        return Task.CompletedTask;
    }

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var user = _usersById.Values.FirstOrDefault(u => u.Email == normalizedEmail);
        return Task.FromResult(user is null ? null : Clone(user));
    }

    public Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        _usersById.TryGetValue(id, out var user);
        return Task.FromResult(user is null ? null : Clone(user));
    }

    public Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        if (_usersById.Values.Any(u => u.Email == user.Email))
        {
            throw new ConflictException("EMAIL_ALREADY_EXISTS", "A user with this email already exists.");
        }

        var stored = Clone(user);
        stored.Id = string.IsNullOrWhiteSpace(user.Id) ? IdGenerator.NewId() : user.Id;
        _usersById[stored.Id] = stored;
        return Task.FromResult(Clone(stored));
    }

    private static User Clone(User user) => new()
    {
        Id = user.Id,
        Name = user.Name,
        Email = user.Email,
        Phone = user.Phone,
        PasswordHash = user.PasswordHash,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };
}
