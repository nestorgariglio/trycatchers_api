using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TryCatchers.Api.Errors;
using TryCatchers.Application.Auth;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;

namespace TryCatchers.Api.Configuration;

/// <summary>
/// Configures JWT Bearer authentication (including active-account enforcement) and RBAC authorization policies.
/// </summary>
public static class AuthRegistration
{
    private const string DisabledAccountContextKey = "Auth.AccountDisabled";

    public static IServiceCollection AddApiAuth(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((jwtBearerOptions, jwtOptionsAccessor) =>
            {
                var jwtOptions = jwtOptionsAccessor.Value;

                jwtBearerOptions.MapInboundClaims = false;
                jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = "role"
                };

                jwtBearerOptions.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var userId = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                        if (string.IsNullOrWhiteSpace(userId))
                        {
                            context.Fail("Missing subject claim.");
                            return;
                        }

                        var userRepository = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                        var user = await userRepository.GetByIdAsync(userId, context.HttpContext.RequestAborted);

                        if (user is null)
                        {
                            context.Fail("User account no longer exists.");
                            return;
                        }

                        if (!user.IsActive)
                        {
                            context.HttpContext.Items[DisabledAccountContextKey] = true;
                            context.Fail("User account is disabled.");
                            return;
                        }

                        if (context.Principal?.Identity is ClaimsIdentity identity)
                        {
                            foreach (var claim in identity.FindAll("role").ToList())
                            {
                                identity.RemoveClaim(claim);
                            }

                            identity.AddClaim(new Claim("role", user.Role));
                        }
                    },
                    OnChallenge = async context =>
                    {
                        if (context.HttpContext.Items.ContainsKey(DisabledAccountContextKey))
                        {
                            context.HandleResponse();
                            await ApiErrorMapper.WriteAsync(
                                context.HttpContext,
                                StatusCodes.Status403Forbidden,
                                "ACCOUNT_DISABLED",
                                "User account is disabled.",
                                cancellationToken: context.HttpContext.RequestAborted);
                        }
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.AdminOnly, policy =>
                policy.RequireRole(UserRoles.Admin))
            .AddPolicy(AuthorizationPolicies.StaffOnly, policy =>
                policy.RequireRole(UserRoles.Admin, UserRoles.Operator))
            .AddPolicy(AuthorizationPolicies.ClientOnly, policy =>
                policy.RequireRole(UserRoles.Client));

        return services;
    }
}
