using System.Net;

namespace Life.Infrastructure.Tests.Translation;

public sealed class StubHttpHandler(HttpStatusCode status, string body, Exception? failure = null)
    : HttpMessageHandler
{
    public HttpRequestMessage? Request { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Request = request;

        if (failure is not null)
        {
            throw failure;
        }

        return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }
}
