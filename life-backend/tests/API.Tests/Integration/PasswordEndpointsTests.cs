using System.Net;
using System.Net.Http.Json;
using Life.API.Tests.Support;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.API.Tests.Integration;

[Collection(DatabaseApiCollection.Name)]
public class PasswordEndpointsTests(DatabaseApiFactory api)
{
    private const string _forgotRoute = "/api/v1/Auth/forgot-password";

    private const string _resetRoute = "/api/v1/Auth/reset-password";

    private const string _changeRoute = "/api/v1/Auth/change-password";

    private const string _loginRoute = "/api/v1/Auth/login";

    private const string _newPassword = "Zyxwvuts98";

    [RequiresTestDatabaseFact]
    public async Task ForgotPassword_WithAKnownEmail_Returns202AndStoresTheResetToken()
    {
        var account = await TestAccount.SignUpAsync(api);
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(_forgotRoute, new { email = account.Email });

        await using var context = api.CreateContext();
        Assert.Equal(
            (HttpStatusCode.Accepted, 1),
            (
                response.StatusCode,
                await context.PasswordResetTokens.CountAsync(token => token.UserId == account.Id)));
    }

    [RequiresTestDatabaseFact]
    public async Task ForgotPassword_WithAnInvalidEmail_Returns400()
    {
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(_forgotRoute, new { email = "not-an-email" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [RequiresTestDatabaseFact]
    public async Task ResetPassword_WithTheEmailedToken_Returns204AndOnlyTheNewPasswordLogsIn()
    {
        var account = await TestAccount.SignUpAsync(api);
        var client = api.CreateClient();
        await client.PostAsJsonAsync(_forgotRoute, new { email = account.Email });
        var link = TestAccount.LastEmailValueFor(api, account.Email);
        var token = link[(link.IndexOf("token=", StringComparison.Ordinal) + "token=".Length)..];

        var response = await client.PostAsJsonAsync(_resetRoute, new { token, newPassword = _newPassword });

        Assert.Equal(
            (HttpStatusCode.NoContent, HttpStatusCode.OK, HttpStatusCode.Unauthorized),
            (
                response.StatusCode,
                await LoginStatusAsync(account.Email, _newPassword),
                await LoginStatusAsync(account.Email, TestAccount.Password)));
    }

    [RequiresTestDatabaseFact]
    public async Task ResetPassword_WithAnUnknownToken_Returns400()
    {
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(
            _resetRoute,
            new { token = "unknown-token", newPassword = _newPassword });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [RequiresTestDatabaseFact]
    public async Task ChangePassword_WithTheCurrentPassword_Returns204AndOnlyTheNewPasswordLogsIn()
    {
        var account = await TestAccount.SignUpAsync(api);
        var request = new { currentPassword = TestAccount.Password, newPassword = _newPassword };

        var response = await account.Client.PostAsJsonAsync(_changeRoute, request);

        Assert.Equal(
            (HttpStatusCode.NoContent, HttpStatusCode.OK, HttpStatusCode.Unauthorized),
            (
                response.StatusCode,
                await LoginStatusAsync(account.Email, _newPassword),
                await LoginStatusAsync(account.Email, TestAccount.Password)));
    }

    [RequiresTestDatabaseFact]
    public async Task ChangePassword_WithAWrongCurrentPassword_Returns400AndKeepsThePassword()
    {
        var account = await TestAccount.SignUpAsync(api);
        var request = new { currentPassword = "Wrongpass12", newPassword = _newPassword };

        var response = await account.Client.PostAsJsonAsync(_changeRoute, request);

        Assert.Equal(
            (HttpStatusCode.BadRequest, HttpStatusCode.OK),
            (response.StatusCode, await LoginStatusAsync(account.Email, TestAccount.Password)));
    }

    private async Task<HttpStatusCode> LoginStatusAsync(string email, string password)
    {
        var response = await api.CreateClient().PostAsJsonAsync(_loginRoute, new { email, password });

        return response.StatusCode;
    }
}
