using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Login;
using Kotoba.Application.Authentication.Shared;

namespace Kotoba.UnitTests.Authentication;

public sealed class LoginUseCaseTests
{
    [Theory]
    [InlineData("bad", "password")]
    [InlineData("learner@example.test", "")]
    [InlineData("learner@example.test", null)]
    public async Task ValidationStopsBeforeSessionStorage(string email, string? password)
    {
        var sessions = new RecordingSessions();
        var result = await new LoginUseCase(sessions).ExecuteAsync(new LoginRequest { Email = email, Password = password! });
        Assert.Equal(SessionStatus.ValidationFailed, result.Status);
        Assert.False(sessions.Called);
    }

    [Fact]
    public async Task TrimsEmailAndPreservesPasswordExactly()
    {
        var sessions = new RecordingSessions();
        var result = await new LoginUseCase(sessions).ExecuteAsync(new LoginRequest { Email = "  User@Example.test  ", Password = "  short  " });
        Assert.Equal(SessionStatus.InvalidCredentials, result.Status);
        Assert.Equal("User@Example.test", sessions.Email);
        Assert.Equal("  short  ", sessions.Password);
    }

    [Fact]
    public async Task RejectsOversizedPasswordAndCancellationBeforeStorage()
    {
        var sessions = new RecordingSessions();
        var useCase = new LoginUseCase(sessions);
        var request = new LoginRequest { Email = "learner@example.test", Password = new string('a', 129) };
        Assert.Equal(SessionStatus.ValidationFailed, (await useCase.ExecuteAsync(request)).Status);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => useCase.ExecuteAsync(request, cancellation.Token));
        Assert.False(sessions.Called);
    }

    private sealed class RecordingSessions : IAuthenticationSessions
    {
        public bool Called { get; private set; }
        public string? Email { get; private set; }
        public string? Password { get; private set; }
        public Task<SessionResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
        {
            Called = true; Email = email; Password = password;
            return Task.FromResult(SessionResult.InvalidCredentials());
        }
        public Task<SessionResult> RefreshAsync(string? token, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task LogoutAsync(string? token, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
