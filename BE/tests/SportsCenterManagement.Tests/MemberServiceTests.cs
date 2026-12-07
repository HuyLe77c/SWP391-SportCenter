using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Members;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class MemberServiceTests
{
    private const string Password = "AccountPassword123!";
    private static readonly MemberActor Manager = new("manager-id", true, true);
    private static readonly MemberActor Receptionist = new("receptionist-id", false, true);

    [Fact]
    public async Task CreateGeneratesNumberAndWritesAudit()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();

        var result = await service.CreateAsync(
            NewRequest(phoneNumber: "0901234567"),
            Manager,
            "203.0.113.9");

        Assert.True(result.Succeeded);
        Assert.StartsWith("MB-", result.Member!.MemberNumber);
        Assert.Equal("Active", result.Member.Status);
        Assert.NotEqual(default, result.Member.CreatedAt);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var audit = await db.ChangeHistory.SingleAsync();
        Assert.Equal("CreateMember", audit.Action);
        Assert.Equal(result.Member.MemberId, audit.RecordId);
        Assert.Equal("manager-id", audit.UserId);
    }

    [Fact]
    public async Task CreateNormalizesPhoneAndEmail()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();

        var result = await service.CreateAsync(
            NewRequest(phoneNumber: "+84 90-123-4567", email: "  Member@Example.COM "),
            Manager,
            null);

        Assert.True(result.Succeeded);
        Assert.Equal("0901234567", result.Member!.PhoneNumber);
        Assert.Equal("member@example.com", result.Member.Email);
    }

    [Fact]
    public async Task CreateRejectsDuplicatePhoneNumber()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();
        await service.CreateAsync(NewRequest(phoneNumber: "0901234567"), Manager, null);

        var result = await service.CreateAsync(NewRequest(phoneNumber: "090 123 4567"), Manager, null);

        Assert.False(result.Succeeded);
        Assert.Equal(MemberErrorCodes.AlreadyExists, result.ErrorCode);
    }

    [Fact]
    public async Task CreateRejectsUnknownUserId()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();

        var result = await service.CreateAsync(
            NewRequest(phoneNumber: "0901234567", userId: Guid.NewGuid().ToString()),
            Manager,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MemberErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task CreateRejectsAccountAlreadyLinkedToAnotherMember()
    {
        await using var provider = BuildProvider();
        var user = await CreateUserAsync(provider, "linked@example.test");
        var service = provider.GetRequiredService<IMemberService>();
        var first = await service.CreateAsync(
            NewRequest(phoneNumber: "0901234567", userId: user.Id),
            Manager,
            null);
        Assert.True(first.Succeeded);

        var second = await service.CreateAsync(
            NewRequest(phoneNumber: "0907654321", userId: user.Id),
            Manager,
            null);

        Assert.False(second.Succeeded);
        Assert.Equal(MemberErrorCodes.AlreadyExists, second.ErrorCode);
    }

    [Fact]
    public async Task CreateRejectsFutureDateOfBirth()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();

        var result = await service.CreateAsync(
            NewRequest(
                phoneNumber: "0901234567",
                dateOfBirth: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)),
            Manager,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MemberErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task SearchPaginatesAndFiltersByStatus()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();
        var first = await service.CreateAsync(NewRequest(phoneNumber: "0901111111"), Manager, null);
        await service.CreateAsync(NewRequest(phoneNumber: "0902222222"), Manager, null);
        await service.CreateAsync(NewRequest(phoneNumber: "0903333333"), Manager, null);
        Assert.True((await service.BlockAsync(first.Member!.MemberId, "Policy violation", Manager, null)).Succeeded);

        var page = await service.SearchAsync(new MemberQuery { Page = 1, PageSize = 2 });
        var blocked = await service.SearchAsync(new MemberQuery { Status = "blocked" });

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(first.Member.MemberId, Assert.Single(blocked.Items).MemberId);
    }

    [Fact]
    public async Task MemberOnlyReadsOwnProfile()
    {
        await using var provider = BuildProvider();
        var owner = await CreateUserAsync(provider, "owner@example.test");
        var stranger = await CreateUserAsync(provider, "stranger@example.test");
        var service = provider.GetRequiredService<IMemberService>();
        var created = await service.CreateAsync(
            NewRequest(phoneNumber: "0901234567", userId: owner.Id),
            Manager,
            null);

        var own = await service.GetAsync(created.Member!.MemberId, new MemberActor(owner.Id, false, false));
        var other = await service.GetAsync(created.Member.MemberId, new MemberActor(stranger.Id, false, false));

        Assert.True(own.Succeeded);
        Assert.Equal(MemberErrorCodes.Forbidden, other.ErrorCode);
    }

    [Fact]
    public async Task OwnerCanOnlyUpdateAddress()
    {
        await using var provider = BuildProvider();
        var owner = await CreateUserAsync(provider, "owner-update@example.test");
        var service = provider.GetRequiredService<IMemberService>();
        var created = await service.CreateAsync(
            NewRequest(phoneNumber: "0901234567", userId: owner.Id),
            Manager,
            null);
        var actor = new MemberActor(owner.Id, false, false);

        var address = await service.UpdateAsync(
            created.Member!.MemberId,
            new UpdateMemberRequest { Address = "12 Nguyen Trai" },
            actor,
            null);
        var name = await service.UpdateAsync(
            created.Member.MemberId,
            new UpdateMemberRequest { FullName = "Changed Name" },
            actor,
            null);

        Assert.True(address.Succeeded);
        Assert.Equal("12 Nguyen Trai", address.Member!.Address);
        Assert.Equal(MemberErrorCodes.Forbidden, name.ErrorCode);
    }

    [Fact]
    public async Task ReceptionistUpdatesProfileButNotNotes()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();
        var created = await service.CreateAsync(NewRequest(phoneNumber: "0901234567"), Manager, null);

        var updated = await service.UpdateAsync(
            created.Member!.MemberId,
            new UpdateMemberRequest { FullName = "Tran Thi B", Address = "District 1" },
            Receptionist,
            null);
        var notes = await service.UpdateAsync(
            created.Member.MemberId,
            new UpdateMemberRequest { Notes = "Internal note" },
            Receptionist,
            null);

        Assert.True(updated.Succeeded);
        Assert.Equal("Tran Thi B", updated.Member!.FullName);
        Assert.NotNull(updated.Member.UpdatedAt);
        Assert.Equal(MemberErrorCodes.Forbidden, notes.ErrorCode);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        Assert.Contains(await db.ChangeHistory.ToListAsync(), record => record.Action == "UpdateMember");
    }

    [Fact]
    public async Task UpdateRejectsPhoneUsedByAnotherMember()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();
        var first = await service.CreateAsync(NewRequest(phoneNumber: "0901111111"), Manager, null);
        await service.CreateAsync(NewRequest(phoneNumber: "0902222222"), Manager, null);

        var result = await service.UpdateAsync(
            first.Member!.MemberId,
            new UpdateMemberRequest { PhoneNumber = "0902222222" },
            Manager,
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MemberErrorCodes.AlreadyExists, result.ErrorCode);
    }

    [Fact]
    public async Task BlockAndActivateChangeStatusWithAudit()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();
        var created = await service.CreateAsync(NewRequest(phoneNumber: "0901234567"), Manager, null);

        var blocked = await service.BlockAsync(created.Member!.MemberId, "Repeated violations", Manager, null);
        var afterBlock = await service.GetAsync(created.Member.MemberId, Manager);
        var activated = await service.ActivateAsync(created.Member.MemberId, Manager, null);
        var afterActivate = await service.GetAsync(created.Member.MemberId, Manager);

        Assert.True(blocked.Succeeded);
        Assert.Equal("Blocked", afterBlock.Member!.Status);
        Assert.True(activated.Succeeded);
        Assert.Equal("Active", afterActivate.Member!.Status);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var actions = await db.ChangeHistory.Select(record => record.Action).ToListAsync();
        Assert.Contains("BlockMember", actions);
        Assert.Contains("ActivateMember", actions);
        Assert.Contains(await db.ChangeHistory.ToListAsync(), record => record.Reason == "Repeated violations");
    }

    [Fact]
    public async Task UnknownMemberIsReportedAsNotFound()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();

        var result = await service.GetAsync(Guid.NewGuid(), Manager);

        Assert.False(result.Succeeded);
        Assert.Equal(MemberErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public async Task ProvisionWithPasswordSkipsSetupEmailAndRejectsReceptionistPasswordEntry()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IMemberService>();
        var created = await service.CreateAsync(NewRequest("0902223333", "password@example.test"), Manager, null);
        var id = created.Member!.MemberId;
        var denied = await service.ProvisionAccountAsync(id, Receptionist, null,
            new ProvisionMemberAccountRequest { Password = Password });
        Assert.Equal(MemberErrorCodes.Forbidden, denied.ErrorCode);
        var invalid = await service.ProvisionAccountAsync(id, Manager, null,
            new ProvisionMemberAccountRequest { Password = "weak" });
        Assert.Equal(MemberErrorCodes.ValidationError, invalid.ErrorCode);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Null((await db.Members.SingleAsync()).UserId);
        var result = await service.ProvisionAccountAsync(id, Manager, null,
            new ProvisionMemberAccountRequest { Password = Password });
        Assert.True(result.Succeeded);
        var user = await db.Users.SingleAsync();
        Assert.True(await provider.GetRequiredService<UserManager<ApplicationUser>>().CheckPasswordAsync(user, Password));
        Assert.Equal("0902223333", user.PhoneNumber);
        Assert.Empty(((RecordingEmailSender)provider.GetRequiredService<IEmailSender>()).Messages);
    }

    [Fact]
    public async Task ProvisionPasswordCannotOverwriteExistingAccount()
    {
        await using var provider = BuildProvider();
        var user = await CreateUserAsync(provider, "existing@example.test");
        var service = provider.GetRequiredService<IMemberService>();
        var created = await service.CreateAsync(NewRequest("0902223333", user.Email), Manager, null);
        var result = await service.ProvisionAccountAsync(created.Member!.MemberId, Manager, null,
            new ProvisionMemberAccountRequest { Password = "DifferentPassword123!" });
        Assert.Equal(MemberErrorCodes.AlreadyExists, result.ErrorCode);
        Assert.True(await provider.GetRequiredService<UserManager<ApplicationUser>>().CheckPasswordAsync(user, Password));
        Assert.Null((await provider.GetRequiredService<SportsCenterDbContext>().Members.SingleAsync()).UserId);
    }

    [Fact]
    public async Task BlockRepairsAlreadyBlockedProfileAndActivateRestoresAccount()
    {
        await using var provider = BuildProvider();
        var user = await CreateUserAsync(provider, "status@example.test");
        var service = provider.GetRequiredService<IMemberService>();
        var created = await service.CreateAsync(NewRequest("0902223333", user.Email, user.Id), Manager, null);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        (await db.Members.SingleAsync()).Status = "Blocked";
        await db.SaveChangesAsync();
        await provider.GetRequiredService<RefreshTokenService>().IssueAsync(user.Id);
        var blocked = await service.BlockAsync(created.Member!.MemberId, "Repair old mismatch", Manager, null);
        Assert.True(blocked.Succeeded);
        Assert.Equal("Locked", (await db.Users.SingleAsync()).AccountStatus);
        Assert.Empty(await db.UserTokens.ToListAsync());
        var active = await service.ActivateAsync(created.Member.MemberId, Manager, null);
        Assert.True(active.Succeeded);
        Assert.Equal("Active", (await db.Users.SingleAsync()).AccountStatus);
        Assert.Null((await db.Users.SingleAsync()).LockoutEnd);
    }

    private static CreateMemberRequest NewRequest(
        string phoneNumber,
        string? email = "member@example.test",
        string? userId = null,
        DateOnly? dateOfBirth = null)
        => new()
        {
            FullName = "Nguyen Van A",
            PhoneNumber = phoneNumber,
            Email = email,
            DateOfBirth = dateOfBirth,
            Gender = "Male",
            Address = "Ho Chi Minh City",
            UserId = userId,
        };

    private static async Task<ApplicationUser> CreateUserAsync(ServiceProvider provider, string email)
    {
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, Password)).Succeeded);
        return user;
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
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
            .AddEntityFrameworkStores<SportsCenterDbContext>();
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
        services.AddSingleton<IEmailSender>(new RecordingEmailSender());
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<AuditWriter>();
        services.AddScoped<IMemberService, MemberService>();
        return services.BuildServiceProvider();
    }
}
