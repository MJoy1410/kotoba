using Kotoba.Application.Authentication.Interfaces;

namespace Kotoba.Application.Authentication.Register;

public sealed class RegisterUseCase
{
    private readonly IUserRegistration _userRegistration;

    public RegisterUseCase(IUserRegistration userRegistration)
    {
        ArgumentNullException.ThrowIfNull(userRegistration);

        _userRegistration = userRegistration;
    }

    public async Task<RegisterResult> ExecuteAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        var normalized = RegisterRequestValidator.Normalize(request);
        var errors = RegisterRequestValidator.Validate(normalized);

        if (errors.Count > 0)
        {
            return RegisterResult.Invalid(errors);
        }

        return await _userRegistration.CreateLearnerAsync(
            normalized.Email,
            normalized.Password,
            normalized.DisplayName,
            cancellationToken);
    }
}
