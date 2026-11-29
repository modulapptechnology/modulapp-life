using Life.Application.Email;
using Life.Persistence;
using Life.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Life.API.Tests.Support;

public sealed class DatabaseApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string _project = "Api";

    private readonly TestDatabase? _database;

    public DatabaseApiFactory()
        : this(_project)
    {
    }

    private DatabaseApiFactory(string project)
    {
        _database = TestConfiguration.IsConfigured()
            ? new TestDatabase(TestDatabaseOptions.FromConfiguration(TestConfiguration.Build(), project))
            : null;
    }

    public CapturingEmailSender Emails { get; } = new();

    public static DatabaseApiFactory ForProject(string project)
    {
        return new DatabaseApiFactory(project);
    }

    public LifeDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<LifeDbContext>()
            .UseNpgsql(_database?.ConnectionString)
            .Options;

        return new LifeDbContext(options);
    }

    public async Task InitializeAsync()
    {
        if (_database is null)
        {
            return;
        }

        await _database.PrepareEmptyAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();

        if (_database is not null)
        {
            await _database.CleanAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(ApiFactory.FindApiRoot());
        builder.UseSetting("ConnectionStrings:Default", _database?.ConnectionString ?? string.Empty);

        builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(Emails));
    }
}
