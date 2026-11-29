using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Life.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddApplication_WithValidCollection_ReturnsSameCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddApplication();

        Assert.Same(services, result);
    }

    [Fact]
    public void AddApplication_WithSubstituteCollection_ReturnsSameInstance()
    {
        var services = Substitute.For<IServiceCollection>();

        var result = services.AddApplication();

        Assert.Same(services, result);
    }

    [Fact]
    public void AddApplication_WhenCalledTwice_DoesNotDuplicateRegistrations()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        var initialCount = services.Count;

        services.AddApplication();

        Assert.Equal(initialCount, services.Count);
    }
}
