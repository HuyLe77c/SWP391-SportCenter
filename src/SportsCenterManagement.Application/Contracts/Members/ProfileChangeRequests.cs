using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Members;

public sealed class RequestProfileChange : IValidatableObject
{
    [StringLength(150,MinimumLength=1)] public string? FullName{get;init;}
    public DateOnly? DateOfBirth{get;init;}
    [EmailAddress,StringLength(256)] public string? Email{get;init;}
    [StringLength(20)] public string? PhoneNumber{get;init;}
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if(FullName is null&&DateOfBirth is null&&Email is null&&PhoneNumber is null)
            yield return new ValidationResult("At least one profile field is required.");
        if(DateOfBirth>DateOnly.FromDateTime(DateTime.UtcNow))
            yield return new ValidationResult("DateOfBirth cannot be in the future.",[nameof(DateOfBirth)]);
    }
}

public sealed class ConfirmProfileChange
{
    [Required,StringLength(64)] public string Code{get;init;}="";
}
