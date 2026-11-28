using Life.Application.Sync;

namespace Life.Application.Tests.Sync;

public class SyncCursorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryParse_WithoutCursor_StartsFromTheBeginning(string? cursor)
    {
        var parsed = SyncCursor.TryParse(cursor, out var version);

        Assert.True(parsed);
        Assert.Equal(0L, version);
    }

    [Fact]
    public void TryParse_WithAFormattedVersion_ReturnsTheSameVersion()
    {
        var cursor = SyncCursor.Format(511L);

        var parsed = SyncCursor.TryParse(cursor, out var version);

        Assert.True(parsed);
        Assert.Equal(511L, version);
    }

    [Theory]
    [InlineData("not-base64!")]
    [InlineData("AQID")]
    public void TryParse_WithAnInvalidCursor_ReturnsFalse(string cursor)
    {
        var parsed = SyncCursor.TryParse(cursor, out _);

        Assert.False(parsed);
    }

    [Fact]
    public void Format_WithAVersion_WritesItsEightBytesInBigEndianOrder()
    {
        var version = 1L;

        var cursor = SyncCursor.Format(version);

        Assert.Equal("AAAAAAAAAAE=", cursor);
    }
}
