using Life.Application.Users;

namespace Life.Application.Tests.Users;

public class ResendVerificationCodeRequestValidatorTests
{
    private readonly ResendVerificationCodeRequestValidator _validator = new();

    [Fact]
    public void Validate_WithAnEmail_IsValid()
    {
        var request = new ResendVerificationCodeRequest("person@life.test");

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Validate_WithInvalidEmail_ReportsTheEmailField(string email)
    {
        var request = new ResendVerificationCodeRequest(email);

        var result = _validator.Validate(request);

        Assert.Equal(
            [nameof(ResendVerificationCodeRequest.Email)],
            result.Errors.Select(error => error.PropertyName).Distinct());
    }
}
