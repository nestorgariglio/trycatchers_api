using TryCatchers.Application.Auth.DTOs;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Users;

namespace TryCatchers.Application.Auth.Services;

/// <summary>
/// Orchestrates public client registration, credential login, and authenticated profile lookup.
/// </summary>
public sealed class AuthService(
    IUserRepository userRepository,
    IPasswordHasherService passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator) : IAuthService
{
    private static readonly User DummyTimingUser = new() { Email = "timing-guard@trycatchers.local" };
    private static string? _dummyPasswordHash;

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedEmail = NormalizeEmail(request.Email);
        var existingUser = await userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (existingUser is not null)
        {
            throw new ConflictException("EMAIL_ALREADY_EXISTS", "A user with this email already exists.");
        }

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = normalizedEmail,
            Phone = request.Phone.Trim(),
            Role = UserRoles.Client,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        var createdUser = await userRepository.CreateAsync(user, cancellationToken);
        return BuildAuthResponse(createdUser);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedEmail = NormalizeEmail(request.Email);
        var user = await userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);

        if (user is null)
        {
            var dummyHash = LazyInitializer.EnsureInitialized(
                ref _dummyPasswordHash,
                () => passwordHasher.HashPassword(DummyTimingUser, "DummyTimingGuard!2026"));
            _ = passwordHasher.VerifyPassword(DummyTimingUser, dummyHash, request.Password);
            throw new UnauthorizedException("INVALID_CREDENTIALS", "Invalid email or password.");
        }

        if (!passwordHasher.VerifyPassword(user, user.PasswordHash, request.Password))
        {
            throw new UnauthorizedException("INVALID_CREDENTIALS", "Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("ACCOUNT_DISABLED", "User account is disabled.");
        }

        return BuildAuthResponse(user);
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedException("UNAUTHORIZED", "Authentication is required.");
        }

        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            throw new UnauthorizedException("UNAUTHORIZED", "Authentication is required.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("ACCOUNT_DISABLED", "User account is disabled.");
        }

        return new CurrentUserResponse(
            user.Id,
            user.Name,
            user.Email,
            user.Phone,
            user.Role,
            user.IsActive);
    }

    private AuthResponse BuildAuthResponse(User user)
    {
        var token = jwtTokenGenerator.GenerateToken(user);
        return new AuthResponse(
            token,
            new AuthUserDto(user.Id, user.Name, user.Email, user.Phone, user.Role));
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
