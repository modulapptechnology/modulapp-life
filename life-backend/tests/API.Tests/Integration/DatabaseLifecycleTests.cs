using Life.API.Tests.Support;
using Life.Support;

namespace Life.API.Tests.Integration;

[Collection(DatabaseApiCollection.Name)]
public class DatabaseLifecycleTests
{
    private const string _project = "ApiCleanup";

    [RequiresTestDatabaseFact]
    public async Task Dispose_AfterStoringData_DropsTheTestDatabase()
    {
        var database = new TestDatabase(
            TestDatabaseOptions.FromConfiguration(TestConfiguration.Build(), _project));
        var api = DatabaseApiFactory.ForProject(_project);
        await api.InitializeAsync();
        await TestAccount.SignUpAsync(api);

        await ((IAsyncLifetime)api).DisposeAsync();

        Assert.False(await database.ExistsAsync());
    }
}
