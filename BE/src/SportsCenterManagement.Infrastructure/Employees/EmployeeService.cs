using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Employees;

public sealed partial class EmployeeService(
    SportsCenterDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IEmailSender emailSender,
    IOptions<PasswordResetOptions> passwordResetOptions,
    AuditWriter auditWriter,
    NotificationPublisher notifications,
    ILogger<EmployeeService> logger) : IEmployeeService
{
    private static readonly string[] AllowedStatuses = ["Active", "Inactive", "Terminated"];
    private static readonly string[] AllowedRoles = [BusinessRoles.Coach, BusinessRoles.Receptionist];
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly PasswordResetOptions _passwordReset = passwordResetOptions.Value;

    public async Task<EmployeePageResponse> SearchAsync(
        EmployeeQuery query,
        CancellationToken cancellationToken = default)
    {
        var coachRoleId = await db.Roles
            .Where(role => role.Name == BusinessRoles.Coach)
            .Select(role => role.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var employees = db.Employees.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            employees = employees.Where(employee =>
                employee.FullName.Contains(term)
                || employee.EmployeeNumber.Contains(term)
                || employee.Email.Contains(term)
                || employee.PhoneNumber.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = NormalizeStatus(query.Status);
            employees = employees.Where(employee => employee.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Position))
        {
            var position = query.Position.Trim();
            employees = employees.Where(employee => employee.Position.Contains(position));
        }

        var totalCount = await employees.CountAsync(cancellationToken);
        var items = await ApplySort(employees, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(employee => new EmployeeResponse
            {
                EmployeeId = employee.EmployeeId,
                EmployeeNumber = employee.EmployeeNumber,
                UserId = employee.UserId,
                FullName = employee.FullName,
                PhoneNumber = employee.PhoneNumber,
                Email = employee.Email,
                Position = employee.Position,
                HireDate = employee.HireDate,
                Status = employee.Status,
                IsCoach = db.UserRoles.Any(link => link.UserId == employee.UserId && link.RoleId == coachRoleId),
                CoachProfile = new CoachProfileResponse
                {
                    Biography = employee.Biography,
                    Specialization = employee.Specialization,
                    YearsOfExperience = employee.YearsOfExperience,
                    Certification = employee.Certification,
                    IsPublic = employee.IsPublic,
                },
                CreatedAt = employee.CreatedAt,
                UpdatedAt = employee.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        return new EmployeePageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<EmployeeResult> GetAsync(
        Guid employeeId,
        string? actorUserId,
        bool isManager,
        CancellationToken cancellationToken = default)
    {
        var employee = await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.EmployeeId == employeeId, cancellationToken);

        if (employee is null)
        {
            return EmployeeResult.Failure(EmployeeErrorCodes.NotFound, "The employee was not found.");
        }

        if (!isManager && employee.UserId != actorUserId)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.Forbidden,
                "You can only read your own employee profile.");
        }

        return EmployeeResult.Success(await ToResponseAsync(employee, cancellationToken));
    }

    public async Task<EmployeeResult> CreateAsync(
        CreateEmployeeRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName.Trim();
        if (fullName.Length == 0)
        {
            return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "FullName is required.");
        }

        var position = request.Position.Trim();
        if (position.Length == 0)
        {
            return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "Position is required.");
        }

        if (!TryNormalizePhone(request.PhoneNumber, out var phoneNumber))
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "PhoneNumber is not a valid phone number.");
        }

        var email = NormalizeEmail(request.Email);
        if (email is null)
        {
            return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "Email is not valid.");
        }

        if (string.Equals(request.Role?.Trim(), BusinessRoles.CenterManager, StringComparison.OrdinalIgnoreCase))
            return EmployeeResult.Failure(EmployeeErrorCodes.Forbidden, "Center Manager accounts cannot be created.");
        if (request.Password is not null && !string.IsNullOrWhiteSpace(request.UserId))
            return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "Password can only be supplied for a new account.");

        var role = ResolveStaffRole(request.Role);
        if (role is null)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "Role must be Coach or Receptionist.");
        }

        var isCoach = role == BusinessRoles.Coach;
        if (!isCoach && request.CoachProfile is not null)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "Only a Coach can have a coach profile.");
        }

        if (request.HireDate is { } hireDate && hireDate > Today)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "HireDate cannot be in the future.");
        }

        if (await db.Employees.AnyAsync(item => item.PhoneNumber == phoneNumber, cancellationToken))
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.AlreadyExists,
                "Another employee already uses this phone number.");
        }

        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null && (string.IsNullOrWhiteSpace(request.UserId) || existingUser.Id != request.UserId))
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.AlreadyExists,
                "This email already belongs to an account.");
        }

        ApplicationUser user;
        ApplicationUser? createdUser = null;

        if (!string.IsNullOrWhiteSpace(request.UserId))
        {
            if (!Guid.TryParse(request.UserId, out var parsedUserId))
            {
                return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "UserId is not valid.");
            }

            var linkedUser = await userManager.FindByIdAsync(parsedUserId.ToString());
            if (linkedUser is null)
            {
                return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "UserId does not exist.");
            }

            if (await db.Employees.AnyAsync(item => item.UserId == linkedUser.Id, cancellationToken))
            {
                return EmployeeResult.Failure(
                    EmployeeErrorCodes.AlreadyExists,
                    "This account is already linked to another employee.");
            }

            if (await userManager.IsInRoleAsync(linkedUser, BusinessRoles.CenterManager))
                return EmployeeResult.Failure(EmployeeErrorCodes.Forbidden, "Center Manager accounts cannot be linked through employee creation.");
            user = linkedUser;
        }
        else
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                PhoneNumber = phoneNumber,
                EmailConfirmed = true,
                AccountStatus = "Active",
            };

            var createResult = await userManager.CreateAsync(user, request.Password ?? CreateRandomPassword());
            if (!createResult.Succeeded)
            {
                return EmployeeResult.Failure(
                    EmployeeErrorCodes.ValidationError,
                    string.Join(" ", createResult.Errors.Select(error => error.Description)));
            }

            createdUser = user;
        }

        await EnsureRoleExistsAsync(role);
        if (!await userManager.IsInRoleAsync(user, role))
        {
            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
            {
                await DeleteCreatedUserAsync(createdUser);
                return EmployeeResult.Failure(
                    EmployeeErrorCodes.ValidationError,
                    string.Join(" ", roleResult.Errors.Select(error => error.Description)));
            }
        }

        var employee = new Employee
        {
            EmployeeNumber = CreateEmployeeNumber(),
            UserId = user.Id,
            FullName = fullName,
            PhoneNumber = phoneNumber,
            Email = email,
            Position = position,
            HireDate = request.HireDate,
            Status = "Active",
            Biography = Trim(request.CoachProfile?.Biography),
            Specialization = Trim(request.CoachProfile?.Specialization),
            YearsOfExperience = request.CoachProfile?.YearsOfExperience,
            Certification = Trim(request.CoachProfile?.Certification),
            IsPublic = request.CoachProfile?.IsPublic ?? false,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorUserId,
        };

        db.Employees.Add(employee);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(employee).State = EntityState.Detached;
            await DeleteCreatedUserAsync(createdUser);
            return EmployeeResult.Failure(
                EmployeeErrorCodes.AlreadyExists,
                "The employee could not be created because its identifiers are already used.");
        }

        if (createdUser is not null)
        {
            if (request.Password is null)
                await SendPasswordSetupEmailAsync(createdUser, email, cancellationToken);
            await notifications.TryPublishAsync(
                createdUser.Id,
                NotificationTypes.AccountCreated,
                "Account created",
                request.Password is null ? "Your employee account is ready. Use the password setup email to sign in." : "Your employee account is ready. Sign in with the password provided by your administrator.",
                "Employee",
                employee.EmployeeId,
                cancellationToken);
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateEmployee",
            "Employee",
            employee.EmployeeId,
            "Employee profile created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(await ToResponseAsync(employee, cancellationToken)),
            cancellationToken);

        return EmployeeResult.Success(await ToResponseAsync(employee, cancellationToken));
    }

    public async Task<EmployeeResult> UpdateAsync(
        Guid employeeId,
        UpdateEmployeeRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var employee = await db.Employees
            .FirstOrDefaultAsync(item => item.EmployeeId == employeeId, cancellationToken);

        if (employee is null)
        {
            return EmployeeResult.Failure(EmployeeErrorCodes.NotFound, "The employee was not found.");
        }

        if (request.HireDate is { } hireDate && hireDate > Today)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "HireDate cannot be in the future.");
        }

        string? phoneNumber = null;
        if (request.PhoneNumber is not null)
        {
            if (!TryNormalizePhone(request.PhoneNumber, out phoneNumber))
            {
                return EmployeeResult.Failure(
                    EmployeeErrorCodes.ValidationError,
                    "PhoneNumber is not a valid phone number.");
            }

            if (await db.Employees.AnyAsync(
                    item => item.PhoneNumber == phoneNumber && item.EmployeeId != employeeId,
                    cancellationToken))
            {
                return EmployeeResult.Failure(
                    EmployeeErrorCodes.AlreadyExists,
                    "Another employee already uses this phone number.");
            }
        }

        var email = NormalizeEmail(request.Email);
        if (request.Email is not null && email is null)
        {
            return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "Email is not valid.");
        }

        var user = await userManager.FindByIdAsync(employee.UserId);
        if (user is null)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "The linked account no longer exists.");
        }

        if (email is not null)
        {
            var owner = await userManager.FindByEmailAsync(email);
            if (owner is not null && owner.Id != user.Id)
            {
                return EmployeeResult.Failure(
                    EmployeeErrorCodes.AlreadyExists,
                    "This email already belongs to another account.");
            }
        }

        var isCoach = await userManager.IsInRoleAsync(user, BusinessRoles.Coach);
        if (request.CoachProfile is not null && !isCoach)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "Only a Coach can have a coach profile.");
        }

        if (request.FullName is not null && request.FullName.Trim().Length == 0
            || request.Position is not null && request.Position.Trim().Length == 0)
            return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "FullName and Position cannot be empty.");
        if (email is not null || phoneNumber is not null)
        {
            var sync = await LinkedAccountUpdates.SetContactAsync(userManager, user, email, phoneNumber);
            if (!sync.Succeeded)
                return EmployeeResult.Failure(EmployeeErrorCodes.AlreadyExists, string.Join(" ", sync.Errors.Select(error => error.Description)));
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(employee, cancellationToken));
        var changed = false;

        if (request.FullName is not null)
        {
            var fullName = request.FullName.Trim();
            if (fullName.Length == 0)
            {
                return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "FullName is required.");
            }

            employee.FullName = fullName;
            changed = true;
        }

        if (phoneNumber is not null)
        {
            employee.PhoneNumber = phoneNumber;
            changed = true;
        }

        if (email is not null && email != employee.Email)
        {
            employee.Email = email;
            changed = true;
        }

        if (request.Position is not null)
        {
            var position = request.Position.Trim();
            if (position.Length == 0)
            {
                return EmployeeResult.Failure(EmployeeErrorCodes.ValidationError, "Position is required.");
            }

            employee.Position = position;
            changed = true;
        }

        if (request.HireDate is not null)
        {
            employee.HireDate = request.HireDate;
            changed = true;
        }

        if (request.CoachProfile is { } coachProfile)
        {
            employee.Biography = Trim(coachProfile.Biography);
            employee.Specialization = Trim(coachProfile.Specialization);
            employee.YearsOfExperience = coachProfile.YearsOfExperience;
            employee.Certification = Trim(coachProfile.Certification);
            employee.IsPublic = coachProfile.IsPublic;
            changed = true;
        }

        if (!changed)
        {
            return EmployeeResult.Success(await ToResponseAsync(employee, cancellationToken));
        }

        employee.UpdatedAt = DateTime.UtcNow;
        employee.UpdatedBy = actorUserId;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return EmployeeResult.Failure(
                EmployeeErrorCodes.ConcurrencyConflict,
                "The employee was changed by someone else. Reload it and try again.");
        }
        catch (DbUpdateException)
        {
            return EmployeeResult.Failure(EmployeeErrorCodes.AlreadyExists,
                "The profile or linked account identifiers are already used.");
        }


        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateEmployee",
            "Employee",
            employee.EmployeeId,
            "Employee profile updated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(await ToResponseAsync(employee, cancellationToken)),
            cancellationToken);

        return EmployeeResult.Success(await ToResponseAsync(employee, cancellationToken));
    }

    public async Task<TerminateEmployeeResult> TerminateAsync(
        Guid employeeId,
        TerminateEmployeeRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutation = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var employee = await db.Employees
            .FirstOrDefaultAsync(item => item.EmployeeId == employeeId, cancellationToken);

        if (employee is null)
        {
            return TerminateEmployeeResult.Failure(EmployeeErrorCodes.NotFound, "The employee was not found.");
        }

        var status = NormalizeStatus(request.Status ?? "Inactive");
        if (status is not ("Inactive" or "Terminated"))
        {
            return TerminateEmployeeResult.Failure(
                EmployeeErrorCodes.ValidationError,
                "Status must be Inactive or Terminated.");
        }

        var now = DateTime.UtcNow;
        var futureClassSessions = await db.ClassCoaches
            .Where(assignment => assignment.CoachId == employeeId && assignment.EndedAt == null)
            .Join(
                db.ClassSessions,
                assignment => assignment.SessionId,
                session => session.SessionId,
                (assignment, session) => session)
            .Where(session => session.StartAt > now)
            .OrderBy(session => session.StartAt)
            .Select(session => new FutureAssignment { Id = session.SessionId, StartAt = session.StartAt })
            .ToListAsync(cancellationToken);

        var futurePtSessions = await db.PTSessions
            .Where(session => session.CoachId == employeeId
                && session.StartAt > now
                && session.Status == "Confirmed")
            .OrderBy(session => session.StartAt)
            .Select(session => new FutureAssignment { Id = session.PTSessionId, StartAt = session.StartAt })
            .ToListAsync(cancellationToken);

        var response = new TerminateEmployeeResponse
        {
            Status = status,
            FutureClassSessions = futureClassSessions,
            FuturePtSessions = futurePtSessions,
        };

        var accountUpdate = await LinkedAccountUpdates.SetStatusAsync(db, userManager, employee.UserId, false, cancellationToken);
        if (!accountUpdate.Succeeded)
            return TerminateEmployeeResult.Failure(accountUpdate.ErrorCode == AuthErrorCodes.Forbidden ? EmployeeErrorCodes.Forbidden : EmployeeErrorCodes.ValidationError, accountUpdate.Detail!);

        var before = JsonSerializer.Serialize(await ToResponseAsync(employee, cancellationToken));
        employee.Status = status;
        employee.UpdatedAt = DateTime.UtcNow;
        employee.UpdatedBy = actorUserId;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TerminateEmployeeResult.Failure(
                EmployeeErrorCodes.ConcurrencyConflict,
                "The employee was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            "TerminateEmployee",
            "Employee",
            employee.EmployeeId,
            request.Reason.Trim(),
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return TerminateEmployeeResult.Success(response);
    }

    public async Task<OperationResult> ActivateAsync(
        Guid employeeId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutation = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var employee = await db.Employees
            .FirstOrDefaultAsync(item => item.EmployeeId == employeeId, cancellationToken);

        if (employee is null)
        {
            return OperationResult.Failure(EmployeeErrorCodes.NotFound, "The employee was not found.");
        }

        var accountUpdate = await LinkedAccountUpdates.SetStatusAsync(db, userManager, employee.UserId, true, cancellationToken);
        if (!accountUpdate.Succeeded)
            return OperationResult.Failure(accountUpdate.ErrorCode == AuthErrorCodes.Forbidden ? EmployeeErrorCodes.Forbidden : EmployeeErrorCodes.ValidationError, accountUpdate.Detail!);

        var before = JsonSerializer.Serialize(await ToResponseAsync(employee, cancellationToken));
        employee.Status = "Active";
        employee.UpdatedAt = DateTime.UtcNow;
        employee.UpdatedBy = actorUserId;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                EmployeeErrorCodes.ConcurrencyConflict,
                "The employee was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            "ActivateEmployee",
            "Employee",
            employee.EmployeeId,
            "Employee reactivated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(await ToResponseAsync(employee, cancellationToken)),
            cancellationToken);

        return OperationResult.Success();
    }

    private async Task<EmployeeResponse> ToResponseAsync(Employee employee, CancellationToken cancellationToken)
    {
        var isCoach = await db.UserRoles
            .Where(link => link.UserId == employee.UserId)
            .Join(db.Roles, link => link.RoleId, role => role.Id, (link, role) => role.Name)
            .AnyAsync(name => name == BusinessRoles.Coach, cancellationToken);

        return new EmployeeResponse
        {
            EmployeeId = employee.EmployeeId,
            EmployeeNumber = employee.EmployeeNumber,
            UserId = employee.UserId,
            FullName = employee.FullName,
            PhoneNumber = employee.PhoneNumber,
            Email = employee.Email,
            Position = employee.Position,
            HireDate = employee.HireDate,
            Status = employee.Status,
            IsCoach = isCoach,
            CoachProfile = new CoachProfileResponse
            {
                Biography = employee.Biography,
                Specialization = employee.Specialization,
                YearsOfExperience = employee.YearsOfExperience,
                Certification = employee.Certification,
                IsPublic = employee.IsPublic,
            },
            CreatedAt = employee.CreatedAt,
            UpdatedAt = employee.UpdatedAt,
        };
    }

    private async Task EnsureRoleExistsAsync(string role)
    {
        if (await roleManager.RoleExistsAsync(role))
        {
            return;
        }

        await roleManager.CreateAsync(new IdentityRole(role));
    }

    private async Task DeleteCreatedUserAsync(ApplicationUser? user)
    {
        if (user is null)
        {
            return;
        }

        var result = await userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            LogOrphanAccount(logger, user.Id);
        }
    }

    private async Task SendPasswordSetupEmailAsync(
        ApplicationUser user,
        string recipient,
        CancellationToken cancellationToken)
    {
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = $"{_passwordReset.ResetUrl}?email={Uri.EscapeDataString(recipient)}&token={Uri.EscapeDataString(token)}";
        var body = "Your employee account is ready. Open this link to choose your password."
            + Environment.NewLine
            + Environment.NewLine
            + link;

        try
        {
            await emailSender.SendAsync(recipient, "Set your Sports Center password", body, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogEmailFailure(logger, exception, recipient);
        }
    }

    private static string? ResolveStaffRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return BusinessRoles.Receptionist;
        }

        var trimmed = role.Trim();
        return AllowedRoles.FirstOrDefault(item => string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeStatus(string status)
    {
        var trimmed = status.Trim();
        return char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
    }

    private static string CreateEmployeeNumber()
        => $"EMP-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();

    private static string CreateRandomPassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%";
        Span<char> buffer = stackalloc char[20];
        for (var index = 0; index < buffer.Length; index++)
        {
            buffer[index] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }

        return string.Concat(new string(buffer), "Aa1!");
    }

    private static bool TryNormalizePhone(string input, out string normalized)
    {
        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 11 && digits.StartsWith("84", StringComparison.Ordinal))
        {
            digits = string.Concat("0", digits.AsSpan(2));
        }

        normalized = digits;
        return digits.Length is 10 or 11 && digits[0] == '0';
    }

    private static string? NormalizeEmail(string? email)
    {
        var trimmed = Trim(email);
        if (trimmed is null)
        {
            return null;
        }

        var normalized = trimmed.ToLowerInvariant();
        return new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(normalized)
            ? normalized
            : null;
    }

    public async Task<Guid?> GetEmployeeIdFromUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        return await db.Employees
            .Where(employee => employee.UserId == userId)
            .Select(employee => employee.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IOrderedQueryable<Employee> ApplySort(
        IQueryable<Employee> employees,
        string? sortBy,
        string? sortDirection)
    {
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "fullname" => descending
                ? employees.OrderByDescending(employee => employee.FullName)
                : employees.OrderBy(employee => employee.FullName),
            "employeenumber" => descending
                ? employees.OrderByDescending(employee => employee.EmployeeNumber)
                : employees.OrderBy(employee => employee.EmployeeNumber),
            _ => descending
                ? employees.OrderByDescending(employee => employee.CreatedAt)
                : employees.OrderBy(employee => employee.CreatedAt),
        };
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not send the employee setup email to {Recipient}.")]
    private static partial void LogEmailFailure(ILogger logger, Exception exception, string recipient);

    [LoggerMessage(Level = LogLevel.Error, Message = "The account {UserId} created for an employee could not be removed.")]
    private static partial void LogOrphanAccount(ILogger logger, string userId);
}
