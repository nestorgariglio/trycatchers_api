using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Api.Configuration;
using TryCatchers.Api.Controllers;
using TryCatchers.Application.Auth;
using TryCatchers.Domain.Users;
using Xunit;

namespace TryCatchers.Api.Tests.BusinessSettings;

public class BusinessSettingsAuthorizationTests
{
    [Fact]
    public void Update_RequiresAdminPolicy()
    {
        var method = typeof(BusinessSettingsController)
            .GetMethod(nameof(BusinessSettingsController.Update));

        Assert.NotNull(method);

        var authorizeAttribute = method!.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorizeAttribute);
        Assert.Equal(AuthorizationPolicies.AdminOnly, authorizeAttribute!.Policy);
    }

    [Fact]
    public async Task AdminOnlyPolicy_AllowsAdmin()
    {
        var authorization = CreateAuthorizationService();
        var user = CreateUser(UserRoles.Admin);

        var result = await authorization.AuthorizeAsync(
            user,
            null,
            AuthorizationPolicies.AdminOnly);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(UserRoles.Operator)]
    [InlineData(UserRoles.Client)]
    public async Task AdminOnlyPolicy_RejectsNonAdmin(string role)
    {
        var authorization = CreateAuthorizationService();
        var user = CreateUser(role);

        var result = await authorization.AuthorizeAsync(
            user,
            null,
            AuthorizationPolicies.AdminOnly);

        Assert.False(result.Succeeded);
    }

    private static IAuthorizationService CreateAuthorizationService()
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddApiAuth();

        var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal CreateUser(string role)
    {
        var identity = new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Role, role) },
            "Test");

        return new ClaimsPrincipal(identity);
    }

    private sealed class ServiceProviderAuthorizationService(
        ServiceProvider provider) : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements)
        {
            return provider.GetRequiredService<IAuthorizationService>()
                .AuthorizeAsync(user, resource, requirements);
        }

        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            string policyName)
        {
            return provider.GetRequiredService<IAuthorizationService>()
                .AuthorizeAsync(user, resource, policyName);
        }
    }
}