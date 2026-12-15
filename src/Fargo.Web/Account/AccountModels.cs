using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.Account;

/// <summary>
/// The signed-in user as the account page shows them.
/// </summary>
/// <param name="PasswordChangeRequiredAt">When the password has to change, or <see langword="null"/> when none is due.</param>
/// <param name="PermissionCount">How many permissions the user holds, those of their groups included.</param>
/// <param name="PartitionCount">How many partitions the user can reach, descendants included.</param>
public sealed record UserProfile(
    Guid Guid,
    string Username,
    string? FirstName,
    string? LastName,
    string? Description,
    bool IsAdmin,
    DateTimeOffset? PasswordChangeRequiredAt,
    int PermissionCount,
    int PartitionCount)
{
    public string? FullName
        => string.Join(' ', new[] { FirstName, LastName }.Where(n => !string.IsNullOrWhiteSpace(n))) is { Length: > 0 } name
            ? name
            : null;
}

/// <summary>
/// The password rules of the API, so a form can refuse a password before sending it.
/// </summary>
public static class PasswordRules
{
    public const int MinLength = 9;

    public const int MaxLength = 512;

    public const string Summary = "9 to 512 characters, no spaces, with at least one letter, one digit and one special character.";

    /// <returns>What is wrong with the password, or <see langword="null"/> when it is valid.</returns>
    public static string? Check(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return "The new password is required.";
        }

        if (password.Length < MinLength || password.Length > MaxLength)
        {
            return $"The password must have between {MinLength} and {MaxLength} characters.";
        }

        if (password.Contains(' '))
        {
            return "The password cannot contain spaces.";
        }

        if (!password.Any(char.IsLetter))
        {
            return "The password must contain at least one letter.";
        }

        if (!password.Any(char.IsDigit))
        {
            return "The password must contain at least one digit.";
        }

        if (password.All(c => char.IsLetterOrDigit(c)))
        {
            return "The password must contain at least one special character.";
        }

        return null;
    }
}

public sealed class ChangePasswordModel : IValidatableObject
{
    [Required(ErrorMessage = "The current password is required.")]
    public string CurrentPassword { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;

    public string ConfirmPassword { get; set; } = string.Empty;

    public bool HasInput
        => CurrentPassword.Length > 0 || NewPassword.Length > 0 || ConfirmPassword.Length > 0;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PasswordRules.Check(NewPassword) is { } problem)
        {
            yield return new ValidationResult(problem, [nameof(NewPassword)]);
        }
        else if (NewPassword == CurrentPassword)
        {
            yield return new ValidationResult("The new password must differ from the current one.", [nameof(NewPassword)]);
        }

        if (NewPassword != ConfirmPassword)
        {
            yield return new ValidationResult("The confirmation does not match the new password.", [nameof(ConfirmPassword)]);
        }
    }
}

public enum PasswordChangeOutcome
{
    Changed,
    WrongCurrentPassword,
    Rejected
}

/// <param name="Errors">Validation errors of the API by field, when it named any.</param>
/// <param name="Message">What the API said, for a refusal that names no field.</param>
public sealed record PasswordChangeResult(
    PasswordChangeOutcome Outcome,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors = null,
    string? Message = null);
