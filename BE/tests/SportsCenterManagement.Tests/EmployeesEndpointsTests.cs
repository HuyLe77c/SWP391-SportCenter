using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class EmployeesEndpointsTests
{
    private const string ManagerEmail = "employee-manager@example.test";
    private const string ReceptionistEmail = "employee-receptionist@example.test";
    private const string CoachEmail = "employee-coach@example.test";

    [Fact]
    public async Task ManagerCreatesCoachAndReadsItBack()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var created = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Coach Nguyen",
            phoneNumber = "0901234567",
            email = CoachEmail,
            position = "Coach",
            role = "Coach",
            coachProfile = new { specialization = "Powerlifting", yearsOfExperience = 4, isPublic = true },
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var employee = await created.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(employee);
        Assert.StartsWith("EMP-", employee.EmployeeNumber);
        Assert.True(employee.IsCoach);
        Assert.Equal("Powerlifting", employee.CoachProfile.Specialization);

        var fetched = await manager.GetFromJsonAsync<EmployeeResponse>(
            $"/api/v1/employees/{employee.EmployeeId}");
        Assert.Equal(employee.EmployeeId, fetched!.EmployeeId);

        // NOTI-001: the new account is told about itself, with the employee as the linked object.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var accountCreated = await db.Messages.AsNoTracking().SingleAsync(row =>
            row.MessageType == "Notification" && row.Category == NotificationTypes.AccountCreated);
        Assert.Equal(employee.UserId, accountCreated.RecipientUserId);
        Assert.Equal("Employee", accountCreated.RelatedType);
        Assert.Equal(employee.EmployeeId, accountCreated.RelatedId);
        Assert.False(accountCreated.IsRead);
    }

    [Fact]
    public async Task OnlyManagersManageEmployees()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ReceptionistEmail, "Receptionist");
        await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var anonymous = factory.CreateClient();
        using var receptionist = await TestApiFactory.ClientForAsync(factory, ReceptionistEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var anonymousResponse = await anonymous.GetAsync("/api/v1/employees");
        var receptionistList = await receptionist.GetAsync("/api/v1/employees");
        var coachCreate = await coach.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Self Made",
            phoneNumber = "0909999999",
            email = "self@example.test",
            position = "Coach",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receptionistList.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, coachCreate.StatusCode);
    }

    [Fact]
    public async Task DuplicateEmailAndInvalidRoleAreRejected()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var duplicateEmail = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Duplicate",
            phoneNumber = "0901111111",
            email = CoachEmail,
            position = "Coach",
        });
        var invalidRole = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Bad Role",
            phoneNumber = "0902222222",
            email = "bad-role@example.test",
            position = "Coach",
            role = "Administrator",
        });

        Assert.Equal(HttpStatusCode.Conflict, duplicateEmail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRole.StatusCode);
    }

    [Fact]
    public async Task TerminateReturnsFutureAssignmentsAndActivateRestoresStatus()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        var created = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Coach To Leave",
            phoneNumber = "0903333333",
            email = "leaving@example.test",
            position = "Coach",
            role = "Coach",
        });
        var employee = await created.Content.ReadFromJsonAsync<EmployeeResponse>();

        var terminated = await manager.PostAsJsonAsync(
            $"/api/v1/employees/{employee!.EmployeeId}/terminate",
            new { status = "Inactive", reason = "End of contract" });
        var body = await terminated.Content.ReadFromJsonAsync<TerminateEmployeeResponse>();
        var activate = await manager.PostAsync($"/api/v1/employees/{employee.EmployeeId}/activate", null);
        var fetched = await manager.GetFromJsonAsync<EmployeeResponse>($"/api/v1/employees/{employee.EmployeeId}");

        Assert.Equal(HttpStatusCode.OK, terminated.StatusCode);
        Assert.Equal("Inactive", body!.Status);
        Assert.Empty(body.FutureClassSessions);
        Assert.Empty(body.FuturePtSessions);
        Assert.Equal(HttpStatusCode.NoContent, activate.StatusCode);
        Assert.Equal("Active", fetched!.Status);
    }

    [Fact]
    public async Task EmployeeReadsOwnProfileOnly()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, "coach-own@example.test", "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var created = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Coach Own",
            phoneNumber = "0904444444",
            email = "coach-own@example.test",
            position = "Coach",
            role = "Coach",
            userId = coachUser.Id,
        });
        var own = await created.Content.ReadFromJsonAsync<EmployeeResponse>();
        var other = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Coach Other",
            phoneNumber = "0905555555",
            email = "coach-other@example.test",
            position = "Coach",
            role = "Coach",
        });
        var foreign = await other.Content.ReadFromJsonAsync<EmployeeResponse>();

        using var coach = await TestApiFactory.ClientForAsync(factory, "coach-own@example.test", TestApiFactory.Password);
        var ownResponse = await coach.GetAsync($"/api/v1/employees/{own!.EmployeeId}");
        var foreignResponse = await coach.GetAsync($"/api/v1/employees/{foreign!.EmployeeId}");
        var listResponse = await coach.GetAsync("/api/v1/employees");

        Assert.Equal(HttpStatusCode.OK, ownResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);
    }

    [Fact]
    public async Task InvalidPageSizeReturnsValidationProblem()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.GetAsync("/api/v1/employees?pageSize=1000");
        var unknown = await manager.GetAsync($"/api/v1/employees/{Guid.NewGuid()}");
        using var document = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(EmployeeErrorCodes.NotFound, document.RootElement.GetProperty("code").GetString());
    }
}
