using Life.API.Auditing;
using Life.Domain.Audit;
using Microsoft.AspNetCore.Http;

namespace Life.API.Tests.Security;

public class HttpCorrelationIdAccessorTests
{
    private static HttpCorrelationIdAccessor CreateSut(string? header)
    {
        var context = new DefaultHttpContext { TraceIdentifier = "trace-123" };

        if (header is not null)
        {
            context.Request.Headers[HttpCorrelationIdAccessor.HeaderName] = header;
        }

        return new HttpCorrelationIdAccessor(new HttpContextAccessor { HttpContext = context });
    }

    [Fact]
    public void CorrelationId_WithAValidHeader_UsesIt()
    {
        var sut = CreateSut("req-42.a:b_c");

        var correlationId = sut.CorrelationId;

        Assert.Equal("req-42.a:b_c", correlationId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("has spaces")]
    [InlineData("line\nbreak")]
    public void CorrelationId_WithAnInvalidHeader_FallsBackToTheRequestIdentifier(string header)
    {
        var sut = CreateSut(header);

        var correlationId = sut.CorrelationId;

        Assert.Equal("trace-123", correlationId);
    }

    [Fact]
    public void CorrelationId_WithAHeaderLongerThanTheLimit_FallsBackToTheRequestIdentifier()
    {
        var sut = CreateSut(new string('a', AuditEvent.CorrelationIdMaxLength + 1));

        var correlationId = sut.CorrelationId;

        Assert.Equal("trace-123", correlationId);
    }

    [Fact]
    public void CorrelationId_WithoutAHeader_UsesTheRequestIdentifier()
    {
        var sut = CreateSut(header: null);

        var correlationId = sut.CorrelationId;

        Assert.Equal("trace-123", correlationId);
    }

    [Fact]
    public void CorrelationId_ReadTwiceInTheSameRequest_ReturnsTheSameValue()
    {
        var sut = CreateSut(header: null);

        var first = sut.CorrelationId;
        var second = sut.CorrelationId;

        Assert.Equal(first, second);
    }

    [Fact]
    public void CorrelationId_WithoutAnHttpContext_ReturnsNull()
    {
        var sut = new HttpCorrelationIdAccessor(new HttpContextAccessor());

        var correlationId = sut.CorrelationId;

        Assert.Null(correlationId);
    }
}
