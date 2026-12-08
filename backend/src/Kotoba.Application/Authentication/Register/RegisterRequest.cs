using System.ComponentModel.DataAnnotations;
using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Application.Authentication.Register;

public sealed class RegisterRequest
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Email format is invalid.")]
    [StringLength(
        AuthInputLimits.EmailMaxLength,
        ErrorMessage = "Email must not exceed {1} characters.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(
        AuthInputLimits.PasswordMaxLength,
        MinimumLength = AuthInputLimits.PasswordMinLength,
        ErrorMessage = "Password must contain between {2} and {1} characters.")]
    public string Password { get; init; } = string.Empty;

    [Required(ErrorMessage = "Display name is required.")]
    [StringLength(
        AuthInputLimits.DisplayNameMaxLength,
        ErrorMessage = "Display name must not exceed {1} characters.")]
    public string DisplayName { get; init; } = string.Empty;
}
