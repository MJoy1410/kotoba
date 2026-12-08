using Kotoba.Application.Authentication.Register;

namespace Kotoba.UnitTests.Authentication;

public class RegisterRequestValidatorTests
{
    [Fact]
    public void NormalizesIdentityFieldsWithoutChangingPasswordOrOriginalRequest()
    {
        var request = CreateRequest(
            email: "  Learner@Example.test  ",
            password: "  mot cum mat khau du dai  ",
            displayName: "  Học viên Kotoba  ");

        var normalized = RegisterRequestValidator.Normalize(request);
        var errors = RegisterRequestValidator.Validate(normalized);

        Assert.NotSame(request, normalized);

        Assert.Equal("Learner@Example.test", normalized.Email);
        Assert.Equal("Học viên Kotoba", normalized.DisplayName);
        Assert.Equal(request.Password, normalized.Password);

        Assert.Equal("  Learner@Example.test  ", request.Email);
        Assert.Equal("  Học viên Kotoba  ", request.DisplayName);
        Assert.Equal("  mot cum mat khau du dai  ", request.Password);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsMissingOrBlankRequiredFields(string? value)
    {
        var request = CreateRequest(
            email: value,
            password: value,
            displayName: value);

        var normalized = RegisterRequestValidator.Normalize(request);
        var errors = RegisterRequestValidator.Validate(normalized);

        Assert.Equal(
            new[] { "displayName", "email", "password" },
            errors.Keys
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray());

        Assert.All(errors.Values, messages => Assert.NotEmpty(messages));
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void ValidatesPasswordLength(int length, bool isValid)
    {
        var request = CreateRequest(
            password: new string('a', length));

        var normalized = RegisterRequestValidator.Normalize(request);
        var errors = RegisterRequestValidator.Validate(normalized);

        if (isValid)
        {
            Assert.Empty(errors);
        }
        else
        {
            Assert.Equal("password", Assert.Single(errors).Key);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void ValidatesDisplayNameLengthAfterTrimming(int length, bool isValid)
    {
        var request = CreateRequest(
            displayName: $"  {new string('a', length)}  ");

        var normalized = RegisterRequestValidator.Normalize(request);
        var errors = RegisterRequestValidator.Validate(normalized);

        if (isValid)
        {
            Assert.Empty(errors);
        }
        else
        {
            Assert.Equal("displayName", Assert.Single(errors).Key);
        }
    }

    [Theory]
    [InlineData("learner@example.test", true)]
    [InlineData("learner.example.test", false)]
    [InlineData("learner@@example.test", false)]
    public void ValidatesEmailFormat(string email, bool isValid)
    {
        var request = CreateRequest(email: email);

        var normalized = RegisterRequestValidator.Normalize(request);
        var errors = RegisterRequestValidator.Validate(normalized);

        if (isValid)
        {
            Assert.Empty(errors);
        }
        else
        {
            Assert.Equal("email", Assert.Single(errors).Key);
        }
    }

    private static RegisterRequest CreateRequest(
        string? email = "learner@example.test",
        string? password = "mot cum mat khau du dai",
        string? displayName = "Học viên")
    {
        return new RegisterRequest
        {
            Email = email!,
            Password = password!,
            DisplayName = displayName!
        };
    }
}
