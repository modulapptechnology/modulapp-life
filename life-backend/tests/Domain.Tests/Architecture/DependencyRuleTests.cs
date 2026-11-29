using System.Reflection;

namespace Life.Domain.Tests.Architecture;

public class DependencyRuleTests
{
    private static readonly string[] _otherProjects = ["Life.Application", "Life.Infrastructure", "Life.Persistence", "Life.API"];

    [Fact]
    public void Domain_WhenCompiled_DoesNotReferenceOtherProjects()
    {
        var assembly = Assembly.Load("Life.Domain");

        var references = assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => _otherProjects.Contains(name))
            .ToArray();

        Assert.Empty(references);
    }
}
