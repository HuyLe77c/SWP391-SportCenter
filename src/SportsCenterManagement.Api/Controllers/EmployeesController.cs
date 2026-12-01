using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/employees")]
[Authorize]
public sealed class EmployeesController(IEmployeeService employeeService) : ApiControllerBase
{
    private bool IsManager => User.IsInRole(BusinessRoles.CenterManager);

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.EmployeeAdministration)]
    public async Task<ActionResult<EmployeePageResponse>> Search(
        [FromQuery] EmployeeQuery query,
        CancellationToken cancellationToken)
        => Ok(await employeeService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EmployeeResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await employeeService.GetAsync(id, CurrentUserId, IsManager, cancellationToken);
        return result.Succeeded ? Ok(result.Employee) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.EmployeeAdministration)]
    public async Task<ActionResult<EmployeeResponse>> Create(
        [FromBody] CreateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await employeeService.CreateAsync(request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Employee!.EmployeeId }, result.Employee)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeAdministration)]
    public async Task<ActionResult<EmployeeResponse>> Update(
        Guid id,
        [FromBody] UpdateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await employeeService.UpdateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Employee) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/terminate")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeAdministration)]
    public async Task<ActionResult<TerminateEmployeeResponse>> Terminate(
        Guid id,
        [FromBody] TerminateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await employeeService.TerminateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        if (!result.Succeeded)
        {
            return ToProblem(result.ErrorCode, result.Detail);
        }

        return Ok(result.Response);
    }

    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeAdministration)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await employeeService.ActivateAsync(id, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Employee operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        EmployeeErrorCodes.NotFound => StatusCodes.Status404NotFound,
        EmployeeErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        EmployeeErrorCodes.AlreadyExists => StatusCodes.Status409Conflict,
        EmployeeErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
