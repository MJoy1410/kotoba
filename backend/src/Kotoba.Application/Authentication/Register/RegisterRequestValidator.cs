using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace Kotoba.Application.Authentication.Register;

public static class RegisterRequestValidator
{
    public static RegisterRequest Normalize(RegisterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new RegisterRequest
        {
            Email = request.Email?.Trim() ?? string.Empty,
            Password = request.Password ?? string.Empty,
            DisplayName = request.DisplayName?.Trim() ?? string.Empty
        };
    }

    public static Dictionary<string, string[]> Validate(RegisterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var results = new List<ValidationResult>();

        Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        return results
            .SelectMany(
                result => result.MemberNames.DefaultIfEmpty(string.Empty),
                (result, memberName) => new
                {
                    Field = JsonNamingPolicy.CamelCase.ConvertName(memberName),
                    Message = result.ErrorMessage ?? "Invalid value."
                })
            .GroupBy(error => error.Field, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(error => error.Message)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StringComparer.Ordinal);
    }
}
