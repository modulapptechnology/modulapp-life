using Life.Application.Email;
using Life.Infrastructure.Email;

namespace Life.Infrastructure.Tests.Email;

public class EmailTemplateRendererTests
{
    private static readonly Dictionary<string, string> _values = new()
    {
        [EmailValueKeys.Code] = "123456",
        [EmailValueKeys.Minutes] = "15",
    };

    private readonly EmailTemplateRenderer _renderer = new();

    private static EmailMessage Build(string? locale)
    {
        return new EmailMessage("person@life.test", EmailTemplate.EmailVerification, _values, locale);
    }

    [Theory]
    [InlineData("es", "Tu código de verificación")]
    [InlineData("es-CO", "Tu código de verificación")]
    [InlineData("en", "Your verification code")]
    [InlineData("en-US", "Your verification code")]
    [InlineData("EN_gb", "Your verification code")]
    public void Render_WithASupportedLocale_UsesThatLanguage(string locale, string subject)
    {
        var message = Build(locale);

        var rendered = _renderer.Render(message);

        Assert.Equal(subject, rendered.Subject);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("fr-FR")]
    [InlineData("*")]
    public void Render_WithoutASupportedLocale_UsesTheDefaultLanguage(string? locale)
    {
        var message = Build(locale);

        var rendered = _renderer.Render(message);

        Assert.Equal("Tu código de verificación", rendered.Subject);
    }

