namespace SportsCenterManagement.Domain.Authorization;

public static class BusinessRoles
{
    public const string CenterManager = "CenterManager";
    public const string Coach = "Coach";
    public const string Member = "Member";
    public const string Receptionist = "Receptionist";

    public static readonly string[] All = [CenterManager, Coach, Member, Receptionist];
}
