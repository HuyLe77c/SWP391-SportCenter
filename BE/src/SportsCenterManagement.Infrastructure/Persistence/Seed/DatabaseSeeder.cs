using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using DomainRoles = SportsCenterManagement.Domain.Authorization.BusinessRoles;

namespace SportsCenterManagement.Infrastructure.Persistence.Seed;

public sealed partial class DatabaseSeeder(
    SportsCenterDbContext db,
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<SeedOptions> options,
    ILogger<DatabaseSeeder> logger)
{
    public static readonly string[] BusinessRoles = DomainRoles.All;

    private const string InitialAdminRole = DomainRoles.CenterManager;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            LogSeedDisabled(logger);
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.AdminEmail) || string.IsNullOrWhiteSpace(settings.AdminPassword))
        {
            throw new InvalidOperationException(
                "Seed:AdminEmail and Seed:AdminPassword must be configured when Seed:Enabled is true.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        foreach (var role in BusinessRoles)
        {
            if (await roleManager.RoleExistsAsync(role))
            {
                continue;
            }

            var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create role '{role}': {Describe(roleResult)}");
            }

            LogRoleSeeded(logger, role);
        }

        var email = settings.AdminEmail.Trim();
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            await EnsureRoleAsync(existing, email);
            await EnsureEmployeeAsync(existing, email, cancellationToken);
            LogExistingAccountSkipped(logger, email);
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            AccountStatus = "Active",
        };

        var createResult = await userManager.CreateAsync(admin, settings.AdminPassword);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not create the initial CenterManager account '{email}': {Describe(createResult)}");
        }

        await EnsureRoleAsync(admin, email);
        await EnsureEmployeeAsync(admin, email, cancellationToken);
        LogAdminSeeded(logger, email);
    }

    private async Task EnsureEmployeeAsync(ApplicationUser user, string email, CancellationToken cancellationToken)
    {
        if (await db.Employees.AnyAsync(employee => employee.UserId == user.Id, cancellationToken))
        {
            return;
        }

        var employeeNumber = await db.Employees.AnyAsync(employee => employee.EmployeeNumber == "EMP-ADMIN", cancellationToken)
            ? $"EMP-{RandomNumberGenerator.GetHexString(6).ToUpperInvariant()}"
            : "EMP-ADMIN";

        var phone = string.IsNullOrWhiteSpace(user.PhoneNumber)
            ? "0900000000"
            : user.PhoneNumber.Trim();
        if (phone.Length > 20)
        {
            phone = phone[..20];
        }

        var now = DateTime.UtcNow;
        db.Employees.Add(new Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = employeeNumber,
            UserId = user.Id,
            FullName = "Center Manager",
            PhoneNumber = phone,
            Email = email,
            Position = "Center Manager",
            HireDate = DateOnly.FromDateTime(now),
            Status = "Active",
            IsPublic = false,
            CreatedAt = now,
            CreatedBy = user.Id,
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureRoleAsync(ApplicationUser user, string email)
    {
        if (await userManager.IsInRoleAsync(user, InitialAdminRole))
        {
            return;
        }

        var roleResult = await userManager.AddToRoleAsync(user, InitialAdminRole);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not assign role '{InitialAdminRole}' to '{email}': {Describe(roleResult)}");
        }

        LogRoleAssigned(logger, InitialAdminRole, email);
    }

    private static string Describe(IdentityResult result)
        => string.Join("; ", result.Errors.Select(error => error.Code));

    [LoggerMessage(Level = LogLevel.Debug, Message = "Seed is disabled; skipping role and administrator seeding.")]
    private static partial void LogSeedDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded role {Role}.")]
    private static partial void LogRoleSeeded(ILogger logger, string role);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Seed skipped: account {Email} already exists; password and profile were left unchanged.")]
    private static partial void LogExistingAccountSkipped(ILogger logger, string email);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded the initial CenterManager account {Email}.")]
    private static partial void LogAdminSeeded(ILogger logger, string email);

    [LoggerMessage(Level = LogLevel.Information, Message = "Assigned role {Role} to {Email}.")]
    private static partial void LogRoleAssigned(ILogger logger, string role, string email);
}
