using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public static class TestApiFactory
{
    public const string Password = "AccountPassword123!";

    private const string Issuer = "sports-center-api";
    private const string Audience = "sports-center-client";
    private const string SigningKey = "integration-test-signing-key-must-have-at-least-thirty-two-bytes";

    public static WebApplicationFactory<Program> Create()
    {
        var databaseName = Guid.NewGuid().ToString("N");

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder
                .UseEnvironment("Development")
                .UseSetting("Api:LegacyResponses", "true")
                .UseSetting("Seed:Enabled", "false")
                .UseSetting("SePay:Enabled", "false")
                .UseSetting("ConnectionStrings:SportsCenterManagement", "Server=.;Database=SportsCenterManagement;Integrated Security=True;TrustServerCertificate=True")
                .UseSetting("Jwt:Issuer", Issuer)
                .UseSetting("Jwt:Audience", Audience)
                .UseSetting("Jwt:SigningKey", SigningKey)
                .ConfigureServices(services =>
                {
                    services.RemoveAll<IDbContextOptionsConfiguration<SportsCenterDbContext>>();
                    services.RemoveAll<DbContextOptions<SportsCenterDbContext>>();
                    services.AddDbContext<SportsCenterDbContext>(options => options.UseInMemoryDatabase(databaseName));
                }));
    }

    public static async Task<ApplicationUser> CreateUserAsync(
        WebApplicationFactory<Program> factory,
        string email,
        string role)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            Assert.True((await roleManager.CreateAsync(new IdentityRole(role))).Succeeded);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, Password)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);
        return user;
    }

    public static async Task<Guid> CreateMemberAsync(
        WebApplicationFactory<Program> factory,
        string userId,
        string fullName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = $"MB-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = userId,
            FullName = fullName,
            PhoneNumber = "0901234567",
            Email = $"{Guid.NewGuid():N}@example.test",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return member.MemberId;
    }

    public static async Task<HttpClient> ClientForAsync(
        WebApplicationFactory<Program> factory,
        string email,
        string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = document.RootElement.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!);
        return client;
    }

    public static async Task<string> LoginRefreshTokenAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("refreshToken").GetString()!;
    }
}
