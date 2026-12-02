namespace SportsCenterManagement.Application.Contracts.Workout;

public static class WorkoutPlanErrorCodes
{
    public const string NotFound = "WORKOUT_PLAN_NOT_FOUND";
    public const string CoachNotAnEmployee = "COACH_NOT_AN_EMPLOYEE";
    public const string MemberNotFound = "MEMBER_NOT_FOUND";
    public const string CoachNotFound = "COACH_NOT_FOUND";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string Archived = "WORKOUT_PLAN_ARCHIVED";
    public const string StatusTransitionInvalid = "WORKOUT_PLAN_STATUS_TRANSITION_INVALID";
    public const string ValidationError = "VALIDATION_ERROR";
}
