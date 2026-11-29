using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Life.API.Tests.Support;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public HttpClient CreateApiClient(Guid? userId = null)
    {
        var client = CreateClient();

        if (userId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthentication.Header, userId.Value.ToString());
        }

        return client;
    }

    public static string FindApiRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "API", "Life.API.csproj");

            if (File.Exists(candidate))
            {
                return Path.GetDirectoryName(candidate)!;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The API project folder was not found from the test folder.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(FindApiRoot());

        builder.ConfigureTestServices(services =>
        {
            services
                .AddAuthentication(TestAuthentication.Scheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthentication.Scheme,
                    null);

            services.AddValidatorsFromAssemblyContaining<CreateSampleRequestValidator>();
            services.AddControllers().AddApplicationPart(typeof(TestPoliciesController).Assembly);
        });
    }
}
