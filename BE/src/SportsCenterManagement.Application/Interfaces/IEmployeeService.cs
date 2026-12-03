using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Employees;

namespace SportsCenterManagement.Application.Interfaces;

public interface IEmployeeService
{
    Task<EmployeePageResponse> SearchAsync(EmployeeQuery query, CancellationToken cancellationToken = default);

    Task<EmployeeResult> GetAsync(
        Guid employeeId,
        string? actorUserId,
        bool isManager,
        CancellationToken cancellationToken = default);

    Task<EmployeeResult> CreateAsync(
        CreateEmployeeRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<EmployeeResult> UpdateAsync(
        Guid employeeId,
        UpdateEmployeeRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<TerminateEmployeeResult> TerminateAsync(
        Guid employeeId,
        TerminateEmployeeRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ActivateAsync(
        Guid employeeId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetEmployeeIdFromUserIdAsync(string userId, CancellationToken cancellationToken = default);
}
