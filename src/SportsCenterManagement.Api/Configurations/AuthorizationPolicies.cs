namespace SportsCenterManagement.Api.Configurations;

public static class AuthorizationPolicies
{
    public const string AccountAdministration = "AccountAdministration";
    public const string MemberAdministration = "MemberAdministration";
    public const string MemberBlocking = "MemberBlocking";
    public const string EmployeeAdministration = "EmployeeAdministration";
    public const string MembershipAdministration = "MembershipAdministration";
    public const string PlanAdministration = "PlanAdministration";
    public const string ScheduleAdministration = "ScheduleAdministration";
    public const string ExerciseAdministration = "ExerciseAdministration";
    public const string WorkoutPlanAdministration = "WorkoutPlanAdministration";
    public const string PaymentOperations = "PaymentOperations";
    public const string ReportAccess = "ReportAccess";
    public const string CoachReportAccess = "CoachReportAccess";
    public const string SupportRequestStaff = "SupportRequestStaff";
    public const string AuditLogRead = "AuditLogRead";
    public const string FrontDeskOperations = "FrontDeskOperations";
}
