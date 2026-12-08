using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Application.Authentication.Login;

public sealed class LoginUseCase(IAuthenticationSessions sessions)
{
    public Task<SessionResult> ExecuteAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = new LoginRequest { Email = request.Email?.Trim() ?? "", Password = request.Password ?? "" };
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(normalized, new ValidationContext(normalized), errors, true);
        if (errors.Count > 0)
        {
            return Task.FromResult(SessionResult.Invalid(errors
                .SelectMany(error => error.MemberNames, (error, field) => new { Field = JsonNamingPolicy.CamelCase.ConvertName(field), Message = error.ErrorMessage! })
                .GroupBy(error => error.Field, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Select(error => error.Message).Distinct().ToArray(), StringComparer.Ordinal)));
        }

        return sessions.LoginAsync(normalized.Email, normalized.Password, cancellationToken);
    }
}
