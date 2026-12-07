using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Payments;

internal sealed record CashReceiver(Employee? Employee, bool Forbidden)
{
    public static async Task<CashReceiver> ResolveAsync(
        SportsCenterDbContext db, Guid? requestedEmployeeId, string? actorUserId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
            return new CashReceiver(null, true);

        var employee = await db.Employees.AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserId == actorUserId && item.Status == "Active", cancellationToken);
        if (requestedEmployeeId is { } requested && requested != employee?.EmployeeId)
            return new CashReceiver(null, true);

        return new CashReceiver(employee, false);
    }
}
