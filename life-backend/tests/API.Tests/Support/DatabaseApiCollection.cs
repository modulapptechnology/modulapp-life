namespace Life.API.Tests.Support;

[CollectionDefinition(Name)]
public sealed class DatabaseApiCollection : ICollectionFixture<DatabaseApiFactory>
{
    public const string Name = "DatabaseApi";
}
