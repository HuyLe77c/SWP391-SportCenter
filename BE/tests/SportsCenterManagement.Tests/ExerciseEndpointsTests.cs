using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Exercises;
using System.Text.Json;
using SportsCenterManagement.Application.Contracts.Sports;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class ExerciseEndpointsTests
{
    private const string ManagerEmail = "exercise-manager@example.test";
    private const string MemberEmail = "exercise-member@example.test";
    private const string CoachEmail = "exercise-coach@example.test";

    [Fact]
    public async Task ManagerCanCreateAnExercise()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Goblet Squat",
            Description = "Leg exercise with a kettlebell held close to the chest.",
            Code = "GO-BLET",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var exercise = await response.Content.ReadFromJsonAsync<ExerciseResponse>();
        Assert.NotNull(exercise);
        Assert.Equal("GO-BLET", exercise.Code);
        Assert.Equal("Goblet Squat", exercise.Name);
        Assert.Equal("Leg exercise with a kettlebell held close to the chest.", exercise.Description);
        Assert.True(exercise.IsActive);
        Assert.NotEqual(Guid.Empty, exercise.ExerciseId);

        var read = await manager.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{exercise.ExerciseId}");
        Assert.NotNull(read);
        Assert.Equal("GO-BLET", read.Code);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var row = await db.Activities.FirstAsync(item => item.ActivityId == exercise.ExerciseId);
        Assert.Equal("Exercise", row.ActivityType);
    }

    [Fact]
    public async Task CreateExerciseGeneratesACodeWhenOmitted()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Bench Press",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var exercise = await response.Content.ReadFromJsonAsync<ExerciseResponse>();
        Assert.NotNull(exercise);
        Assert.Matches("^EX-[0-9A-F]{6}$", exercise.Code);
    }

    [Fact]
    public async Task CreateExerciseRejectsDuplicateCode()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var first = await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "First",
            Code = "DUP-001",
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Second",
            Code = "DUP-001",
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(ExerciseErrorCodes.AlreadyExists, await CodeOfAsync(second));
    }

    [Fact]
    public async Task CreateExerciseRejectsMissingName()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "",
            Code = "X",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateExerciseRejectsTooLongDescription()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Heavy",
            Description = new string('x', 1001),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MemberCanReadExercises()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Deadlift",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        var read = await member.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{created!.ExerciseId}");
        Assert.NotNull(read);
        Assert.Equal("Deadlift", read.Name);
    }

    [Fact]
    public async Task CoachCanReadExercises()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Pull Up",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        var read = await coach.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{created!.ExerciseId}");
        Assert.NotNull(read);
        Assert.Equal("Pull Up", read.Name);
    }

    [Fact]
    public async Task AnonymousRequestIsRejected()
    {
        using var factory = TestApiFactory.Create();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/exercises");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task NonManagerCannotCreateExercise()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Allowed",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        var response = await member.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Not allowed",
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task NonManagerCannotUpdateExercise()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Original",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        var response = await member.PatchAsJsonAsync($"/api/v1/exercises/{created!.ExerciseId}", new UpdateExerciseRequest
        {
            Name = "Changed",
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var still = await manager.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{created.ExerciseId}");
        Assert.NotNull(still);
        Assert.Equal("Original", still.Name);
    }

    [Fact]
    public async Task NonManagerCannotToggleExerciseActiveStatus()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Toggle",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        var response = await member.PostAsync($"/api/v1/exercises/{created!.ExerciseId}/deactivate", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var still = await manager.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{created.ExerciseId}");
        Assert.NotNull(still);
        Assert.True(still.IsActive);
    }

    [Fact]
    public async Task ManagerCanUpdateAnExercise()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = " uninterpreted ",
            Description = "Old description",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        var response = await manager.PatchAsJsonAsync($"/api/v1/exercises/{created!.ExerciseId}", new UpdateExerciseRequest
        {
            Name = " 내림차순으로 ",
            Description = "New description for workout plans.",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ExerciseResponse>();
        Assert.NotNull(updated);
        Assert.Equal("내림차순으로", updated.Name);
        Assert.Equal("New description for workout plans.", updated.Description);

        var read = await manager.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{created.ExerciseId}");
        Assert.NotNull(read);
        Assert.Equal("내림차순으로", read.Name);
    }

    [Fact]
    public async Task UpdateExerciseWritesAuditHistory()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Kettlebell Press",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        await manager.PatchAsJsonAsync($"/api/v1/exercises/{created!.ExerciseId}", new UpdateExerciseRequest
        {
            Description = "Standing overhead press with a kettlebell.",
        });

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var audit = await db.ChangeHistory.SingleAsync(item => item.RecordId == created.ExerciseId && item.Action == "UpdateExercise");
        Assert.Equal("Exercise", audit.RecordType);
        Assert.Contains("\"Name\":\"Kettlebell Press\"", audit.BeforeJson);
        Assert.Contains("Standing overhead press with a kettlebell.", audit.AfterJson);
    }

    [Fact]
    public async Task ManagerCanActivateAndDeactivateAnExercise()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Paused Move",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        var deactivated = await manager.PostAsync($"/api/v1/exercises/{created!.ExerciseId}/deactivate", null);
        Assert.Equal(HttpStatusCode.NoContent, deactivated.StatusCode);

        var read = await manager.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{created.ExerciseId}");
        Assert.NotNull(read);
        Assert.False(read.IsActive);

        var reactivated = await manager.PostAsync($"/api/v1/exercises/{created.ExerciseId}/activate", null);
        Assert.Equal(HttpStatusCode.NoContent, reactivated.StatusCode);

        read = await manager.GetFromJsonAsync<ExerciseResponse>($"/api/v1/exercises/{created.ExerciseId}");
        Assert.NotNull(read);
        Assert.True(read.IsActive);
    }

    [Fact]
    public async Task DeactivatingAnExerciseWritesAuditHistory()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var created = await (await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest
        {
            Name = "Archived Move",
        })).Content.ReadFromJsonAsync<ExerciseResponse>();

        await manager.PostAsync($"/api/v1/exercises/{created!.ExerciseId}/deactivate", null);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var audit = await db.ChangeHistory.SingleAsync(item => item.RecordId == created.ExerciseId && item.Action == "DeactivateExercise");
        Assert.Equal("Exercise", audit.RecordType);
        Assert.Contains("\"IsActive\":false", audit.AfterJson);
    }

    [Fact]
    public async Task UnknownExerciseReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.GetAsync($"/api/v1/exercises/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ExerciseErrorCodes.NotFound, await CodeOfAsync(response));
    }

    [Fact]
    public async Task UpdatingAnUnknownExerciseReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.PatchAsJsonAsync($"/api/v1/exercises/{Guid.NewGuid()}", new UpdateExerciseRequest
        {
            Name = "Missing",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ExerciseErrorCodes.NotFound, await CodeOfAsync(response));
    }

    [Fact]
    public async Task ActivatingOrDeactivatingAnUnknownExerciseReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var activate = await manager.PostAsync($"/api/v1/exercises/{Guid.NewGuid()}/activate", null);
        var deactivate = await manager.PostAsync($"/api/v1/exercises/{Guid.NewGuid()}/deactivate", null);

        Assert.Equal(HttpStatusCode.NotFound, activate.StatusCode);
        Assert.Equal(ExerciseErrorCodes.NotFound, await CodeOfAsync(activate));
        Assert.Equal(HttpStatusCode.NotFound, deactivate.StatusCode);
        Assert.Equal(ExerciseErrorCodes.NotFound, await CodeOfAsync(deactivate));
    }

    [Fact]
    public async Task SearchReturnsPaginatedExercises()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest { Name = "Alpha" });
        await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest { Name = "Beta" });
        await manager.PostAsJsonAsync("/api/v1/exercises", new CreateExerciseRequest { Name = "Gamma" });

        var response = await manager.GetFromJsonAsync<ExercisePageResponse>("/api/v1/exercises?page=1&pageSize=2");
        Assert.NotNull(response);
        Assert.Equal(2, response.Items.Count);
        Assert.Equal(3, response.TotalCount);
        Assert.Equal(2, response.TotalPages);
    }

    private static async Task<string> CodeOfAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        if (root.TryGetProperty("code", out var code) && code.ValueKind is not JsonValueKind.Null)
            return code.GetString()!;
        if (root.TryGetProperty("extensions", out var extensions)
            && extensions.TryGetProperty("code", out var code2)
            && code2.ValueKind is not JsonValueKind.Null)
            return code2.GetString()!;
        throw new InvalidOperationException("No problem details returned.");
    }
}
