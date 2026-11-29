using System.Net.Http.Headers;
using System.Net.Http.Json;
using Life.Application.Users;

namespace Life.API.Tests.Support;

public sealed record TestAccount(Guid Id, string Email, HttpClient Client, LoginResponse Session)
{
    public const string Password = "Abcdefgh12";

    public static string NewEmail()
    {
        return $"api-{Guid.NewGuid():N}@life.test";
    }

    public static async Task<Guid> RegisterAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/Auth/register",
            new { email, password = Password });
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<RegisterUserResponse>())!.Id;
    }

    public static string LastEmailValueFor(DatabaseApiFactory api, string email)
    {
        return api.Emails.Sent.Last(message => message.Email == email).Token;
    }

    public static async Task<TestAccount> SignUpAsync(DatabaseApiFactory api)
    {
        var email = NewEmail();
        var client = api.CreateClient();
        var id = await RegisterAsync(client, email);

        var verification = await client.PostAsJsonAsync(
            "/api/v1/Auth/verify-email",
            new { email, code = LastEmailValueFor(api, email) });
        verification.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync("/api/v1/Auth/login", new { email, password = Password });
        login.EnsureSuccessStatusCode();
        var session = (await login.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            session.TokenType,
            session.AccessToken);

        return new TestAccount(id, email, client, session);
    }
}
