using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

/// <summary>
/// Chapter 16, section 16.1. Every endpoint is scoped to the signed-in user, including the
/// manager and coach roles: a notification belongs to its recipient only.
/// </summary>
[ApiController]
[Route("api/v1/notifications")]
[Authorize]
public sealed class NotificationsController(
    INotificationService notificationService,
    IEmployeeService employeeService) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NotificationPageResponse>> List(
        [FromQuery] NotificationQuery query,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(query.Type)
            && !NotificationTypes.All.Contains(query.Type.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            return Failure(
                StatusCodes.Status400BadRequest,
                "Notification filter rejected",
                $"Type must be one of: {string.Join(", ", NotificationTypes.All)}.",
                NotificationErrorCodes.FilterInvalid);
        }

        return Ok(await notificationService.ListAsync(query, CurrentUserId, cancellationToken));
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<int>> UnreadCount(CancellationToken cancellationToken)
        => Ok(await notificationService.UnreadCountAsync(CurrentUserId, cancellationToken));

    [HttpPost("{id:guid}/read")]
    public async Task<ActionResult<NotificationActionResult>> MarkRead(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await notificationService.MarkReadAsync(id, CurrentUserId, cancellationToken);
        return result.Succeeded ? Ok(result) : ToProblem(result);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<NotificationActionResult>> SendFromCoach(
        [FromBody] SendCoachNotificationRequest request,
        CancellationToken cancellationToken)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return Failure(
                StatusCodes.Status404NotFound,
                "Coach profile not found",
                "The current user is not an employee.",
                WorkoutPlanErrorCodes.CoachNotAnEmployee);
        }

        var result = await notificationService.SendFromCoachAsync(request, coachId.Value, cancellationToken);
        return result.Succeeded
            ? Ok(result)
            : ToProblem(result);
    }

    [HttpPost("read-all")]
    public async Task<ActionResult<NotificationActionResult>> MarkAllRead(CancellationToken cancellationToken)
    {
        var result = await notificationService.MarkAllReadAsync(CurrentUserId, cancellationToken);
        return result.Succeeded ? Ok(result) : ToProblem(result);
    }

    private ObjectResult ToProblem(NotificationActionResult result)
        => Failure(
            result.ErrorCode == NotificationErrorCodes.NotFound
                ? StatusCodes.Status404NotFound
                : result.ErrorCode == NotificationErrorCodes.Forbidden
                    ? StatusCodes.Status403Forbidden
                    : StatusCodes.Status400BadRequest,
            result.ErrorCode == NotificationErrorCodes.NotFound
                ? "Notification not found"
                : "Notification access denied",
            result.Detail ?? "The notification request failed.",
            result.ErrorCode);
}
