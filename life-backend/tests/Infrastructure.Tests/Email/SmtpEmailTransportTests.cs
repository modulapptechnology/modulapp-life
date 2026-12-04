using Life.Infrastructure.Email;

namespace Life.Infrastructure.Tests.Email;

public class SmtpEmailTransportTests
{
    private static readonly RenderedEmail _email = new("subject", "plain body", "<p>html body</p>");

    [Fact]
    public async Task SendAsync_WithoutHost_ThrowsInvalidOperationException()
    {
        var smtp = new SmtpOptions(
            string.Empty,
            SmtpOptions.DefaultPort,
            true,
            string.Empty,
            string.Empty,
            "no-reply@life.test");
        var sut = new SmtpEmailTransport(smtp);

        var action = () => sut.SendAsync("person@life.test", _email);

        await Assert.ThrowsAsync<InvalidOperationException>(action);
    }

    [Fact]
    public async Task SendAsync_WithoutFromAddress_ThrowsInvalidOperationException()
    {
        var smtp = new SmtpOptions(
            "smtp.life.test",
            SmtpOptions.DefaultPort,
            true,
            string.Empty,
            string.Empty,
            string.Empty);
        var sut = new SmtpEmailTransport(smtp);

        var action = () => sut.SendAsync("person@life.test", _email);

        await Assert.ThrowsAsync<InvalidOperationException>(action);
    }

    [Fact]
    public void CreateMessage_WithAnEmail_SendsThePlainTextAndTheHtmlAlternative()
    {
        var smtp = new SmtpOptions("smtp.life.test", 587, true, string.Empty, string.Empty, "no-reply@life.test");

        using var message = SmtpEmailTransport.CreateMessage(smtp, "person@life.test", _email);

        var view = Assert.Single(message.AlternateViews);
        using var reader = new StreamReader(view.ContentStream);
        Assert.Equal(
            ("subject", "plain body", false, "text/html", "<p>html body</p>"),
            (
                message.Subject,
                message.Body,
                message.IsBodyHtml,
                view.ContentType.MediaType,
                reader.ReadToEnd()));
    }

    [Fact]
    public void CreateMessage_WithNullEmail_ThrowsArgumentNullException()
    {
        var smtp = new SmtpOptions("smtp.life.test", 587, true, string.Empty, string.Empty, "no-reply@life.test");

        var action = () => SmtpEmailTransport.CreateMessage(smtp, "person@life.test", null!);

        Assert.Throws<ArgumentNullException>(action);
    }
}
