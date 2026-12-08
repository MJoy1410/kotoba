using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Register;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;

namespace Kotoba.UnitTests.Authentication;

public class RegisterUseCaseTests
{
    [Theory]
    [InlineData("email")]
    [InlineData("password")]
    [InlineData("displayName")]
    public async Task RejectsInvalidInputWithoutCallingRegistration(string field)
    {
        var registration = new RecordingUserRegistration(
            RegisterResult.EmailInUse());

        var useCase = new RegisterUseCase(registration);

        var request = new RegisterRequest
        {
            Email = field == "email"
                ? "invalid-email"
                : "learner@example.test",
            Password = field == "password"
                ? "short"
                : "mot cum mat khau du dai",
            DisplayName = field == "displayName"
                ? "   "
                : "Học viên"
        };

        var result = await useCase.ExecuteAsync(request);

        Assert.Equal(RegisterStatus.ValidationFailed, result.Status);
        Assert.Null(result.User);
        Assert.Equal(field, Assert.Single(result.Errors).Key);
        Assert.Equal(0, registration.Calls);
    }

    [Fact]
    public async Task PassesNormalizedInputAndCancellationTokenToRegistration()
    {
        var user = new AuthUserResponse(
            Guid.NewGuid(),
            "Learner@Example.test",
            "Học viên",
            new[] { RoleNames.Learner },
            new[] { Permissions.LearningUse, Permissions.AiUse });

        var registration = new RecordingUserRegistration(
            RegisterResult.Success(user));

        var useCase = new RegisterUseCase(registration);

        var request = new RegisterRequest
        {
            Email = "  Learner@Example.test  ",
            Password = "  mot cum mat khau du dai  ",
            DisplayName = "  Học viên  "
        };

        using var cancellation = new CancellationTokenSource();

        var result = await useCase.ExecuteAsync(
            request,
            cancellation.Token);

        Assert.Equal(1, registration.Calls);
        Assert.Equal("Learner@Example.test", registration.LastEmail);
        Assert.Equal(request.Password, registration.LastPassword);
        Assert.Equal("Học viên", registration.LastDisplayName);
        Assert.Equal(cancellation.Token, registration.LastCancellationToken);

        Assert.Equal(RegisterStatus.Succeeded, result.Status);
        Assert.NotNull(result.User);
        Assert.Equal(user.Id, result.User.Id);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task ReturnsEmailInUseWhenRegistrationReportsDuplicateEmail()
    {
        var registration = new RecordingUserRegistration(
            RegisterResult.EmailInUse());

        var useCase = new RegisterUseCase(registration);

        var result = await useCase.ExecuteAsync(CreateValidRequest());

        Assert.Equal(1, registration.Calls);
        Assert.Equal(RegisterStatus.EmailInUse, result.Status);
        Assert.Null(result.User);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task DoesNotCallRegistrationWhenCancellationWasAlreadyRequested()
    {
        var registration = new RecordingUserRegistration(
            RegisterResult.EmailInUse());

        var useCase = new RegisterUseCase(registration);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            useCase.ExecuteAsync(CreateValidRequest(), cancellation.Token));

        Assert.Equal(0, registration.Calls);
    }

    private static RegisterRequest CreateValidRequest()
    {
        return new RegisterRequest
        {
            Email = "learner@example.test",
            Password = "mot cum mat khau du dai",
            DisplayName = "Học viên"
        };
    }

    private sealed class RecordingUserRegistration : IUserRegistration
    {
        private readonly RegisterResult _result;

        public int Calls { get; private set; }

        public string? LastEmail { get; private set; }

        public string? LastPassword { get; private set; }

        public string? LastDisplayName { get; private set; }

        public CancellationToken LastCancellationToken { get; private set; }

        public RecordingUserRegistration(RegisterResult result)
        {
            _result = result;
        }

        public Task<RegisterResult> CreateLearnerAsync(
            string email,
            string password,
            string displayName,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastEmail = email;
            LastPassword = password;
            LastDisplayName = displayName;
            LastCancellationToken = cancellationToken;

            return Task.FromResult(_result);
        }
    }
}