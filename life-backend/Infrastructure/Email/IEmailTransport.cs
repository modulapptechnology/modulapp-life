namespace Life.Infrastructure.Email;

public interface IEmailTransport
{
    Task SendAsync(string to, RenderedEmail email, CancellationToken cancellationToken = default);
}
