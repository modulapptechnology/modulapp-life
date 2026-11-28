using Life.Application.Common;

namespace Life.Application.Tests.Common;

public class RowVersionTokenTests
{
    [Theory]
    [InlineData(0u, "AAAAAA==")]
    [InlineData(42u, "AAAAKg==")]
    [InlineData(uint.MaxValue, "/////w==")]
    public void Format_WithARowVersion_ReturnsItsOpaqueText(uint rowVersion, string expected)
    {
        var version = rowVersion;

        var token = RowVersionToken.Format(version);

        Assert.Equal(expected, token);
    }
}
