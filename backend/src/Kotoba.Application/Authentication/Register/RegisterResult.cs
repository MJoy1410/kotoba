using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Application.Authentication.Register;

public sealed class RegisterResult
{
    public RegisterStatus Status { get; }

    public AuthUserResponse? User { get; }

    public IReadOnlyDictionary<string, string[]> Errors { get; }

    private RegisterResult(RegisterStatus status, AuthUserResponse? user, IReadOnlyDictionary<string, string[]> errors)
    {
        Status = status;
        User = user;
        Errors = errors;
    }

    public static RegisterResult Success(AuthUserResponse user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return new RegisterResult(
            RegisterStatus.Succeeded,
            user,
            new Dictionary<string, string[]>());
    }

    public static RegisterResult Invalid(IReadOnlyDictionary<string, string[]> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (errors.Count == 0)
        {
            throw new ArgumentException(
                "Validation errors must not be empty.",
                nameof(errors));
        }

        return new RegisterResult(
            RegisterStatus.ValidationFailed,
            null,
            errors);
    }

    public static RegisterResult EmailInUse()
    {
        return new RegisterResult(
            RegisterStatus.EmailInUse,
            null,
            new Dictionary<string, string[]>());
    }
}