    [Theory]
    [InlineData("es", "Recupera el acceso a tu cuenta", "vence en 15 minutos")]
    [InlineData("en", "Recover access to your account", "expires in 15 minutes")]
    public void Render_WithThePasswordResetTemplate_FillsTheLinkAndTheMinutes(
        string locale,
        string subject,
        string expiration)
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Link] = "https://life.test/reset?token=abc",
            [EmailValueKeys.Minutes] = "15",
            [EmailValueKeys.Days] = "7",
            [EmailValueKeys.Workspace] = "Casa",
            [EmailValueKeys.Inviter] = "Ana",
        };
        var message = new EmailMessage("person@life.test", EmailTemplate.PasswordReset, values, locale);

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (subject, true, true, false),
            (
                rendered.Subject,
                rendered.TextBody.Contains("https://life.test/reset?token=abc", StringComparison.Ordinal),
                rendered.TextBody.Contains(expiration, StringComparison.Ordinal),
                rendered.TextBody.Contains('{', StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("es", "vence en 15 minutos")]
    [InlineData("en", "expires in 15 minutes")]
    public void Render_WithValues_ReplacesEveryPlaceholder(string locale, string expectedPart)
    {
        var message = Build(locale);

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (true, true, false),
            (
                rendered.TextBody.Contains("123456", StringComparison.Ordinal),
                rendered.TextBody.Contains(expectedPart, StringComparison.Ordinal),
                rendered.TextBody.Contains('{')));
    }

    [Theory]
    [InlineData(EmailTemplate.EmailVerification, "es")]
    [InlineData(EmailTemplate.EmailVerification, "en")]
    [InlineData(EmailTemplate.PasswordReset, "es")]
    [InlineData(EmailTemplate.PasswordReset, "en")]
    [InlineData(EmailTemplate.PasswordChanged, "es")]
    [InlineData(EmailTemplate.PasswordChanged, "en")]
    [InlineData(EmailTemplate.WorkspaceInvitation, "es")]
    [InlineData(EmailTemplate.WorkspaceInvitation, "en")]
    public void Render_WithEveryTemplateAndLanguage_ProducesSelfContainedHtmlAndPlainText(
        EmailTemplate template,
        string language)
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Code] = "123456",
            [EmailValueKeys.Link] = "https://life.test/reset?token=abc",
            [EmailValueKeys.Minutes] = "15",
            [EmailValueKeys.Days] = "7",
            [EmailValueKeys.Workspace] = "Casa",
            [EmailValueKeys.Inviter] = "Ana",
        };
        var message = new EmailMessage("person@life.test", template, values, language);

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (true, true, true, true, false, false, false, false),
            (
                rendered.HtmlBody.StartsWith("<!DOCTYPE html>", StringComparison.Ordinal),
                rendered.HtmlBody.Contains($"<html lang=\"{language}\">", StringComparison.Ordinal),
                rendered.HtmlBody.Contains("ModulApp Life", StringComparison.Ordinal),
                rendered.TextBody.Contains("ModulApp Life", StringComparison.Ordinal),
                rendered.HtmlBody.Contains('{'),
                rendered.TextBody.Contains('<'),
                rendered.HtmlBody.Contains("<script", StringComparison.OrdinalIgnoreCase),
                rendered.HtmlBody.Contains("<img", StringComparison.OrdinalIgnoreCase)));
    }

    [Theory]
    [InlineData("es", "Restablecer contraseña")]
    [InlineData("en", "Reset password")]
    public void Render_WithThePasswordResetTemplate_ShowsTheButtonAndTheLinkAsText(string locale, string label)
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Link] = "https://life.test/reset?a=1&token=abc",
            [EmailValueKeys.Minutes] = "15",
        };
        var message = new EmailMessage("person@life.test", EmailTemplate.PasswordReset, values, locale);

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (true, true, true),
            (
                rendered.HtmlBody.Contains(
                    "<a href=\"https://life.test/reset?a=1&amp;token=abc\"",
                    StringComparison.Ordinal),
                rendered.HtmlBody.Contains($">{label}</a>", StringComparison.Ordinal),
                rendered.HtmlBody.Contains(
                    "word-break:break-all;color:#111827;\">https://life.test/reset?a=1&amp;token=abc</p>",
                    StringComparison.Ordinal)));
    }

    [Fact]
    public void Render_WithAVerificationCode_ShowsItHighlightedInTheHtml()
    {
        var message = Build("en");

        var rendered = _renderer.Render(message);

        Assert.Contains("letter-spacing:8px;color:#4338CA;\">123456</p>", rendered.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_WithSpecialCharactersInTheValues_EscapesTheHtmlAndKeepsThePlainText()
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Code] = "<script>alert(\"x\")</script>&",
            [EmailValueKeys.Minutes] = "<b>15</b>",
        };
        var message = new EmailMessage("person@life.test", EmailTemplate.EmailVerification, values, "en");

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (false, false, true, true),
            (
                rendered.HtmlBody.Contains("<script>", StringComparison.Ordinal),
                rendered.HtmlBody.Contains("<b>15</b>", StringComparison.Ordinal),
                rendered.HtmlBody.Contains(
                    "&lt;script&gt;alert(&quot;x&quot;)&lt;/script&gt;&amp;",
                    StringComparison.Ordinal),
                rendered.TextBody.Contains("<script>alert(\"x\")</script>&", StringComparison.Ordinal)));
    }

    [Fact]
    public void Render_WithALinkThatBreaksOutOfTheAttribute_DoesNotInjectContent()
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Link] = "https://life.test/\" onclick=\"alert(1)",
            [EmailValueKeys.Minutes] = "15",
        };
        var message = new EmailMessage("person@life.test", EmailTemplate.PasswordReset, values, "en");

        var rendered = _renderer.Render(message);

        Assert.DoesNotContain("\" onclick=\"", rendered.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a link")]
    [InlineData("")]
    public void Render_WithALinkThatIsNotWeb_DoesNotShowTheButton(string link)
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Link] = link,
            [EmailValueKeys.Minutes] = "15",
        };
        var message = new EmailMessage("person@life.test", EmailTemplate.PasswordReset, values, "en");

        var rendered = _renderer.Render(message);

        Assert.DoesNotContain("<a href", rendered.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_WithAValueThatLooksLikeAPlaceholder_KeepsItLiteral()
    {
        var values = new Dictionary<string, string>
        {
            [EmailValueKeys.Code] = "{minutes}",
            [EmailValueKeys.Minutes] = "15",
        };
        var message = new EmailMessage("person@life.test", EmailTemplate.EmailVerification, values, "en");

        var rendered = _renderer.Render(message);

        Assert.Equal(
            (true, true),
            (
                rendered.TextBody.Contains("{minutes}", StringComparison.Ordinal),
                rendered.TextBody.Contains("expires in 15 minutes", StringComparison.Ordinal)));
    }

    [Fact]
    public void Render_WithNullMessage_ThrowsArgumentNullException()
    {
        var action = () => _renderer.Render(null!);

        Assert.Throws<ArgumentNullException>(action);
    }
}
