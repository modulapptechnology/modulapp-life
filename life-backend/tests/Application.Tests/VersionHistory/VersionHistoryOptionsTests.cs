using Life.Application.VersionHistory;

namespace Life.Application.Tests.VersionHistory;

public class VersionHistoryOptionsTests
{
    [Fact]
    public void New_WithoutArguments_UsesNinetyDaysOfRetention()
    {
        var expectedDays = 90;

        var options = new VersionHistoryOptions();

        Assert.Equal(expectedDays, options.RetentionDays);
    }

    [Fact]
    public void New_WithRetentionDays_UsesTheGivenValue()
    {
        var retentionDays = 30;

        var options = new VersionHistoryOptions(retentionDays);

        Assert.Equal(retentionDays, options.RetentionDays);
    }
}
