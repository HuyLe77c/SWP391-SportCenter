namespace SportsCenterManagement.Application.Contracts.Attendance;

public static class AttendanceStatus
{
    public const string Present = "Present";
    public const string Absent = "Absent";
    public const string Late = "Late";
    public const string Excused = "Excused";
    public const string NoShow = "NoShow";

    private static readonly string[] All =
        [Present, Absent, Late, Excused, NoShow];

    /// <summary>
    /// Maps a caller-supplied status to the stored value, or returns null when it is not
    /// one of the five statuses allowed by the schema check constraint.
    /// </summary>
    public static string? Normalize(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        var trimmed = status.Trim();
        return All.FirstOrDefault(item => string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));
    }
}
