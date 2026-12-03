using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class IdentityAuthServiceTests
{
    private const string DefaultPassword = "MemberPassword123!";

    [Fact]
    public async Task LoginWithValidEmailReturnsRoleBearingAccessToken()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        var roleResult = await roleManager.CreateAsync(new IdentityRole("CenterManager"));
        Assert.True(roleResult.Succeeded);
        var user = new ApplicationUser
        {
            UserName = "manager",
            Email = "manager@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        var userResult = await userManager.CreateAsync(user, "ManagerPassword123!");
        Assert.True(userResult.Succeeded);
        var addRoleResult = await userManager.AddToRoleAsync(user, "CenterManager");
        Assert.True(addRoleResult.Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.LoginAsync(new LoginRequest
        {
            Login = "manager@example.test",
            Password = "ManagerPassword123!",
        });

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Response);
        Assert.Contains("CenterManager", result.Response.Roles);
        Assert.NotEmpty(result.Response.AccessToken);
    }

    [Fact]
    public async Task LoginWithDisabledAccountReturnsSafeFailure()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "disabled-user",
            Email = "disabled@example.test",
            EmailConfirmed = true,
            AccountStatus = "Disabled",
        };
        var userResult = await userManager.CreateAsync(user, "DisabledPassword123!");
        Assert.True(userResult.Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.LoginAsync(new LoginRequest
        {
            Login = "disabled-user",
            Password = "DisabledPassword123!",
        });

        Assert.False(result.Succeeded);
        Assert.Null(result.Response);
        // Section 5.3 (AUTH-E04) and 25.1: a disabled account is refused with its own code.
        Assert.Equal(AuthErrorCodes.AccountDisabled, result.ErrorCode);
    }

    [Fact]
    public async Task LoginWithLockedAccountReturnsAccountLocked()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "locked-user",
            Email = "locked@example.test",
            EmailConfirmed = true,
            AccountStatus = "Locked",
        };
        Assert.True((await userManager.CreateAsync(user, "LockedStatusPassword123!")).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.LoginAsync(new LoginRequest
        {
            Login = "locked-user",
            Password = "LockedStatusPassword123!",
        });

        Assert.False(result.Succeeded);
        Assert.Null(result.Response);
        Assert.Equal(AuthErrorCodes.AccountLocked, result.ErrorCode);
    }

    [Fact]
    public async Task LoginWhileLockedOutReturnsAccountLocked()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "lockout-end-user",
            Email = "lockout-end@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
            LockoutEnabled = true,
        };
        Assert.True((await userManager.CreateAsync(user, "LockoutEndPassword123!")).Succeeded);
        Assert.True((await userManager.SetLockoutEndDateAsync(
            user,
            DateTimeOffset.UtcNow.AddMinutes(10))).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.LoginAsync(new LoginRequest
        {
            Login = "lockout-end-user",
            Password = "LockoutEndPassword123!",
        });

        Assert.False(result.Succeeded);
        Assert.Null(result.Response);
        Assert.Equal(AuthErrorCodes.AccountLocked, result.ErrorCode);
    }

    [Fact]
    public async Task LoginWithInvalidPasswordIncrementsLockoutCounter()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "lockout-user",
            Email = "lockout@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        var userResult = await userManager.CreateAsync(user, "LockoutPassword123!");
        Assert.True(userResult.Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.LoginAsync(new LoginRequest
        {
            Login = "lockout-user",
            Password = "WrongPassword123!",
        });
        var updatedUser = await userManager.FindByNameAsync("lockout-user");

        Assert.False(result.Succeeded);
        Assert.NotNull(updatedUser);
        Assert.Equal(1, updatedUser.AccessFailedCount);
    }

    [Fact]
    public async Task CurrentUserReturnsRolesAndMemberFullName()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True((await roleManager.CreateAsync(new IdentityRole("Member"))).Succeeded);
        var user = new ApplicationUser
        {
            UserName = "current-member",
            Email = "current@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, "MemberPassword123!")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, "Member")).Succeeded);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        db.Members.Add(new Member
        {
            MemberNumber = "MB-0001",
            UserId = user.Id,
            FullName = "Nguyen Van A",
            PhoneNumber = "0900000000",
        });
        await db.SaveChangesAsync();
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.GetCurrentUserAsync(user.Id);

        Assert.NotNull(result);
        Assert.Equal("Nguyen Van A", result.FullName);
        Assert.Equal("current@example.test", result.Email);
        Assert.Equal("Active", result.Status);
        Assert.Contains("Member", result.Roles);
    }

    [Fact]
    public async Task CurrentUserForDisabledAccountReturnsNull()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "disabled-current",
            Email = "disabled-current@example.test",
            EmailConfirmed = true,
            AccountStatus = "Disabled",
        };
        Assert.True((await userManager.CreateAsync(user, "DisabledPassword123!")).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.GetCurrentUserAsync(user.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task ChangePasswordWithWrongCurrentPasswordFails()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "change-member",
            Email = "change@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, "MemberPassword123!")).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = "WrongPassword123!",
            NewPassword = "AnotherPassword456",
        });

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.InvalidCredentials, result.ErrorCode);
    }

    [Fact]
    public async Task ChangePasswordWithValidCurrentPasswordSucceeds()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "change-ok",
            Email = "change-ok@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, "MemberPassword123!")).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = "MemberPassword123!",
            NewPassword = "AnotherPassword456",
        });
        var updated = await userManager.FindByIdAsync(user.Id);

        Assert.True(result.Succeeded);
        Assert.NotNull(updated);
        Assert.True(await userManager.CheckPasswordAsync(updated, "AnotherPassword456"));
    }

    [Fact]
    public async Task ChangePasswordToTheSamePasswordIsRejected()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "change-same",
            Email = "change-same@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, "MemberPassword123!")).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = "MemberPassword123!",
            NewPassword = "MemberPassword123!",
        });

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task CurrentUserFallsBackToTheEmployeeProfileName()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "coach-user",
            Email = "coach@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, "CoachPassword123!")).Succeeded);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        db.Employees.Add(new Employee
        {
            EmployeeNumber = "EM-0001",
            UserId = user.Id,
            FullName = "Tran Thi B",
            PhoneNumber = "0911111111",
            Email = "coach@example.test",
            Position = "Coach",
        });
        await db.SaveChangesAsync();
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.GetCurrentUserAsync(user.Id);

        Assert.NotNull(result);
        Assert.Equal("Tran Thi B", result.FullName);
    }

    [Fact]
    public async Task CurrentUserForLockedAccountReturnsNull()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "locked-current",
            Email = "locked-current@example.test",
            EmailConfirmed = true,
            AccountStatus = "Locked",
        };
        Assert.True((await userManager.CreateAsync(user, "LockedPassword123!")).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.GetCurrentUserAsync(user.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task SuccessfulPasswordChangeRecordsAudit()
    {
        await using var provider = BuildProvider();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "audit-user",
            Email = "audit@example.test",
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, "MemberPassword123!")).Succeeded);
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.ChangePasswordAsync(
            user.Id,
            new ChangePasswordRequest
            {
                CurrentPassword = "MemberPassword123!",
                NewPassword = "AnotherPassword456",
            },
            "203.0.113.7");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var audit = await db.ChangeHistory.SingleAsync();

        Assert.True(result.Succeeded);
        Assert.Equal("ChangePassword", audit.Action);
        Assert.Equal("User", audit.RecordType);
        Assert.Equal(user.Id, audit.UserId);
        Assert.Equal("203.0.113.7", audit.IpAddress);
        Assert.Null(audit.BeforeJson);
        Assert.Null(audit.AfterJson);
    }

    [Fact]
    public async Task LoginStoresOnlyAHashedRefreshToken()
    {
        await using var provider = BuildProvider();
        await CreateUserAsync(provider, "refresh-login", "refresh-login@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var db = provider.GetRequiredService<SportsCenterDbContext>();

        var result = await authService.LoginAsync(new LoginRequest
        {
            Login = "refresh-login@example.test",
            Password = DefaultPassword,
        });
        var stored = await db.UserTokens.SingleAsync();

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Response);
        Assert.NotEmpty(result.Response.RefreshToken);
        Assert.StartsWith("RefreshToken:", stored.Name ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Response.RefreshToken, stored.Name ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefreshRotatesAndRejectsThePreviousToken()
    {
        await using var provider = BuildProvider();
        await CreateUserAsync(provider, "refresh-rotate", "refresh-rotate@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var login = await authService.LoginAsync(new LoginRequest
        {
            Login = "refresh-rotate@example.test",
            Password = DefaultPassword,
        });
        Assert.NotNull(login.Response);

        var refreshed = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });
        var replay = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });

        Assert.True(refreshed.Succeeded);
        Assert.NotNull(refreshed.Response);
        Assert.NotEqual(login.Response.RefreshToken, refreshed.Response.RefreshToken);
        Assert.False(replay.Succeeded);
        Assert.Equal(AuthErrorCodes.RefreshTokenInvalid, replay.ErrorCode);
    }

    [Fact]
    public async Task RefreshWithUnknownTokenFails()
    {
        await using var provider = BuildProvider();
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = "unknown-refresh-token",
        });

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.RefreshTokenInvalid, result.ErrorCode);
    }

    [Fact]
    public async Task LogoutRevokesTheCallersRefreshToken()
    {
        await using var provider = BuildProvider();
        var user = await CreateUserAsync(provider, "logout-owner", "logout-owner@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var login = await authService.LoginAsync(new LoginRequest
        {
            Login = "logout-owner@example.test",
            Password = DefaultPassword,
        });
        Assert.NotNull(login.Response);

        await authService.LogoutAsync(user.Id, new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });
        var refresh = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });

        Assert.False(refresh.Succeeded);
    }

    [Fact]
    public async Task LogoutIgnoresATokenOwnedByAnotherUser()
    {
        await using var provider = BuildProvider();
        var owner = await CreateUserAsync(provider, "logout-a", "logout-a@example.test");
        await CreateUserAsync(provider, "logout-b", "logout-b@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var otherLogin = await authService.LoginAsync(new LoginRequest
        {
            Login = "logout-b@example.test",
            Password = DefaultPassword,
        });
        Assert.NotNull(otherLogin.Response);

        await authService.LogoutAsync(owner.Id, new RefreshTokenRequest
        {
            RefreshToken = otherLogin.Response.RefreshToken,
        });
        var refresh = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = otherLogin.Response.RefreshToken,
        });

        Assert.True(refresh.Succeeded);
    }

    [Fact]
    public async Task PasswordChangeRevokesAllRefreshTokens()
    {
        await using var provider = BuildProvider();
        var user = await CreateUserAsync(provider, "revoke-all", "revoke-all@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var login = await authService.LoginAsync(new LoginRequest
        {
            Login = "revoke-all@example.test",
            Password = DefaultPassword,
        });
        Assert.NotNull(login.Response);

        var change = await authService.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = DefaultPassword,
            NewPassword = "AnotherPassword456",
        });
        var refresh = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });

        Assert.True(change.Succeeded);
        Assert.False(refresh.Succeeded);
        Assert.Equal(0, await db.UserTokens.CountAsync());
    }

    [Fact]
    public async Task RefreshForDisabledAccountRevokesTheTokenChain()
    {
        await using var provider = BuildProvider();
        var user = await CreateUserAsync(provider, "refresh-disabled", "refresh-disabled@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var login = await authService.LoginAsync(new LoginRequest
        {
            Login = "refresh-disabled@example.test",
            Password = DefaultPassword,
        });
        Assert.NotNull(login.Response);
        var storedUser = await userManager.FindByIdAsync(user.Id);
        Assert.NotNull(storedUser);
        storedUser.AccountStatus = "Disabled";
        Assert.True((await userManager.UpdateAsync(storedUser)).Succeeded);

        var refresh = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });

        Assert.False(refresh.Succeeded);
        Assert.Equal(0, await db.UserTokens.CountAsync());
    }

    [Fact]
    public async Task ForgotPasswordSendsAResetLinkOnlyForActiveAccounts()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        await CreateUserAsync(provider, "forgot-active", "forgot-active@example.test");
        await CreateUserAsync(provider, "forgot-disabled", "forgot-disabled@example.test", "Disabled");
        var authService = provider.GetRequiredService<IAuthService>();

        await authService.ForgotPasswordAsync("forgot-active@example.test");
        await authService.ForgotPasswordAsync("forgot-disabled@example.test");
        await authService.ForgotPasswordAsync("missing@example.test");

        var message = Assert.Single(sender.Messages);
        Assert.Equal("forgot-active@example.test", message.To);
        Assert.Contains("token=", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResetPasswordConsumesTheTokenAndRevokesSessions()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        var user = await CreateUserAsync(provider, "reset-user", "reset-user@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var login = await authService.LoginAsync(new LoginRequest
        {
            Login = "reset-user@example.test",
            Password = DefaultPassword,
        });
        Assert.NotNull(login.Response);
        await authService.ForgotPasswordAsync("reset-user@example.test");
        var token = RecordingEmailSender.ExtractToken(Assert.Single(sender.Messages).Body);

        var reset = await authService.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "reset-user@example.test",
            Token = token,
            NewPassword = "ResetPassword789",
        });
        var replay = await authService.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "reset-user@example.test",
            Token = token,
            NewPassword = "AnotherReset789",
        });
        var refresh = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });
        var updated = await userManager.FindByIdAsync(user.Id);
        var audit = await db.ChangeHistory.SingleAsync();

        Assert.True(reset.Succeeded);
        Assert.False(replay.Succeeded);
        Assert.Equal(AuthErrorCodes.ResetTokenInvalid, replay.ErrorCode);
        Assert.False(refresh.Succeeded);
        Assert.NotNull(updated);
        Assert.True(await userManager.CheckPasswordAsync(updated, "ResetPassword789"));
        Assert.Equal("ResetPassword", audit.Action);
    }

    [Fact]
    public async Task ResetPasswordRejectsWeakPassword()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        await CreateUserAsync(provider, "reset-weak", "reset-weak@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        await authService.ForgotPasswordAsync("reset-weak@example.test");
        var token = RecordingEmailSender.ExtractToken(Assert.Single(sender.Messages).Body);

        var result = await authService.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "reset-weak@example.test",
            Token = token,
            NewPassword = "short",
        });

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task ResetPasswordForUnknownEmailFailsWithResetCode()
    {
        await using var provider = BuildProvider();
        var authService = provider.GetRequiredService<IAuthService>();

        var result = await authService.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "nobody@example.test",
            Token = "unknown-token",
            NewPassword = "WhateverPassword123",
        });

        Assert.Equal(AuthErrorCodes.ResetTokenInvalid, result.ErrorCode);
    }

    [Fact]
    public async Task ForgotPasswordEmailsASixDigitCode()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        await CreateUserAsync(provider, "reset-code-mail", "reset-code-mail@example.test");
        var authService = provider.GetRequiredService<IAuthService>();

        await authService.ForgotPasswordAsync("reset-code-mail@example.test");

        var message = Assert.Single(sender.Messages);
        var code = RecordingEmailSender.ExtractCode(message.Body);
        Assert.Equal(6, code.Length);
        Assert.Contains("token=", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResetPasswordWithCodeConsumesTheCodeOnce()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        await CreateUserAsync(provider, "reset-code", "reset-code@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var login = await authService.LoginAsync(new LoginRequest
        {
            Login = "reset-code@example.test",
            Password = DefaultPassword,
        });
        Assert.NotNull(login.Response);
        await authService.ForgotPasswordAsync("reset-code@example.test");
        var code = RecordingEmailSender.ExtractCode(Assert.Single(sender.Messages).Body);

        var reset = await authService.ResetPasswordWithCodeAsync(new ResetPasswordWithCodeRequest
        {
            Email = "reset-code@example.test",
            Code = code,
            NewPassword = "CodeReset789",
        });
        var replay = await authService.ResetPasswordWithCodeAsync(new ResetPasswordWithCodeRequest
        {
            Email = "reset-code@example.test",
            Code = code,
            NewPassword = "AnotherCode789",
        });
        var refresh = await authService.RefreshAsync(new RefreshTokenRequest
        {
            RefreshToken = login.Response.RefreshToken,
        });
        var updated = await userManager.FindByEmailAsync("reset-code@example.test");

        Assert.True(reset.Succeeded);
        Assert.Equal(AuthErrorCodes.ResetCodeInvalid, replay.ErrorCode);
        Assert.False(refresh.Succeeded);
        Assert.NotNull(updated);
        Assert.True(await userManager.CheckPasswordAsync(updated, "CodeReset789"));
    }

    [Fact]
    public async Task ResetPasswordWithAWrongCodeFails()
    {
        var sender = new RecordingEmailSender();
        await using var provider = BuildProvider(sender);
        await CreateUserAsync(provider, "reset-wrong-code", "reset-wrong-code@example.test");
        var authService = provider.GetRequiredService<IAuthService>();
        await authService.ForgotPasswordAsync("reset-wrong-code@example.test");
        var code = RecordingEmailSender.ExtractCode(Assert.Single(sender.Messages).Body);
        var wrongCode = code == "000000" ? "111111" : "000000";

        var result = await authService.ResetPasswordWithCodeAsync(new ResetPasswordWithCodeRequest
        {
            Email = "reset-wrong-code@example.test",
            Code = wrongCode,
            NewPassword = "WrongCode789",
        });

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.ResetCodeInvalid, result.ErrorCode);
    }

    private static async Task<ApplicationUser> CreateUserAsync(
        ServiceProvider provider,
        string userName,
        string email,
        string status = "Active")
    {
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true,
            AccountStatus = status,
        };
        Assert.True((await userManager.CreateAsync(user, DefaultPassword)).Succeeded);
        return user;
    }

    private static ServiceProvider BuildProvider(IEmailSender? emailSender = null)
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
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole>()
            .AddSignInManager()
            .AddEntityFrameworkStores<SportsCenterDbContext>()
            .AddDefaultTokenProviders();
        services.AddSingleton<IOptions<JwtOptions>>(Options.Create(new JwtOptions
        {
            Issuer = "sports-center-api",
            Audience = "sports-center-client",
            SigningKey = "test-signing-key-must-have-at-least-thirty-two-bytes",
            AccessTokenMinutes = 60,
        }));
        services.AddSingleton<JwtTokenIssuer>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<AuditWriter>();
        services.AddScoped<NotificationPublisher>();
        services.AddSingleton(emailSender ?? new RecordingEmailSender());
        services.AddSingleton<IOptions<PasswordResetOptions>>(Options.Create(new PasswordResetOptions
        {
            TokenMinutes = 30,
            ResetUrl = "http://localhost:5173/reset-password",
        }));
        services.AddScoped<IAuthService, IdentityAuthService>();
        return services.BuildServiceProvider();
    }
}
