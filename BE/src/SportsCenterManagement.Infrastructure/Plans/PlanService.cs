using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Plans;

public sealed class PlanService(SportsCenterDbContext db, AuditWriter auditWriter) : IPlanService
{
    private static readonly string[] AllowedUnits = ["Day", "Month", "Year"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PlanPageResponse> SearchAsync(
        PlanQuery query,
        CancellationToken cancellationToken = default)
    {
        var plans = db.Plans.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            plans = plans.Where(plan => plan.Name.Contains(term) || plan.Code.Contains(term));
        }

        if (query.IsActive is { } isActive)
        {
            plans = plans.Where(plan => plan.IsActive == isActive);
        }

        var totalCount = await plans.CountAsync(cancellationToken);
        var items = await ApplySort(plans, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PlanPageResponse
        {
            Items = items.Select(ToResponse).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<PlanResult> GetAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        var plan = await db.Plans
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.PlanId == planId, cancellationToken);

        return plan is null
            ? PlanResult.Failure(MembershipErrorCodes.PlanNotFound, "The plan was not found.")
            : PlanResult.Success(ToResponse(plan));
    }

    public async Task<PlanResult> CreateAsync(
        CreatePlanRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return PlanResult.Failure(MembershipErrorCodes.ValidationError, "Name is required.");
        }

        var unit = NormalizeUnit(request.DurationUnit);
        if (unit is null)
        {
            return PlanResult.Failure(
                MembershipErrorCodes.ValidationError,
                "DurationUnit must be Day, Month or Year.");
        }

        if (request.Price < 0 || request.DurationValue <= 0)
        {
            return PlanResult.Failure(
                MembershipErrorCodes.ValidationError,
                "Price must be zero or positive and DurationValue must be positive.");
        }

        if (!TryValidateBenefits(request.Benefits, out var benefitsJson, out var benefitsDetail))
        {
            return PlanResult.Failure(MembershipErrorCodes.ValidationError, benefitsDetail);
        }

        if (!ValidateWindow(request.EffectiveFrom, request.EffectiveTo, out var windowDetail))
        {
            return PlanResult.Failure(MembershipErrorCodes.ValidationError, windowDetail);
        }

        string? code;
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            code = $"PLAN-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();
        }
        else
        {
            code = NormalizeCode(request.Code);
            if (code is null)
            {
                return PlanResult.Failure(
                    MembershipErrorCodes.ValidationError,
                    "Code must contain only letters, digits and dashes.");
            }
        }
        if (await db.Plans.AnyAsync(plan => plan.Code == code, cancellationToken))
        {
            return PlanResult.Failure(MembershipErrorCodes.PlanCodeExists, "The plan code is already used.");
        }

        var plan = new Plan
        {
            Code = code,
            Name = name,
            Description = Trim(request.Description),
            Price = request.Price,
            Priority = request.Priority,
            DurationValue = request.DurationValue,
            DurationUnit = unit,
            BenefitsJson = benefitsJson,
            IsActive = request.IsActive,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorUserId,
        };

        db.Plans.Add(plan);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return PlanResult.Failure(MembershipErrorCodes.PlanCodeExists, "The plan code is already used.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreatePlan",
            "Plan",
            plan.PlanId,
            "Membership plan created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(ToResponse(plan), JsonOptions),
            cancellationToken);

