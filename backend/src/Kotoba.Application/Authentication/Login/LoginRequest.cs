using System.ComponentModel.DataAnnotations;
using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Application.Authentication.Login;

public sealed class LoginRequest
{
    [Required, EmailAddress, MaxLength(AuthInputLimits.EmailMaxLength)]
    public string Email { get; init; } = string.Empty;

    [Required, MaxLength(AuthInputLimits.PasswordMaxLength)]
    public string Password { get; init; } = string.Empty;
}
