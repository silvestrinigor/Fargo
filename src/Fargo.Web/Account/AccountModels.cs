using System.ComponentModel.DataAnnotations;
using Fargo.Web.Resources;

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

    public const string Required = "NewPasswordRequired";

    public const string Length = "PasswordLength";

    public const string NoSpaces = "PasswordNoSpaces";

    public const string Letter = "PasswordLetter";

    public const string Digit = "PasswordDigit";

    public const string Special = "PasswordSpecial";

    /// <returns>
    /// The <c>ValidationText</c> key of the first rule the password breaks, or <see langword="null"/> when it is valid.
    /// </returns>
    public static string? Check(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return Required;
        }

        if (password.Length < MinLength || password.Length > MaxLength)
        {
            return Length;
        }

        if (password.Contains(' '))
        {
            return NoSpaces;
        }

        if (!password.Any(char.IsLetter))
        {
            return Letter;
        }

        if (!password.Any(char.IsDigit))
        {
            return Digit;
        }

        return password.All(char.IsLetterOrDigit) ? Special : null;
    }

    /// <summary>The message of a key returned by <see cref="Check"/>, in the current language.</summary>
    public static string Message(string key)
        => key == Length ? ValidationText.Format(key, MinLength, MaxLength) : ValidationText.Get(key);
}

public class ChangePasswordModel : IValidatableObject
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.CurrentPasswordRequired))]
    public string CurrentPassword { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;

    public string ConfirmPassword { get; set; } = string.Empty;

    public bool HasInput
        => CurrentPassword.Length > 0 || NewPassword.Length > 0 || ConfirmPassword.Length > 0;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PasswordRules.Check(NewPassword) is { } problem)
        {
            yield return new ValidationResult(PasswordRules.Message(problem), [nameof(NewPassword)]);
        }
        else if (NewPassword == CurrentPassword)
        {
            yield return new ValidationResult(ValidationText.Get("PasswordMustDiffer"), [nameof(NewPassword)]);
        }

        if (NewPassword != ConfirmPassword)
        {
            yield return new ValidationResult(ValidationText.Get("PasswordConfirmMismatch"), [nameof(ConfirmPassword)]);
        }
    }
}

/// <summary>
/// The form of the page that renews an expired password, where the user is not signed in and so names the account.
/// </summary>
public sealed class RenewPasswordModel : ChangePasswordModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.UsernameRequired))]
    public string Username { get; set; } = string.Empty;
}

public enum PasswordChangeOutcome
{
    Changed,
    WrongCurrentPassword,
    Rejected
}

/// <param name="Error">What the API refused with, for the caller to word. Set when the outcome is <c>Rejected</c>.</param>
public sealed record PasswordChangeResult(PasswordChangeOutcome Outcome, Exception? Error = null);
