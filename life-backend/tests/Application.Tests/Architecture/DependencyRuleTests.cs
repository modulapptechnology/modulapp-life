namespace Life.Application.Tests.Architecture;

public class DependencyRuleTests
{
    private static readonly string[] _externalProjects = ["Life.Infrastructure", "Life.Persistence", "Life.API"];

    [Fact]
    public void Application_WhenCompiled_DoesNotReferenceOuterLayers()
    {
        var assembly = typeof(DependencyInjection).Assembly;

        var references = assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => _externalProjects.Contains(name))
            .ToArray();

        Assert.Empty(references);
    }
}
