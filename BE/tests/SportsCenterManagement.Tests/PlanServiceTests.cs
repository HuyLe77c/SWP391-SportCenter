using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Plans;

namespace SportsCenterManagement.Tests;

public sealed class PlanServiceTests
{
    [Fact]
    public async Task CreateGeneratesCodeAndStoresBenefits()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IPlanService>();

        var result = await service.CreateAsync(
            new CreatePlanRequest
            {
                Name = "Monthly Unlimited",
                Price = 800000m,
                DurationValue = 1,
                DurationUnit = "Month",
                Benefits =
                [
                    new BenefitDefinition { Type = "GroupClass", IsUnlimited = true },
                    new BenefitDefinition { Type = "PersonalTraining", Value = 4, Unit = "session" },
                ],
            },
            "manager-id",
            null);

        Assert.True(result.Succeeded);
        Assert.StartsWith("PLAN-", result.Plan!.Code);
        Assert.Equal(2, result.Plan.Benefits.Count);
        Assert.True(result.Plan.IsActive);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var audit = await db.ChangeHistory.SingleAsync();
        Assert.Equal("CreatePlan", audit.Action);
        Assert.Equal(result.Plan.PlanId, audit.RecordId);
    }

    [Fact]
    public async Task ManagerCanChangeTierWithoutChangingPriceOrGymAccess()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IPlanService>();
        var created = await service.CreateAsync(new CreatePlanRequest
        {
            Name = "Basic", Priority = 3, Price = 100000m, DurationValue = 1, DurationUnit = "Year",
            Benefits = [new BenefitDefinition { Type = "GymAccess", IsUnlimited = true }],
        }, "manager-id", null);
        Assert.Equal(3, created.Plan!.Priority);
        var updated = await service.UpdateAsync(created.Plan.PlanId,
            new UpdatePlanRequest { Priority = 1 }, "manager-id", null);
        Assert.True(updated.Succeeded);
        var saved = (await service.GetAsync(created.Plan.PlanId)).Plan!;
        Assert.Equal(1, saved.Priority);
        Assert.Equal(100000m, saved.Price);
        Assert.Equal("GymAccess", Assert.Single(saved.Benefits).Type);
    }

    [Fact]
    public async Task CreateRejectsDuplicateCode()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IPlanService>();
        var request = new CreatePlanRequest
        {
            Code = "MONTHLY",
            Name = "Monthly",
            Price = 500000m,
            DurationValue = 1,
            DurationUnit = "Month",
        };
        Assert.True((await service.CreateAsync(request, "manager-id", null)).Succeeded);

        var duplicate = await service.CreateAsync(request, "manager-id", null);

        Assert.False(duplicate.Succeeded);
        Assert.Equal(MembershipErrorCodes.PlanCodeExists, duplicate.ErrorCode);
    }

    [Fact]
    public async Task CreateRejectsInvalidDurationUnitAndBenefits()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IPlanService>();

        var unit = await service.CreateAsync(
            new CreatePlanRequest
            {
                Name = "Weekly",
                Price = 100000m,
                DurationValue = 1,
                DurationUnit = "Week",
            },
            "manager-id",
            null);

        var benefit = await service.CreateAsync(
            new CreatePlanRequest
            {
                Name = "Bad Benefit",
                Price = 100000m,
                DurationValue = 1,
                DurationUnit = "Month",
                Benefits = [new BenefitDefinition { Type = "Massage" }],
            },
            "manager-id",
            null);

        Assert.Equal(MembershipErrorCodes.ValidationError, unit.ErrorCode);
        Assert.Equal(MembershipErrorCodes.ValidationError, benefit.ErrorCode);
    }

    [Fact]
    public async Task CreateRejectsInvalidEffectiveWindow()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IPlanService>();
        var from = DateTime.UtcNow.AddDays(1);

        var result = await service.CreateAsync(
            new CreatePlanRequest
            {
                Name = "Future",
                Price = 100000m,
                DurationValue = 1,
                DurationUnit = "Month",
                EffectiveFrom = from,
                EffectiveTo = from.AddDays(-1),
            },
            "manager-id",
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MembershipErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task SearchFiltersByActiveState()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IPlanService>();
        var active = await service.CreateAsync(
            new CreatePlanRequest
            {
                Name = "Active plan",
                Price = 100000m,
                DurationValue = 1,
                DurationUnit = "Day",
            },
            "manager-id",
            null);
        await service.CreateAsync(
            new CreatePlanRequest
            {
                Name = "Draft plan",
                Price = 100000m,
                DurationValue = 1,
                DurationUnit = "Day",
                IsActive = false,
            },
            "manager-id",
            null);

        var onlyActive = await service.SearchAsync(new PlanQuery { IsActive = true });

        Assert.Equal(1, onlyActive.TotalCount);
        Assert.Equal(active.Plan!.PlanId, Assert.Single(onlyActive.Items).PlanId);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services.AddScoped<AuditWriter>();
        services.AddScoped<IPlanService, PlanService>();
        return services.BuildServiceProvider();
    }
}
