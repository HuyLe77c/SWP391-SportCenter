using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Employees;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class EmployeeServiceTests
{
    private const string Password = "AccountPassword123!";
    private const string ManagerId = "manager-id";

    [Fact]
    public async Task CreateWithNewAccountAssignsRoleWritesAuditAndQueuesEmail()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        var service = provider.GetRequiredService<IEmployeeService>();

        var result = await service.CreateAsync(
            NewCoachRequest("coach@example.test", "0901234567"),
            ManagerId,
            "203.0.113.7");

        Assert.True(result.Succeeded);
        Assert.StartsWith("EMP-", result.Employee!.EmployeeNumber);
        Assert.True(result.Employee.IsCoach);
        Assert.Equal("Powerlifting", result.Employee.CoachProfile.Specialization);
        Assert.Single(sender.Messages);

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync("coach@example.test");
        Assert.NotNull(user);
        Assert.True(await userManager.IsInRoleAsync(user, "Coach"));

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var audit = await db.ChangeHistory.SingleAsync();
        Assert.Equal("CreateEmployee", audit.Action);
        Assert.Equal(result.Employee.EmployeeId, audit.RecordId);
    }

    [Fact]
    public async Task CreateDefaultsToReceptionistRole()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();

        var result = await service.CreateAsync(
            new CreateEmployeeRequest
            {
                FullName = "Le Van C",
                PhoneNumber = "0901234567",
                Email = "receptionist@example.test",
                Position = "Front desk",
            },
            ManagerId,
            null);

        Assert.True(result.Succeeded);
        Assert.False(result.Employee!.IsCoach);
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync("receptionist@example.test");
        Assert.True(await userManager.IsInRoleAsync(user!, "Receptionist"));
    }

    [Fact]
    public async Task CreateRejectsEmailOwnedByAnotherAccount()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var user = await CreateUserAsync(provider, "taken@example.test");
        Assert.NotNull(user);
        var service = provider.GetRequiredService<IEmployeeService>();

        var result = await service.CreateAsync(
            new CreateEmployeeRequest
            {
                FullName = "Pham Van D",
                PhoneNumber = "0901234567",
                Email = "taken@example.test",
                Position = "Trainer",
            },
            ManagerId,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(EmployeeErrorCodes.AlreadyExists, result.ErrorCode);
    }

    [Fact]
    public async Task CreateRejectsDuplicatePhoneNumber()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        await service.CreateAsync(
            new CreateEmployeeRequest
            {
                FullName = "First",
                PhoneNumber = "0901234567",
                Email = "first@example.test",
                Position = "Trainer",
            },
            ManagerId,
            null);

        var result = await service.CreateAsync(
            new CreateEmployeeRequest
            {
                FullName = "Second",
                PhoneNumber = "090 123 4567",
                Email = "second@example.test",
                Position = "Trainer",
            },
            ManagerId,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(EmployeeErrorCodes.AlreadyExists, result.ErrorCode);
    }

    [Fact]
    public async Task CreateLinksAnExistingAccountWithoutCreatingAnother()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        var user = await CreateUserAsync(provider, "existing@example.test");
        var service = provider.GetRequiredService<IEmployeeService>();

        var result = await service.CreateAsync(
            new CreateEmployeeRequest
            {
                FullName = "Existing Account",
                PhoneNumber = "0901234567",
                Email = "existing@example.test",
                Position = "Trainer",
                UserId = user!.Id,
            },
            ManagerId,
            null);

        Assert.True(result.Succeeded);
        Assert.Equal(user!.Id, result.Employee!.UserId);
        Assert.Empty(sender.Messages);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(await db.Users.ToListAsync());
    }

    [Fact]
    public async Task CreateRejectsCoachProfileForNonCoach()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();

        var result = await service.CreateAsync(
            new CreateEmployeeRequest
            {
                FullName = "Not Coach",
                PhoneNumber = "0901234567",
                Email = "not-coach@example.test",
                Position = "Front desk",
                Role = "Receptionist",
                CoachProfile = new CoachProfileRequest { Specialization = "Strength" },
            },
            ManagerId,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(EmployeeErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task UpdateRefreshesCoachProfileAndAccountEmail()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var created = await service.CreateAsync(
            NewCoachRequest("coach-update@example.test", "0901234567"),
            ManagerId,
            null);

        var result = await service.UpdateAsync(
            created.Employee!.EmployeeId,
            new UpdateEmployeeRequest
            {
                Email = "coach.new@example.test",
                CoachProfile = new CoachProfileRequest
                {
                    Specialization = "Olympic lifting",
                    YearsOfExperience = 8,
                    IsPublic = true,
                },
            },
            ManagerId,
            null);

        Assert.True(result.Succeeded);
        Assert.Equal("coach.new@example.test", result.Employee!.Email);
        Assert.Equal("Olympic lifting", result.Employee.CoachProfile.Specialization);
        Assert.True(result.Employee.CoachProfile.IsPublic);

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync("coach.new@example.test");
        Assert.NotNull(user);
        Assert.Equal(created.Employee.UserId, user.Id);
    }

    [Fact]
    public async Task UpdateRejectsCoachProfileForReceptionist()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var created = await service.CreateAsync(
            new CreateEmployeeRequest
            {
                FullName = "Front Desk",
                PhoneNumber = "0901234567",
                Email = "front@example.test",
                Position = "Front desk",
            },
            ManagerId,
            null);

        var result = await service.UpdateAsync(
            created.Employee!.EmployeeId,
            new UpdateEmployeeRequest { CoachProfile = new CoachProfileRequest { IsPublic = true } },
            ManagerId,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(EmployeeErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task TerminateReportsFutureAssignmentsAndKeepsHistory()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var created = await service.CreateAsync(
            NewCoachRequest("coach-terminate@example.test", "0901234567"),
            ManagerId,
            null);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var session = new ClassSession
        {
            SessionId = Guid.NewGuid(),
            ClassId = Guid.NewGuid(),
            StartAt = DateTime.UtcNow.AddDays(2),
            EndAt = DateTime.UtcNow.AddDays(2).AddHours(1),
            Capacity = 10,
            Status = "Scheduled",
            CreatedAt = DateTime.UtcNow,
        };
        db.ClassSessions.Add(session);
        db.ClassCoaches.Add(new ClassCoach
        {
            ClassCoachId = Guid.NewGuid(),
            SessionId = session.SessionId,
            CoachId = created.Employee!.EmployeeId,
            AssignedAt = DateTime.UtcNow,
        });
        db.PTSessions.Add(new PTSession
        {
            PTSessionId = Guid.NewGuid(),
            PTNumber = "PT-1",
            MemberId = Guid.NewGuid(),
            CoachId = created.Employee.EmployeeId,
            MembershipId = Guid.NewGuid(),
            StartAt = DateTime.UtcNow.AddDays(1),
            EndAt = DateTime.UtcNow.AddDays(1).AddHours(1),
            Status = "Confirmed",
            BookedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var result = await service.TerminateAsync(
            created.Employee.EmployeeId,
            new TerminateEmployeeRequest { Status = "Terminated", Reason = "Resigned" },
            ManagerId,
            null);

        Assert.True(result.Succeeded);
        Assert.Equal("Terminated", result.Response!.Status);
        Assert.Single(result.Response.FutureClassSessions);
        Assert.Single(result.Response.FuturePtSessions);

        var stored = await db.Employees.AsNoTracking().SingleAsync();
        Assert.Equal("Terminated", stored.Status);
        Assert.Equal(1, await db.ClassSessions.CountAsync());
        Assert.Equal(1, await db.PTSessions.CountAsync());
    }

    [Fact]
    public async Task TerminateRejectsActiveStatus()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var created = await service.CreateAsync(
            NewCoachRequest("coach-active@example.test", "0901234567"),
            ManagerId,
            null);

        var result = await service.TerminateAsync(
            created.Employee!.EmployeeId,
            new TerminateEmployeeRequest { Status = "Active", Reason = "Invalid" },
            ManagerId,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(EmployeeErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task ActivateRestoresActiveStatus()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var created = await service.CreateAsync(
            NewCoachRequest("coach-activate@example.test", "0901234567"),
            ManagerId,
            null);
        await service.TerminateAsync(
            created.Employee!.EmployeeId,
            new TerminateEmployeeRequest { Reason = "Temporary leave" },
            ManagerId,
            null);

        var result = await service.ActivateAsync(created.Employee.EmployeeId, ManagerId, null);
        var fetched = await service.GetAsync(created.Employee.EmployeeId, ManagerId, true);

        Assert.True(result.Succeeded);
        Assert.Equal("Active", fetched.Employee!.Status);
    }

    [Fact]
    public async Task EmployeeCannotReadAnotherProfile()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var first = await service.CreateAsync(
            NewCoachRequest("first-coach@example.test", "0901234567"),
            ManagerId,
            null);
        var second = await service.CreateAsync(
            NewCoachRequest("second-coach@example.test", "0907654321"),
            ManagerId,
            null);

        var own = await service.GetAsync(first.Employee!.EmployeeId, first.Employee.UserId, false);
        var foreign = await service.GetAsync(second.Employee!.EmployeeId, first.Employee.UserId, false);

        Assert.True(own.Succeeded);
        Assert.Equal(EmployeeErrorCodes.Forbidden, foreign.ErrorCode);
    }

    [Fact]
    public async Task SearchPaginatesAndFiltersByStatus()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var first = await service.CreateAsync(
            NewCoachRequest("search-one@example.test", "0901111111"),
            ManagerId,
            null);
        await service.CreateAsync(NewCoachRequest("search-two@example.test", "0902222222"), ManagerId, null);
        await service.TerminateAsync(
            first.Employee!.EmployeeId,
            new TerminateEmployeeRequest { Status = "Terminated", Reason = "Resigned" },
            ManagerId,
            null);

        var page = await service.SearchAsync(new EmployeeQuery { Page = 1, PageSize = 1 });
        var terminated = await service.SearchAsync(new EmployeeQuery { Status = "terminated" });

        Assert.Equal(2, page.TotalCount);
        Assert.Single(page.Items);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(first.Employee.EmployeeId, Assert.Single(terminated.Items).EmployeeId);
        Assert.True(Assert.Single(terminated.Items).IsCoach);
    }

    [Fact]
    public async Task SuppliedPasswordSkipsSetupEmailAndUsesIdentityPasswordPolicy()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        var service = provider.GetRequiredService<IEmployeeService>();
        var result = await service.CreateAsync(new CreateEmployeeRequest
        {
            FullName = "Synthetic employee", PhoneNumber = "0902223333", Email = "password@example.test",
            Position = "Reception", Role = "Receptionist", Password = Password,
        }, ManagerId, null);
        Assert.True(result.Succeeded);
        Assert.Empty(sender.Messages);
        var manager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await manager.FindByIdAsync(result.Employee!.UserId))!;
        Assert.True(await manager.CheckPasswordAsync(user, Password));
        Assert.True(user.EmailConfirmed);
        Assert.Equal("Active", user.AccountStatus);
        Assert.Equal("0902223333", user.PhoneNumber);
    }

    [Fact]
    public async Task TerminateRevokesSessionsAndActivateRepairsAlreadyActiveProfile()
    {
        await using var provider = BuildProvider(new RecordingEmailSender());
        var service = provider.GetRequiredService<IEmployeeService>();
        var created = await service.CreateAsync(NewCoachRequest("status@example.test", "0902223333"), ManagerId, null);
        var employee = created.Employee!;
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var refresh = provider.GetRequiredService<RefreshTokenService>();
        await refresh.IssueAsync(employee.UserId);
        var terminated = await service.TerminateAsync(employee.EmployeeId,
            new TerminateEmployeeRequest { Status = "Terminated", Reason = "Synthetic termination" }, ManagerId, null);
        Assert.True(terminated.Succeeded);
        Assert.Equal("Locked", (await db.Users.SingleAsync()).AccountStatus);
        Assert.Empty(await db.UserTokens.ToListAsync());
        // Simulate a historical mismatch: profile is already active, login remains locked.
        (await db.Employees.SingleAsync()).Status = "Active";
        await db.SaveChangesAsync();
        var activated = await service.ActivateAsync(employee.EmployeeId, ManagerId, null);
        Assert.True(activated.Succeeded);
        var user = await db.Users.SingleAsync();
        Assert.Equal("Active", user.AccountStatus);
        Assert.Null(user.LockoutEnd);
        Assert.Equal(0, user.AccessFailedCount);
    }

    private static CreateEmployeeRequest NewCoachRequest(string email, string phoneNumber) => new()
    {
        FullName = "Coach Nguyen",
        PhoneNumber = phoneNumber,
        Email = email,
        Position = "Coach",
        Role = "Coach",
        HireDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30),
        CoachProfile = new CoachProfileRequest
        {
            Specialization = "Powerlifting",
            YearsOfExperience = 5,
            Biography = "Former national athlete.",
            IsPublic = true,
        },
    };

    private static async Task<ApplicationUser?> CreateUserAsync(ServiceProvider provider, string email)
    {
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        var result = await userManager.CreateAsync(user, Password);
        return result.Succeeded ? user : null;
    }

    private static ServiceProvider BuildProvider(RecordingEmailSender sender)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthentication();
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<SportsCenterDbContext>()
            .AddDefaultTokenProviders();
        services.AddSingleton<IOptions<JwtOptions>>(Options.Create(new JwtOptions
        {
            Issuer = "sports-center-api",
            Audience = "sports-center-client",
            SigningKey = "test-signing-key-must-have-at-least-thirty-two-bytes",
            AccessTokenMinutes = 60,
            RefreshTokenDays = 7,
        }));
        services.AddSingleton<IOptions<PasswordResetOptions>>(Options.Create(new PasswordResetOptions
        {
            ResetUrl = "http://localhost:5173/reset-password",
            TokenMinutes = 30,
        }));
        services.AddSingleton<IEmailSender>(sender);
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<AuditWriter>();
        services.AddScoped<NotificationPublisher>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        return services.BuildServiceProvider();
    }
}
