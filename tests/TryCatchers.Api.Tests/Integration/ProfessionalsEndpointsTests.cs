using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using TryCatchers.Api.Tests.Auth;
using TryCatchers.Api.Tests.Professionals;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Domain.Professionals;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;

namespace TryCatchers.Api.Tests.Integration;

public class ProfessionalsEndpointsTests
{
    private const string TestJwtSecret = "test-super-secret-jwt-key-at-least-32-chars!";

    private static WebApplicationFactory<Program> CreateFactory(
        InMemoryUserRepository userRepository,
        InMemoryProfessionalRepository professionalRepository)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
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
                services.AddSingleton<IUserRepository>(userRepository);

                services.RemoveAll<IProfessionalRepository>();
                services.AddSingleton<IProfessionalRepository>(professionalRepository);
            });
        });
    }

    private static async Task<string> SeedAndLoginAsync(
        HttpClient client,
        InMemoryUserRepository userRepository,
        string email,
        string role)
    {
        var hasher = new IdentityPasswordHasherService();
        var user = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = role + " User",
            Email = email,
            Phone = "3794000000",
            Role = role,
            IsActive = true
        };
        user.PasswordHash = hasher.HashPassword(user, "Password123!");
        await userRepository.SeedAsync(user);

        var loginRes = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var json = await loginRes.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task GetProfessionals_PublicReturnsActiveOnly_AndIncludeInactiveRequiresAdmin()
    {
        var userRepo = new InMemoryUserRepository();
        var proRepo = new InMemoryProfessionalRepository();
        await proRepo.SeedAsync(new Professional
        {
            Name = "Valentina Rios",
            Specialty = "Cosmetologa",
            Phone = "3794111111",
            IsActive = true
        });
        await proRepo.SeedAsync(new Professional
        {
            Name = "Camila Inactiva",
            Specialty = "Estilista",
            Phone = "3794222222",
            IsActive = false
        });

        await using var factory = CreateFactory(userRepo, proRepo);
        var client = factory.CreateClient();

        var publicRes = await client.GetAsync("/api/professionals");
        Assert.Equal(HttpStatusCode.OK, publicRes.StatusCode);
        var publicList = await publicRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, publicList.GetArrayLength());
        var item = publicList[0];
        Assert.Equal("Valentina Rios", item.GetProperty("name").GetString());
        Assert.Equal("Cosmetologa", item.GetProperty("specialty").GetString());
        Assert.Equal("3794111111", item.GetProperty("phone").GetString());
        Assert.True(item.GetProperty("isActive").GetBoolean());

        var anonInactiveRes = await client.GetAsync("/api/professionals?includeInactive=true");
        Assert.Equal(HttpStatusCode.Unauthorized, anonInactiveRes.StatusCode);
        var anonErr = await anonInactiveRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("UNAUTHORIZED", anonErr.GetProperty("code").GetString());

        var clientToken = await SeedAndLoginAsync(client, userRepo, "client@example.com", UserRoles.Client);
        var opToken = await SeedAndLoginAsync(client, userRepo, "operator@example.com", UserRoles.Operator);
        var adminToken = await SeedAndLoginAsync(client, userRepo, "admin@example.com", UserRoles.Admin);

        using var clientReq = new HttpRequestMessage(HttpMethod.Get, "/api/professionals?includeInactive=true");
        clientReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clientToken);
        var clientInactiveRes = await client.SendAsync(clientReq);
        Assert.Equal(HttpStatusCode.Forbidden, clientInactiveRes.StatusCode);

        using var opReq = new HttpRequestMessage(HttpMethod.Get, "/api/professionals?includeInactive=true");
        opReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opToken);
        var opInactiveRes = await client.SendAsync(opReq);
        Assert.Equal(HttpStatusCode.Forbidden, opInactiveRes.StatusCode);

        using var opActiveReq = new HttpRequestMessage(HttpMethod.Get, "/api/professionals?includeInactive=false");
        opActiveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opToken);
        var opActiveRes = await client.SendAsync(opActiveReq);
        Assert.Equal(HttpStatusCode.OK, opActiveRes.StatusCode);
        var opActiveList = await opActiveRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, opActiveList.GetArrayLength());

        using var adminDefaultReq = new HttpRequestMessage(HttpMethod.Get, "/api/professionals");
        adminDefaultReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminDefaultRes = await client.SendAsync(adminDefaultReq);
        Assert.Equal(HttpStatusCode.OK, adminDefaultRes.StatusCode);
        Assert.Equal(1, (await adminDefaultRes.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());

        using var adminInactiveReq = new HttpRequestMessage(HttpMethod.Get, "/api/professionals?includeInactive=true");
        adminInactiveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminInactiveRes = await client.SendAsync(adminInactiveReq);
        Assert.Equal(HttpStatusCode.OK, adminInactiveRes.StatusCode);
        var allList = await adminInactiveRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, allList.GetArrayLength());
    }

    [Fact]
    public async Task CreateUpdateAndToggleStatus_EnforcesAdminRbac_Validation_AndLogicalDelete()
    {
        var userRepo = new InMemoryUserRepository();
        var proRepo = new InMemoryProfessionalRepository();
        await using var factory = CreateFactory(userRepo, proRepo);
        var client = factory.CreateClient();

        var clientToken = await SeedAndLoginAsync(client, userRepo, "client@example.com", UserRoles.Client);
        var opToken = await SeedAndLoginAsync(client, userRepo, "operator@example.com", UserRoles.Operator);
        var adminToken = await SeedAndLoginAsync(client, userRepo, "admin@example.com", UserRoles.Admin);

        var anonCreate = await client.PostAsJsonAsync("/api/professionals", new
        {
            name = "Lucas Mendez",
            specialty = "Barbero",
            phone = "3794112233"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, anonCreate.StatusCode);

        foreach (var nonAdminToken in new[] { clientToken, opToken })
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/professionals");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", nonAdminToken);
            req.Content = JsonContent.Create(new
            {
                name = "Lucas Mendez",
                specialty = "Barbero",
                phone = "3794112233"
            });
            var forbiddenRes = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Forbidden, forbiddenRes.StatusCode);
        }

        using var badCreateReq = new HttpRequestMessage(HttpMethod.Post, "/api/professionals");
        badCreateReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        badCreateReq.Content = JsonContent.Create(new
        {
            name = " A ",
            specialty = "  ",
            phone = " 123 "
        });
        var badCreateRes = await client.SendAsync(badCreateReq);
        Assert.Equal(HttpStatusCode.BadRequest, badCreateRes.StatusCode);
        var badCreateJson = await badCreateRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_ERROR", badCreateJson.GetProperty("code").GetString());

        using var createReq = new HttpRequestMessage(HttpMethod.Post, "/api/professionals");
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        createReq.Content = new StringContent("""
            {
              "id": "507f1f77bcf86cd799439011",
              "name": "  Lucas Mendez  ",
              "specialty": " Barbero Master ",
              "phone": " +54 379 4521889 ",
              "isActive": false
            }
            """, Encoding.UTF8, "application/json");
        var createRes = await client.SendAsync(createReq);
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<JsonElement>();
        var proId = created.GetProperty("id").GetString()!;
        Assert.NotEqual("507f1f77bcf86cd799439011", proId);
        Assert.Equal("Lucas Mendez", created.GetProperty("name").GetString());
        Assert.Equal("Barbero Master", created.GetProperty("specialty").GetString());
        Assert.Equal("+54 379 4521889", created.GetProperty("phone").GetString());
        Assert.True(created.GetProperty("isActive").GetBoolean());

        using var opPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{proId}/status");
        opPatchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opToken);
        opPatchReq.Content = JsonContent.Create(new { isActive = false });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(opPatchReq)).StatusCode);

        using var emptyPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{proId}/status");
        emptyPatchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        emptyPatchReq.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        var emptyPatchRes = await client.SendAsync(emptyPatchReq);
        Assert.Equal(HttpStatusCode.BadRequest, emptyPatchRes.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await emptyPatchRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var deactivateReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{proId}/status");
        deactivateReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        deactivateReq.Content = JsonContent.Create(new { isActive = false });
        var deactivateRes = await client.SendAsync(deactivateReq);
        Assert.Equal(HttpStatusCode.OK, deactivateRes.StatusCode);
        var deactivateJson = await deactivateRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(proId, deactivateJson.GetProperty("id").GetString());
        Assert.False(deactivateJson.GetProperty("isActive").GetBoolean());

        var publicAfterDeactivate = await client.GetFromJsonAsync<JsonElement>("/api/professionals");
        Assert.Equal(0, publicAfterDeactivate.GetArrayLength());

        using var opPutReq = new HttpRequestMessage(HttpMethod.Put, $"/api/professionals/{proId}");
        opPutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opToken);
        opPutReq.Content = JsonContent.Create(new
        {
            name = "Blocked Update",
            specialty = "Barbero",
            phone = "3794999999"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(opPutReq)).StatusCode);

        using var anonPutReq = new HttpRequestMessage(HttpMethod.Put, $"/api/professionals/{proId}");
        anonPutReq.Content = JsonContent.Create(new
        {
            name = "Blocked Update",
            specialty = "Barbero",
            phone = "3794999999"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(anonPutReq)).StatusCode);

        using var clientPutReq = new HttpRequestMessage(HttpMethod.Put, $"/api/professionals/{proId}");
        clientPutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clientToken);
        clientPutReq.Content = JsonContent.Create(new
        {
            name = "Blocked Update",
            specialty = "Barbero",
            phone = "3794999999"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(clientPutReq)).StatusCode);

        using var badPutReq = new HttpRequestMessage(HttpMethod.Put, $"/api/professionals/{proId}");
        badPutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        badPutReq.Content = JsonContent.Create(new
        {
            name = " A ",
            specialty = "   ",
            phone = " 123 "
        });
        var badPutRes = await client.SendAsync(badPutReq);
        Assert.Equal(HttpStatusCode.BadRequest, badPutRes.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await badPutRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var putReq = new HttpRequestMessage(HttpMethod.Put, $"/api/professionals/{proId}");
        putReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        putReq.Content = new StringContent("""
            {
              "name": "  Lucas D. Mendez ",
              "specialty": " Estilista & Barbero ",
              "phone": " 3794998877 ",
              "isActive": true
            }
            """, Encoding.UTF8, "application/json");
        var putRes = await client.SendAsync(putReq);
        Assert.Equal(HttpStatusCode.OK, putRes.StatusCode);
        var updated = await putRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Lucas D. Mendez", updated.GetProperty("name").GetString());
        Assert.Equal("Estilista & Barbero", updated.GetProperty("specialty").GetString());
        Assert.Equal("3794998877", updated.GetProperty("phone").GetString());
        Assert.False(updated.GetProperty("isActive").GetBoolean());

        using var anonPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{proId}/status");
        anonPatchReq.Content = JsonContent.Create(new { isActive = true });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(anonPatchReq)).StatusCode);

        using var clientPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{proId}/status");
        clientPatchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clientToken);
        clientPatchReq.Content = JsonContent.Create(new { isActive = true });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(clientPatchReq)).StatusCode);

        using var nullPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{proId}/status");
        nullPatchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        nullPatchReq.Content = new StringContent("""{"isActive": null}""", Encoding.UTF8, "application/json");
        var nullPatchRes = await client.SendAsync(nullPatchReq);
        Assert.Equal(HttpStatusCode.BadRequest, nullPatchRes.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await nullPatchRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var reactivateReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{proId}/status");
        reactivateReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        reactivateReq.Content = JsonContent.Create(new { isActive = true });
        var reactivateRes = await client.SendAsync(reactivateReq);
        Assert.Equal(HttpStatusCode.OK, reactivateRes.StatusCode);
        var reactivateJson = await reactivateRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, reactivateJson.EnumerateObject().Count());
        Assert.True(reactivateJson.GetProperty("isActive").GetBoolean());

        var publicAfterReactivate = await client.GetFromJsonAsync<JsonElement>("/api/professionals");
        Assert.Equal(1, publicAfterReactivate.GetArrayLength());

        var badQueryRes = await client.GetAsync("/api/professionals?includeInactive=notabool");
        Assert.Equal(HttpStatusCode.BadRequest, badQueryRes.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await badQueryRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var deleteReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/professionals/{proId}");
        deleteReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var deleteRes = await client.SendAsync(deleteReq);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, deleteRes.StatusCode);
        Assert.Equal("METHOD_NOT_ALLOWED", (await deleteRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task PutAndPatch_Return404OnInvalidOrUnknownId_AndBlockDeactivatedAdmin()
    {
        var userRepo = new InMemoryUserRepository();
        var proRepo = new InMemoryProfessionalRepository();
        await using var factory = CreateFactory(userRepo, proRepo);
        var client = factory.CreateClient();

        var adminToken = await SeedAndLoginAsync(client, userRepo, "admin@example.com", UserRoles.Admin);

        foreach (var badId in new[] { "not-an-object-id", ObjectId.GenerateNewId().ToString() })
        {
            using var putReq = new HttpRequestMessage(HttpMethod.Put, $"/api/professionals/{badId}");
            putReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            putReq.Content = JsonContent.Create(new
            {
                name = "Valid Name",
                specialty = "Valid Specialty",
                phone = "3794000000"
            });
            var putRes = await client.SendAsync(putReq);
            Assert.Equal(HttpStatusCode.NotFound, putRes.StatusCode);
            Assert.Equal("PROFESSIONAL_NOT_FOUND", (await putRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

            using var patchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{badId}/status");
            patchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            patchReq.Content = JsonContent.Create(new { isActive = false });
            var patchRes = await client.SendAsync(patchReq);
            Assert.Equal(HttpStatusCode.NotFound, patchRes.StatusCode);
            Assert.Equal("PROFESSIONAL_NOT_FOUND", (await patchRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }

        await userRepo.SetActiveAsync("admin@example.com", false);

        using var disabledPostReq = new HttpRequestMessage(HttpMethod.Post, "/api/professionals");
        disabledPostReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        disabledPostReq.Content = JsonContent.Create(new
        {
            name = "Valid Name",
            specialty = "Valid Specialty",
            phone = "3794000000"
        });
        var disabledPostRes = await client.SendAsync(disabledPostReq);
        Assert.Equal(HttpStatusCode.Forbidden, disabledPostRes.StatusCode);
        Assert.Equal("ACCOUNT_DISABLED", (await disabledPostRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var disabledPutReq = new HttpRequestMessage(HttpMethod.Put, $"/api/professionals/{ObjectId.GenerateNewId()}");
        disabledPutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        disabledPutReq.Content = JsonContent.Create(new
        {
            name = "Valid Name",
            specialty = "Valid Specialty",
            phone = "3794000000"
        });
        var disabledPutRes = await client.SendAsync(disabledPutReq);
        Assert.Equal(HttpStatusCode.Forbidden, disabledPutRes.StatusCode);
        Assert.Equal("ACCOUNT_DISABLED", (await disabledPutRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var disabledPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/professionals/{ObjectId.GenerateNewId()}/status");
        disabledPatchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        disabledPatchReq.Content = JsonContent.Create(new { isActive = false });
        var disabledPatchRes = await client.SendAsync(disabledPatchReq);
        Assert.Equal(HttpStatusCode.Forbidden, disabledPatchRes.StatusCode);
        Assert.Equal("ACCOUNT_DISABLED", (await disabledPatchRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var disabledInactiveReq = new HttpRequestMessage(HttpMethod.Get, "/api/professionals?includeInactive=true");
        disabledInactiveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var disabledInactiveRes = await client.SendAsync(disabledInactiveReq);
        Assert.Equal(HttpStatusCode.Unauthorized, disabledInactiveRes.StatusCode);
    }

    [Fact]
    public async Task OpenApiDocument_ExposesProfessionalsEndpoints()
    {
        var userRepo = new InMemoryUserRepository();
        var proRepo = new InMemoryProfessionalRepository();
        await using var factory = CreateFactory(userRepo, proRepo);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var spec = await response.Content.ReadFromJsonAsync<JsonElement>();
        var paths = spec.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/professionals", out _));
        Assert.True(paths.TryGetProperty("/api/professionals/{id}", out _));
        Assert.True(paths.TryGetProperty("/api/professionals/{id}/status", out _));
    }
}
