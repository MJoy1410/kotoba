using Kotoba.Application.Authentication.Register;

namespace Kotoba.Application.Authentication.Interfaces;

public interface IUserRegistration
{
    Task<RegisterResult> CreateLearnerAsync(
        string email,
        string password,
        string displayName,
        CancellationToken cancellationToken = default);
}
