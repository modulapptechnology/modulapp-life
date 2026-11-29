using System.Net;
using System.Net.Http.Json;
using System.Text;
using Life.API.Tests.Support;
using Life.Application.Users;
using Life.Domain.Users;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.API.Tests.Integration;

[Collection(DatabaseApiCollection.Name)]
public class AuthEndpointsTests(DatabaseApiFactory api)
{
    private const string _registerRoute = "/api/v1/Auth/register";

    private const string _verifyRoute = "/api/v1/Auth/verify-email";

    private const string _loginRoute = "/api/v1/Auth/login";

    private const string _refreshRoute = "/api/v1/Auth/refresh";

    private const string _logoutRoute = "/api/v1/Auth/logout";

    [RequiresTestDatabaseFact]
    public async Task Register_WithValidData_Returns201AndStoresAPendingUser()
    {
        var email = TestAccount.NewEmail();
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(
            _registerRoute,
            new { email, password = TestAccount.Password });

        var body = await response.Content.ReadFromJsonAsync<RegisterUserResponse>();
        var user = await FindUserAsync(email);
        Assert.Equal(
            (HttpStatusCode.Created, email, user!.Id, UserStatus.Pending),
            (response.StatusCode, body!.Email, body.Id, user.Status));
    }

    [RequiresTestDatabaseFact]
    public async Task Register_WithAWeakPassword_Returns400AndStoresNothing()
    {
        var email = TestAccount.NewEmail();
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(_registerRoute, new { email, password = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(await FindUserAsync(email));
    }

    [RequiresTestDatabaseFact]
    public async Task Register_WithAnExistingEmail_Returns409AndKeepsOneUser()
    {
        var email = TestAccount.NewEmail();
        var client = api.CreateClient();
        await TestAccount.RegisterAsync(client, email);

        var response = await client.PostAsJsonAsync(
            _registerRoute,
            new { email, password = TestAccount.Password });

        await using var context = api.CreateContext();
        Assert.Equal(
            (HttpStatusCode.Conflict, 1),
            (response.StatusCode, await context.Users.CountAsync(user => user.Email == email)));
    }

    [RequiresTestDatabaseFact]
    public async Task VerifyEmail_WithTheEmailedCode_Returns204AndActivatesTheUser()
    {
        var email = TestAccount.NewEmail();
        var client = api.CreateClient();
        await TestAccount.RegisterAsync(client, email);
        var code = TestAccount.LastEmailValueFor(api, email);

        var response = await client.PostAsJsonAsync(_verifyRoute, new { email, code });

        Assert.Equal(
            (HttpStatusCode.NoContent, UserStatus.Active),
            (response.StatusCode, (await FindUserAsync(email))!.Status));
    }

    [RequiresTestDatabaseFact]
    public async Task VerifyEmail_WithAWrongCode_Returns400AndKeepsTheUserPending()
    {
        var email = TestAccount.NewEmail();
        var client = api.CreateClient();
        await TestAccount.RegisterAsync(client, email);
        var wrongCode = TestAccount.LastEmailValueFor(api, email) == "000000" ? "111111" : "000000";

        var response = await client.PostAsJsonAsync(_verifyRoute, new { email, code = wrongCode });

        Assert.Equal(
            (HttpStatusCode.BadRequest, UserStatus.Pending),
            (response.StatusCode, (await FindUserAsync(email))!.Status));
    }

    [RequiresTestDatabaseFact]
    public async Task Login_WithValidCredentials_Returns200AndStoresTheSession()
    {
        var account = await TestAccount.SignUpAsync(api);
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(
            _loginRoute,
            new { email = account.Email, password = TestAccount.Password });

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal(
            (HttpStatusCode.OK, "Bearer", 3, 2),
            (
                response.StatusCode,
                body!.TokenType,
                body.AccessToken.Split('.').Length,
                await CountSessionsAsync(account.Id)));
    }

    [RequiresTestDatabaseFact]
    public async Task Login_WithAWrongPassword_Returns401AndStoresNoSession()
    {
        var account = await TestAccount.SignUpAsync(api);
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(
            _loginRoute,
            new { email = account.Email, password = "Wrongpass12" });

        Assert.Equal(
            (HttpStatusCode.Unauthorized, 1),
            (response.StatusCode, await CountSessionsAsync(account.Id)));
    }

    [RequiresTestDatabaseFact]
    public async Task Refresh_WithAValidToken_Returns200WithANewToken()
    {
        var account = await TestAccount.SignUpAsync(api);
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(
            _refreshRoute,
            new { refreshToken = account.Session.RefreshToken });

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal(
            (HttpStatusCode.OK, false, 2),
            (
                response.StatusCode,
                body!.RefreshToken == account.Session.RefreshToken,
                await CountSessionsAsync(account.Id)));
    }

    [RequiresTestDatabaseFact]
    public async Task Refresh_WithAnUnknownToken_Returns401()
    {
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(_refreshRoute, new { refreshToken = "unknown-token" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [RequiresTestDatabaseFact]
    public async Task Logout_WithTheRefreshToken_Returns204AndRevokesTheSession()
    {
        var account = await TestAccount.SignUpAsync(api);
        var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(
            _logoutRoute,
            new { refreshToken = account.Session.RefreshToken });

        var refresh = await client.PostAsJsonAsync(
            _refreshRoute,
            new { refreshToken = account.Session.RefreshToken });
        Assert.Equal(
            (HttpStatusCode.NoContent, HttpStatusCode.Unauthorized),
            (response.StatusCode, refresh.StatusCode));
    }

    [RequiresTestDatabaseFact]
    public async Task Logout_WithAMalformedBody_Returns400AndKeepsTheSession()
    {
        var account = await TestAccount.SignUpAsync(api);
        var client = api.CreateClient();
        using var content = new StringContent("{", Encoding.UTF8, "application/json");

        var response = await client.PostAsync(_logoutRoute, content);

        var refresh = await client.PostAsJsonAsync(
            _refreshRoute,
            new { refreshToken = account.Session.RefreshToken });
        Assert.Equal(
            (HttpStatusCode.BadRequest, HttpStatusCode.OK),
            (response.StatusCode, refresh.StatusCode));
    }

    private async Task<User?> FindUserAsync(string email)
    {
        await using var context = api.CreateContext();

        return await context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Email == email);
    }

    private async Task<int> CountSessionsAsync(Guid userId)
    {
        await using var context = api.CreateContext();

        return await context.RefreshTokens.CountAsync(token => token.UserId == userId);
    }
}