        return PlanResult.Success(ToResponse(plan));
    }

    public async Task<PlanResult> UpdateAsync(
        Guid planId,
        UpdatePlanRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var plan = await db.Plans.FirstOrDefaultAsync(item => item.PlanId == planId, cancellationToken);
        if (plan is null)
        {
            return PlanResult.Failure(MembershipErrorCodes.PlanNotFound, "The plan was not found.");
        }

        string? unit = null;
        if (request.DurationUnit is not null)
        {
            unit = NormalizeUnit(request.DurationUnit);
            if (unit is null)
            {
                return PlanResult.Failure(
                    MembershipErrorCodes.ValidationError,
                    "DurationUnit must be Day, Month or Year.");
            }
        }

        if (request.Price is < 0 || request.DurationValue is <= 0)
        {
            return PlanResult.Failure(
                MembershipErrorCodes.ValidationError,
                "Price must be zero or positive and DurationValue must be positive.");
        }

        string? benefitsJson = null;
        if (request.Benefits is not null)
        {
            if (!TryValidateBenefits(request.Benefits, out var serialized, out var benefitsDetail))
            {
                return PlanResult.Failure(MembershipErrorCodes.ValidationError, benefitsDetail);
            }

            benefitsJson = serialized;
        }

        if (!ValidateWindow(request.EffectiveFrom, request.EffectiveTo, out var windowDetail))
        {
            return PlanResult.Failure(MembershipErrorCodes.ValidationError, windowDetail);
        }

        var before = JsonSerializer.Serialize(ToResponse(plan), JsonOptions);
        var changed = false;

        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (name.Length == 0)
            {
                return PlanResult.Failure(MembershipErrorCodes.ValidationError, "Name is required.");
            }

            plan.Name = name;
            changed = true;
        }

        if (request.Description is not null)
        {
            plan.Description = Trim(request.Description);
            changed = true;
        }

        if (request.Priority is { } priority)
        {
            plan.Priority = priority;
            changed = true;
        }

        if (request.Price is not null)
        {
            plan.Price = request.Price.Value;
            changed = true;
        }

        if (request.DurationValue is not null)
        {
            plan.DurationValue = request.DurationValue.Value;
            changed = true;
        }

        if (unit is not null)
        {
            plan.DurationUnit = unit;
            changed = true;
        }

        if (benefitsJson is not null)
        {
            plan.BenefitsJson = benefitsJson;
            changed = true;
        }

        if (request.EffectiveFrom is not null)
        {
            plan.EffectiveFrom = request.EffectiveFrom;
            changed = true;
        }

        if (request.EffectiveTo is not null)
        {
            plan.EffectiveTo = request.EffectiveTo;
            changed = true;
        }

        if (request.IsActive is not null)
        {
            plan.IsActive = request.IsActive.Value;
            changed = true;
        }

        if (!changed)
        {
            return PlanResult.Success(ToResponse(plan));
        }

        if (plan.EffectiveFrom is { } from && plan.EffectiveTo is { } to && to <= from)
        {
            return PlanResult.Failure(
                MembershipErrorCodes.ValidationError,
                "EffectiveTo must be later than EffectiveFrom.");
        }

        plan.UpdatedAt = DateTime.UtcNow;
        plan.UpdatedBy = actorUserId;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PlanResult.Failure(
                MembershipErrorCodes.ConcurrencyConflict,
                "The plan was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdatePlan",
            "Plan",
            plan.PlanId,
            "Membership plan updated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(ToResponse(plan), JsonOptions),
            cancellationToken);

        return PlanResult.Success(ToResponse(plan));
    }

    private static bool TryValidateBenefits(
        IReadOnlyCollection<BenefitDefinition> benefits,
        out string json,
        out string detail)
    {
        foreach (var benefit in benefits)
        {
            if (!BenefitDefinition.IsAllowedType(benefit.Type))
            {
                json = "[]";
                detail = $"Benefit type '{benefit.Type}' is not supported.";
                return false;
            }

            if (benefit.WeeklyLimit is not null && (benefit.WeeklyLimit is < 1 or > 10000 ||
                benefit.IsUnlimited || !string.Equals(benefit.Type, "GroupClass", StringComparison.OrdinalIgnoreCase)))
            {
                json = "[]";
                detail = "WeeklyLimit requires a limited GroupClass benefit and a positive limit.";
                return false;
            }

            if (!benefit.IsUnlimited && benefit.Value is < 0)
            {
                json = "[]";
                detail = "Benefit value must be zero or positive.";
                return false;
            }
        }

        json = JsonSerializer.Serialize(benefits, JsonOptions);
        detail = string.Empty;
        return true;
    }

    private static bool ValidateWindow(DateTime? from, DateTime? to, out string detail)
    {
        detail = string.Empty;
        if (from is { } start && to is { } end && end <= start)
        {
            detail = "EffectiveTo must be later than EffectiveFrom.";
            return false;
        }

        return true;
    }

    private static string? NormalizeUnit(string unit)
    {
        var trimmed = unit.Trim();
        return AllowedUnits.FirstOrDefault(item => string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    private static string? NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var normalized = code.Trim().ToUpperInvariant();
        return normalized.Length is >= 2 and <= 30 && normalized.All(character =>
            char.IsAsciiLetterOrDigit(character) || character == '-')
            ? normalized
            : null;
    }

    private static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IOrderedQueryable<Plan> ApplySort(
        IQueryable<Plan> plans,
        string? sortBy,
        string? sortDirection)
    {
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "name" => descending
                ? plans.OrderByDescending(plan => plan.Name)
                : plans.OrderBy(plan => plan.Name),
            "price" => descending
                ? plans.OrderByDescending(plan => plan.Price)
                : plans.OrderBy(plan => plan.Price),
            _ => descending
                ? plans.OrderByDescending(plan => plan.CreatedAt)
                : plans.OrderBy(plan => plan.CreatedAt),
        };
    }

    private static PlanResponse ToResponse(Plan plan) => new()
    {
        PlanId = plan.PlanId,
        Code = plan.Code,
        Name = plan.Name,
        Description = plan.Description,
        Price = plan.Price,
        Priority = plan.Priority,
        DurationValue = plan.DurationValue,
        DurationUnit = plan.DurationUnit,
        Benefits = ParseBenefits(plan.BenefitsJson),
        IsActive = plan.IsActive,
        EffectiveFrom = plan.EffectiveFrom,
        EffectiveTo = plan.EffectiveTo,
        CreatedAt = plan.CreatedAt,
        UpdatedAt = plan.UpdatedAt,
    };

    internal static IReadOnlyCollection<BenefitDefinition> ParseBenefits(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<BenefitDefinition>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
