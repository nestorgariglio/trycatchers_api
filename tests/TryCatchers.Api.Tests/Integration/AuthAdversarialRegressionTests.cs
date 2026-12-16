using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Bson;
using TryCatchers.Api.Tests.Auth;
using TryCatchers.Application.Auth;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;
using JwtRegisteredClaimNames = System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames;

namespace TryCatchers.Api.Tests.Integration;

[ApiController]
[Route("_test/rbac")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class TestRbacController : ControllerBase
{
    [HttpGet("any-auth")]
    [Authorize]
    public IActionResult AnyAuth() => Ok(new { ok = true, role = User.FindFirstValue("role") });

    [HttpGet("admin-only")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public IActionResult AdminOnly() => Ok(new { ok = true });

    [HttpGet("staff-only")]
    [Authorize(Policy = AuthorizationPolicies.StaffOnly)]
    public IActionResult StaffOnly() => Ok(new { ok = true });

    [HttpGet("client-only")]
    [Authorize(Policy = AuthorizationPolicies.ClientOnly)]
    public IActionResult ClientOnly() => Ok(new { ok = true });
}

public class AuthAdversarialRegressionTests
{
    private const string TestJwtSecret = "test-super-secret-jwt-key-at-least-32-chars!";
    private const string WrongJwtSecret = "wrong-super-secret-jwt-key-at-least-32-chars";

    private static WebApplicationFactory<Program> CreateFactory(
        InMemoryUserRepository repository,
        bool includeTestRbacController = false)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["MONGODB_URI"] = "mongodb://localhost:27017",
                    ["MONGODB_DATABASE"] = "trycatchers_test",
                    ["JWT_SECRET"] = TestJwtSecret,
                    ["JWT_EXPIRATION_MINUTES"] = "60",
                    ["CORS_ALLOWED_ORIGINS"] = "http://localhost:3000"
                });
            });
            builder.ConfigureServices(services =>
            {
                var infraHostedServices = services
                    .Where(d => d.ServiceType == typeof(IHostedService) &&
                                d.ImplementationType?.Assembly == typeof(JwtOptions).Assembly)
                    .ToList();
                foreach (var descriptor in infraHostedServices)
                {
                    services.Remove(descriptor);
                }

                services.RemoveAll<IUserRepository>();
                services.AddSingleton<IUserRepository>(repository);

                if (includeTestRbacController)
                {
                    services.AddControllers().AddApplicationPart(typeof(TestRbacController).Assembly);
                }
            });
        });
    }

    private static async Task<JsonElement> AssertStandardErrorEnvelope(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var raw = await response.Content.ReadAsStringAsync();
        var json = JsonSerializer.Deserialize<JsonElement>(raw);

        Assert.Equal(expectedCode, json.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("message").GetString()));
        Assert.Equal(JsonValueKind.Object, json.GetProperty("details").ValueKind);

        return json;
    }

    [Fact]
    public async Task UnsupportedMediaTypeAndMethodNotAllowed_ReturnStandardErrorEnvelope()
    {
        await using var factory = CreateFactory(new InMemoryUserRepository());
        var client = factory.CreateClient();

        using var textRes = await client.PostAsync(
            "/api/auth/login",
            new StringContent("{\"email\":\"a@b.com\",\"password\":\"Password123!\"}", Encoding.UTF8, "text/plain"));
        await AssertStandardErrorEnvelope(textRes, HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE");

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["email"] = "a@b.com",
            ["password"] = "Password123!"
        });
        using var formRes = await client.PostAsync("/api/auth/login", form);
        await AssertStandardErrorEnvelope(formRes, HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE");

        using var emptyNoTypeRes = await client.PostAsync("/api/auth/register", new StringContent(""));
        await AssertStandardErrorEnvelope(emptyNoTypeRes, HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE");

        using var methodMeRes = await client.PostAsync("/api/auth/me", new StringContent("{}", Encoding.UTF8, "application/json"));
        await AssertStandardErrorEnvelope(methodMeRes, HttpStatusCode.MethodNotAllowed, "METHOD_NOT_ALLOWED");

        using var methodLoginRes = await client.GetAsync("/api/auth/login");
        await AssertStandardErrorEnvelope(methodLoginRes, HttpStatusCode.MethodNotAllowed, "METHOD_NOT_ALLOWED");
    }

    [Fact]
    public async Task MalformedInputsAndTrimmedShortFields_Return400ValidationError()
    {
        await using var factory = CreateFactory(new InMemoryUserRepository());
        var client = factory.CreateClient();

        using var badJsonRes = await client.PostAsync("/api/auth/register", new StringContent("{bad", Encoding.UTF8, "application/json"));
        await AssertStandardErrorEnvelope(badJsonRes, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        using var emptyObjRes = await client.PostAsync("/api/auth/login", new StringContent("{}", Encoding.UTF8, "application/json"));
        await AssertStandardErrorEnvelope(emptyObjRes, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        using var nullBodyRes = await client.PostAsync("/api/auth/login", new StringContent("null", Encoding.UTF8, "application/json"));
        await AssertStandardErrorEnvelope(nullBodyRes, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        using var paddedShortRes = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = " a ",
            email = "trimmed@example.com",
            phone = "  12  ",
            password = "Password123!"
        });
        var paddedJson = await AssertStandardErrorEnvelope(paddedShortRes, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        var errors = paddedJson.GetProperty("details").GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("phone", out _));
    }

    [Fact]
    public async Task RegisterAndLogin_NormalizeEmailWhitespaceAndCasing()
    {
        await using var factory = CreateFactory(new InMemoryUserRepository());
        var client = factory.CreateClient();

        var regRes = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "User One",
            email = "User.One@Example.COM",
            phone = "3794000001",
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);

        var dupSpaceRes = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "User Two",
            email = "  USER.ONE@example.com  ",
            phone = "3794000002",
            password = "Password123!"
        });
        await AssertStandardErrorEnvelope(dupSpaceRes, HttpStatusCode.Conflict, "EMAIL_ALREADY_EXISTS");

        var loginSpaceRes = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "  user.one@EXAMPLE.com  ",
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginSpaceRes.StatusCode);
    }

    [Fact]
    public async Task InvalidExpiredTamperedAndMissingSubTokens_Return401StandardEnvelope()
    {
        var repo = new InMemoryUserRepository();
        var userId = ObjectId.GenerateNewId().ToString();
        await repo.SeedAsync(new User
        {
            Id = userId,
            Name = "User",
            Email = "user@example.com",
            Phone = "3794111111",
            PasswordHash = "hash",
            Role = UserRoles.Client,
            IsActive = true
        });

        await using var factory = CreateFactory(repo);
        var client = factory.CreateClient();

        string SignJwt(
            string secret,
            DateTime notBefore,
            DateTime expires,
            string issuer = JwtOptions.DefaultIssuer,
            string audience = JwtOptions.DefaultAudience,
            bool includeSub = true)
        {
            var claims = new Dictionary<string, object> { ["role"] = UserRoles.Client };
            if (includeSub)
            {
                claims[JwtRegisteredClaimNames.Sub] = userId;
            }

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                NotBefore = notBefore,
                Expires = expires,
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                    SecurityAlgorithms.HmacSha256),
                Claims = claims
            };
            return new JsonWebTokenHandler().CreateToken(descriptor);
        }

        var now = DateTime.UtcNow;
        var validToken = SignJwt(TestJwtSecret, now.AddMinutes(-1), now.AddMinutes(10));
        var parts = validToken.Split('.');
        var tamperedSig = $"{parts[0]}.{parts[1]}.{(parts[2][0] == 'A' ? 'B' : 'A')}{parts[2][1..]}";
        var tamperedPayload =
            $"{parts[0]}.{Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"sub\":\"000000000000000000000000\",\"role\":\"Admin\"}")).TrimEnd('=')}.{parts[2]}";

        var badHeaders = new[]
        {
            new AuthenticationHeaderValue("Bearer", SignJwt(TestJwtSecret, now.AddMinutes(-10), now.AddSeconds(-1))),
            new AuthenticationHeaderValue("Bearer", tamperedSig),
            new AuthenticationHeaderValue("Bearer", tamperedPayload),
            new AuthenticationHeaderValue("Bearer", SignJwt(WrongJwtSecret, now.AddMinutes(-1), now.AddMinutes(10))),
            new AuthenticationHeaderValue("Bearer", SignJwt(TestJwtSecret, now.AddMinutes(-1), now.AddMinutes(10), issuer: "WrongIssuer")),
            new AuthenticationHeaderValue("Bearer", SignJwt(TestJwtSecret, now.AddMinutes(-1), now.AddMinutes(10), audience: "WrongAudience")),
            new AuthenticationHeaderValue("Bearer", SignJwt(TestJwtSecret, now.AddMinutes(-1), now.AddMinutes(10), includeSub: false)),
            new AuthenticationHeaderValue("Bearer", "not.a.jwt"),
            new AuthenticationHeaderValue("Bearer"),
            new AuthenticationHeaderValue("Basic", "dXNlcjpwYXNz")
        };

        foreach (var header in badHeaders)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
            req.Headers.Authorization = header;
            using var res = await client.SendAsync(req);
            await AssertStandardErrorEnvelope(res, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        }
    }

    [Fact]
    public async Task RbacRoleChangesDeactivationAndDeletion_ApplyImmediatelyToExistingJwt()
    {
        var repo = new InMemoryUserRepository();
        await using var factory = CreateFactory(repo, includeTestRbacController: true);
        var client = factory.CreateClient();

        var regRes = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Role Switch",
            email = "roleswitch@example.com",
            phone = "3794123456",
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var token = (await regRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        async Task<HttpResponseMessage> SendWithToken(string path)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, path);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await client.SendAsync(req);
        }

        Assert.Equal(HttpStatusCode.OK, (await SendWithToken("/_test/rbac/client-only")).StatusCode);
        await AssertStandardErrorEnvelope(await SendWithToken("/_test/rbac/staff-only"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await AssertStandardErrorEnvelope(await SendWithToken("/_test/rbac/admin-only"), HttpStatusCode.Forbidden, "FORBIDDEN");

        await repo.UpdateRoleAsync("roleswitch@example.com", UserRoles.Operator);
        Assert.Equal(HttpStatusCode.OK, (await SendWithToken("/_test/rbac/staff-only")).StatusCode);
        await AssertStandardErrorEnvelope(await SendWithToken("/_test/rbac/client-only"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await AssertStandardErrorEnvelope(await SendWithToken("/_test/rbac/admin-only"), HttpStatusCode.Forbidden, "FORBIDDEN");

        await repo.UpdateRoleAsync("roleswitch@example.com", UserRoles.Admin);
        Assert.Equal(HttpStatusCode.OK, (await SendWithToken("/_test/rbac/admin-only")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendWithToken("/_test/rbac/staff-only")).StatusCode);

        await repo.SetActiveAsync("roleswitch@example.com", false);
        foreach (var path in new[] { "/api/auth/me", "/_test/rbac/any-auth", "/_test/rbac/admin-only" })
        {
            await AssertStandardErrorEnvelope(await SendWithToken(path), HttpStatusCode.Forbidden, "ACCOUNT_DISABLED");
        }

        await repo.DeleteAsync("roleswitch@example.com");
        await AssertStandardErrorEnvelope(await SendWithToken("/api/auth/me"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public void JwtOptionsValidation_RejectsWhitespaceSecretAndInvalidExpiration()
    {
        foreach (var (secret, exp) in new[]
        {
            (new string(' ', 32), "60"),
            (new string('a', 31), "60"),
            (TestJwtSecret, "0"),
            (TestJwtSecret, "-5"),
            (TestJwtSecret, "abc")
        })
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["MONGODB_URI"] = "mongodb://localhost:27017",
                        ["MONGODB_DATABASE"] = "trycatchers_test",
                        ["JWT_SECRET"] = secret,
                        ["JWT_EXPIRATION_MINUTES"] = exp
                    });
                });
            });

            Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
        }
    }
}
