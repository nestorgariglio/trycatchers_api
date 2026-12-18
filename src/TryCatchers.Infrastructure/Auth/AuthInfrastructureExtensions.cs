using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Infrastructure.Auth;

public static class AuthInfrastructureExtensions
{
    public static IServiceCollection AddAuthInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<JwtOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.Secret = config[JwtOptions.SecretKey] ?? string.Empty;

                var expirationRaw = config[JwtOptions.ExpirationMinutesKey];
                options.ExpirationMinutes = string.IsNullOrWhiteSpace(expirationRaw)
                    ? JwtOptions.DefaultExpirationMinutes
                    : int.TryParse(expirationRaw, out var parsedMinutes)
                        ? parsedMinutes
                        : 0;

                var issuer = config[JwtOptions.IssuerKey];
                if (!string.IsNullOrWhiteSpace(issuer))
                {
                    options.Issuer = issuer.Trim();
                }

                var audience = config[JwtOptions.AudienceKey];
                if (!string.IsNullOrWhiteSpace(audience))
                {
                    options.Audience = audience.Trim();
                }
            })
            .ValidateDataAnnotations()
            .Validate(
                options => options.HasMinimumKeyEntropy(),
                "Invalid configuration: JWT_SECRET must be at least 32 bytes.")
            .ValidateOnStart();

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = string.Empty;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddSingleton<IPasswordHasherService, IdentityPasswordHasherService>();
        services.AddScoped<IUserRepository, EfUserRepository>();

        return services;
    }
}
