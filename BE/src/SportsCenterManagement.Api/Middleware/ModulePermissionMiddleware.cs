using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using SportsCenterManagement.Application.Contracts.Roles;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Middleware;

/// <summary>
/// Enforces the manager-configured role matrix (chapter 13.2). Endpoint policies still decide
/// which roles may call a route at all; this middleware adds the module check on top, so hiding a
/// module from a role in the matrix also blocks its API. The centre manager always passes.
/// </summary>
public sealed partial class ModulePermissionMiddleware(
    RequestDelegate next,
    ILogger<ModulePermissionMiddleware> logger)
{
    private static readonly Dictionary<string, string> ControllerModules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Members"] = RolePermissionModules.Members,
        ["Employees"] = RolePermissionModules.Members,
        ["Users"] = RolePermissionModules.Members,
        ["Plans"] = RolePermissionModules.Packages,
        ["Memberships"] = RolePermissionModules.Packages,
        ["MembershipPurchases"] = RolePermissionModules.Payments,
        ["Classes"] = RolePermissionModules.Classes,
        ["ClassSessions"] = RolePermissionModules.Classes,
        ["Sports"] = RolePermissionModules.Classes,
        ["Exercises"] = RolePermissionModules.Classes,
        ["Payments"] = RolePermissionModules.Payments,
        ["Orders"] = RolePermissionModules.Payments,
        ["Receipts"] = RolePermissionModules.Payments,
        ["Reports"] = RolePermissionModules.Reports,
        ["AuditLogs"] = RolePermissionModules.Audit,
        ["Roles"] = RolePermissionModules.Roles,
        ["Bookings"] = RolePermissionModules.Operations,
        ["CheckIns"] = RolePermissionModules.Operations,
        ["Attendance"] = RolePermissionModules.Operations,
        ["PtSessions"] = RolePermissionModules.Operations,
        ["WorkoutPlans"] = RolePermissionModules.CoachWorkspace,
        ["WorkoutResults"] = RolePermissionModules.CoachWorkspace,
        ["Rooms"] = RolePermissionModules.Classes,
    };

    public async Task InvokeAsync(HttpContext context, IRolePermissionService rolePermissions)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var descriptor = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (descriptor is null)
        {
            await next(context);
            return;
        }

        var module = ResolveModule(descriptor, context);
        if (module is null)
        {
            await next(context);
            return;
        }

        var action = context.Request.Method switch
        {
            "GET" or "HEAD" => "view",
            "POST" => "create",
            "PUT" or "PATCH" => "edit",
            "DELETE" => "delete",
            _ => null,
        };

        if (action is null)
        {
            await next(context);
            return;
        }

        var roles = BusinessRoles.All
            .Where(role => context.User.IsInRole(role))
            .ToList();

        if (roles.Count == 0)
        {
            await next(context);
            return;
        }

        if (await rolePermissions.IsAllowedAsync(roles, module, action, context.RequestAborted))
        {
            await next(context);
            return;
        }

        LogDenied(logger, roles.Count, action, module);

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Module access denied",
                Detail = $"Vai trò hiện tại không được phép {action} phân hệ {module}.",
                Extensions = { ["code"] = RolePermissionErrorCodes.ModuleForbidden },
            },
            context.RequestAborted);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Module permission denied: role count {RoleCount} may not {Action} module {Module}.")]
    private static partial void LogDenied(ILogger logger, int roleCount, string action, string module);

    private static string? ResolveModule(ControllerActionDescriptor descriptor, HttpContext context)
    {
        var controller = descriptor.ControllerName;
        var path = context.Request.Path;

        // Everyone signed in keeps reading their own permissions and notifications.
        if (controller is "Auth" or "Notifications" or "Diagnostics" or "SupportRequests")
        {
            return null;
        }

        if (context.User.IsInRole(BusinessRoles.Member)
            && context.Request.Method is "GET" or "HEAD"
            && (controller is "WorkoutPlans" or "WorkoutResults"
                || (controller == "Members" && path.Value?.Contains("/history", StringComparison.OrdinalIgnoreCase) == true)))
        {
            return null;
        }

        // Signing out every session of one's own account is self-service.
        if (controller == "Users"
            && path.Value?.EndsWith("/revoke-sessions", StringComparison.OrdinalIgnoreCase) == true)
        {
            return null;
        }

        if (controller == "Roles")
        {
            return path.Value?.EndsWith("/permissions/me", StringComparison.OrdinalIgnoreCase) == true
                ? null
                : RolePermissionModules.Roles;
        }

        if (controller == "Ai")
        {
            // A member's own assistant is self-service; only the coach
            // recommendation route belongs to the coach workspace.
            return path.Value?.EndsWith("/workout-recommendation", StringComparison.OrdinalIgnoreCase) == true
                ? RolePermissionModules.CoachWorkspace
                : null;
        }

        if (controller == "Coaches")
        {
            // The public coach directory stays open; only the coach workspace is gated.
            return path.Value?.EndsWith("/me/students", StringComparison.OrdinalIgnoreCase) == true
                ? RolePermissionModules.CoachWorkspace
                : null;
        }

        return ControllerModules.GetValueOrDefault(controller);
    }
}
