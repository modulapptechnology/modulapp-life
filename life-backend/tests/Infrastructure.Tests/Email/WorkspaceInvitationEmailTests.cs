using Life.Application.Email;
using Life.Infrastructure.Email;

namespace Life.Infrastructure.Tests.Email;

public class WorkspaceInvitationEmailTests
{
    private readonly EmailTemplateRenderer _renderer = new();

    private static EmailMessage Build(string locale, string workspace = "Casa")
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Link] = "https://life.test/invitations/accept?token=abc",
            [EmailValueKeys.Days] = "7",
            [EmailValueKeys.Workspace] = workspace,
            [EmailValueKeys.Inviter] = "Ana",
        };

        return new EmailMessage("guest@life.test", EmailTemplate.WorkspaceInvitation, values, locale);
    }

    [Theory]
    [InlineData("es", "Te invitaron a un espacio de trabajo", "Ana te invitó a unirte al espacio de trabajo Casa", "vence en 7 días")]
    [InlineData("en", "You were invited to a workspace", "Ana invited you to join the workspace Casa", "expires in 7 days")]
    public void Render_WithTheInvitationTemplate_FillsTheInviterTheWorkspaceAndTheDays(
        string locale,
        string subject,
        string intro,
        string expiration)
    {
        var message = Build(locale);

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (subject, true, true, true, false),
            (
                rendered.Subject,
                rendered.TextBody.Contains(intro, StringComparison.Ordinal),
                rendered.TextBody.Contains(expiration, StringComparison.Ordinal),
                rendered.TextBody.Contains("https://life.test/invitations/accept?token=abc", StringComparison.Ordinal),
                rendered.TextBody.Contains('{', StringComparison.Ordinal)));
    }

    [Fact]
    public void Render_WithAWorkspaceNameWithMarkup_EscapesItInTheHtml()
    {
        var message = Build("es", "<script>alert(1)</script>");

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (false, true),
            (
                rendered.HtmlBody.Contains("<script>", StringComparison.OrdinalIgnoreCase),
                rendered.HtmlBody.Contains("&lt;script&gt;", StringComparison.Ordinal)));
    }
}
