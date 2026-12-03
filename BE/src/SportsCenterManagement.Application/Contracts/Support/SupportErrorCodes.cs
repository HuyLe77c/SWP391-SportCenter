namespace SportsCenterManagement.Application.Contracts.Support;

public static class SupportErrorCodes
{
    public const string ValidationError = "SUPPORT_VALIDATION_ERROR";
    public const string Forbidden = "SUPPORT_FORBIDDEN";
    public const string NotFound = "SUPPORT_REQUEST_NOT_FOUND";
    public const string StatusInvalid = "SUPPORT_STATUS_INVALID";
    public const string AssigneeNotFound = "SUPPORT_ASSIGNEE_NOT_FOUND";
    public const string RequestClosed = "SUPPORT_REQUEST_CLOSED";
    public const string RelatedResourceInvalid = "SUPPORT_RELATED_RESOURCE_INVALID";
    public const string ConcurrencyConflict = "SUPPORT_CONCURRENCY_CONFLICT";
}
