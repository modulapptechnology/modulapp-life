using Life.API.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Life.API.Tests.Logging;

public class LoggingConfigurationTests
{
    private static IConfigurationRoot Load(string environment)
    {
        return new ConfigurationBuilder()
            .SetBasePath(ApiFactory.FindApiRoot())
            .AddJsonFile("appsettings.json")
            .AddJsonFile($"appsettings.{environment}.json")
            .Build();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("Production")]
    public void Console_InEveryEnvironment_UsesTheJsonFormatterWithUtcTimestamp(string environment)
    {
        var logging = Load(environment).GetSection("Logging:Console");

        Assert.Equal(
            ("json", "True", "True"),
            (
                logging["FormatterName"],
                logging["FormatterOptions:IncludeScopes"],
                logging["FormatterOptions:UseUtcTimestamp"]));
        Assert.False(string.IsNullOrWhiteSpace(logging["FormatterOptions:TimestampFormat"]));
    }

    [Fact]
    public void LogLevel_InProduction_IsLessDetailedThanInDevelopment()
    {
        var development = Load("Development").GetSection("Logging:LogLevel");
        var production = Load("Production").GetSection("Logging:LogLevel");

        var developmentLevel = Enum.Parse<LogLevel>(development["Life"]!);
        var productionLevel = Enum.Parse<LogLevel>(production["Default"]!);

        Assert.True(productionLevel > developmentLevel);
    }

    [Fact]
    public void LogLevel_ForEntityFramework_HidesCommandTextInEveryEnvironment()
    {
        var levels = new[] { "Development", "Testing", "Production" }
            .Select(environment => Load(environment)["Logging:LogLevel:Microsoft.EntityFrameworkCore"]);

        Assert.All(levels, level => Assert.Equal("Warning", level));
    }
}
