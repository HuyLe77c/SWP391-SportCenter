using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected string? CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

    protected bool IsCenterManager => User.IsInRole(BusinessRoles.CenterManager);

    protected bool IsStaff => IsCenterManager || User.IsInRole(BusinessRoles.Receptionist);

    protected bool IsCoach => User.IsInRole(BusinessRoles.Coach);

    protected ObjectResult Failure(int statusCode, string title, string detail, string? code)
        => Problem(
            statusCode: statusCode,
            title: title,
            detail: detail,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
