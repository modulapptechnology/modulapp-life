using System.Text;
using System.Text.RegularExpressions;
using Life.Application.Email;

namespace Life.Infrastructure.Email;

public sealed partial class EmailTemplateRenderer
{
    public const string DefaultLanguage = "es";

    private const string _brand = "ModulApp Life";

    private const string _fontFamily = "font-family:Arial,Helvetica,sans-serif;";

    private const string _primaryColor = "#4338CA";

    private static readonly string _newLine = Environment.NewLine;

    private static readonly HashSet<string> _languages = ["es", "en"];

    private static readonly Dictionary<string, Copy> _copies = new()
    {
        ["es"] = new Copy(
            "Si el botón no funciona, copia y pega este enlace en tu navegador:",
            "Mensaje automático de ModulApp Life. No respondas a este correo."),
        ["en"] = new Copy(
            "If the button does not work, copy and paste this link into your browser:",
            "Automated message from ModulApp Life. Please do not reply to this email."),
    };

    private static readonly Dictionary<(EmailTemplate Template, string Language), Template> _templates = new()
    {
        [(EmailTemplate.EmailVerification, "es")] = new Template(
            "Tu código de verificación",
            "Tu código para confirmar tu correo electrónico es:",
            ActionKind.Code,
            string.Empty,
            ["El código se puede usar una sola vez y vence en {minutes} minutos."]),
        [(EmailTemplate.EmailVerification, "en")] = new Template(
            "Your verification code",
            "Your code to confirm your email address is:",
            ActionKind.Code,
            string.Empty,
            ["The code can be used only once and expires in {minutes} minutes."]),
        [(EmailTemplate.PasswordReset, "es")] = new Template(
            "Recupera el acceso a tu cuenta",
            "Recibimos una solicitud para restablecer tu contraseña. Abre este enlace para elegir una nueva:",
            ActionKind.Link,
            "Restablecer contraseña",
            [
                "El enlace se puede usar una sola vez y vence en {minutes} minutos.",
                "Si no fuiste tú, ignora este mensaje: tu contraseña no cambiará.",
            ]),
        [(EmailTemplate.PasswordReset, "en")] = new Template(
            "Recover access to your account",
            "We received a request to reset your password. Open this link to choose a new one:",
            ActionKind.Link,
            "Reset password",
            [
                "The link can be used only once and expires in {minutes} minutes.",
                "If it was not you, ignore this message: your password will not change.",
            ]),
        [(EmailTemplate.PasswordChanged, "es")] = new Template(
            "Cambiaste tu contraseña",
            "La contraseña de tu cuenta se cambió y se cerraron tus otras sesiones.",
            ActionKind.None,
            string.Empty,
            ["Si no fuiste tú, recupera el acceso a tu cuenta de inmediato desde la opción de recuperación."]),
        [(EmailTemplate.PasswordChanged, "en")] = new Template(
            "You changed your password",
            "Your account password was changed and your other sessions were closed.",
            ActionKind.None,
            string.Empty,
            ["If it was not you, recover access to your account right away from the recovery option."]),
        [(EmailTemplate.WorkspaceInvitation, "es")] = new Template(
            "Te invitaron a un espacio de trabajo",
            "{inviter} te invitó a unirte al espacio de trabajo {workspace}. Abre este enlace para responder:",
            ActionKind.Link,
            "Ver invitación",
            [
                "El enlace se puede usar una sola vez y vence en {days} días.",
                "Para aceptarla debes iniciar sesión con este mismo correo electrónico.",
                "Si no esperabas esta invitación, ignora este mensaje.",
            ]),
        [(EmailTemplate.WorkspaceInvitation, "en")] = new Template(
            "You were invited to a workspace",
            "{inviter} invited you to join the workspace {workspace}. Open this link to reply:",
            ActionKind.Link,
            "View invitation",
            [
                "The link can be used only once and expires in {days} days.",
                "To accept it you must sign in with this same email address.",
                "If you were not expecting this invitation, ignore this message.",
            ]),
    };

    public static string ResolveLanguage(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return DefaultLanguage;
        }

        var separator = locale.AsSpan().IndexOfAny('-', '_');
        var language = (separator < 0 ? locale : locale[..separator]).Trim().ToLowerInvariant();

        return _languages.Contains(language) ? language : DefaultLanguage;
    }

    public RenderedEmail Render(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var language = ResolveLanguage(message.Locale);
        var template = _templates[(message.Template, language)];
        var copy = _copies[language];

        return new RenderedEmail(
            Fill(template.Subject, message.Values, text => text),
            BuildText(template, copy, message.Values),
            BuildHtml(template, copy, message.Values, language));
    }

    private static string BuildText(Template template, Copy copy, IReadOnlyDictionary<string, string> values)
    {
        var lines = new List<string> { _brand, string.Empty, Fill(template.Intro, values, text => text) };

        if (template.Action != ActionKind.None)
        {
            lines.Add(string.Empty);
            lines.Add(ActionValue(template, values));
        }

        lines.Add(string.Empty);
        lines.AddRange(template.Details.Select(detail => Fill(detail, values, text => text)));
        lines.Add(string.Empty);
        lines.Add(copy.Footer);

        return string.Join(_newLine, lines);
    }

    private static string BuildHtml(
        Template template,
        Copy copy,
        IReadOnlyDictionary<string, string> values,
        string language)
    {
        var html = new StringBuilder();

        html.Append("<!DOCTYPE html>")
            .Append($"<html lang=\"{language}\"><head>")
            .Append("<meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">")
            .Append($"<title>{Encode(Fill(template.Subject, values, text => text))}</title>")
            .Append("</head><body style=\"margin:0;padding:0;background-color:#F3F4F6;\">")
            .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" ")
            .Append("style=\"background-color:#F3F4F6;\"><tr><td align=\"center\" style=\"padding:24px 12px;\">")
            .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" ")
            .Append("style=\"max-width:560px;background-color:#FFFFFF;border:1px solid #E5E7EB;")
            .Append("border-radius:12px;\">")
            .Append($"<tr><td align=\"center\" style=\"background-color:{_primaryColor};padding:28px 32px;")
            .Append($"border-bottom:4px solid #818CF8;border-radius:12px 12px 0 0;{_fontFamily}")
            .Append($"font-size:26px;font-weight:bold;letter-spacing:1px;color:#FFFFFF;\">{_brand}</td></tr>")
            .Append($"<tr><td style=\"padding:40px 36px 32px 36px;{_fontFamily}")
            .Append("font-size:16px;line-height:26px;color:#374151;\">")
            .Append("<h1 style=\"margin:0 0 20px 0;font-size:22px;line-height:30px;color:#111827;\">")
            .Append($"{Encode(Fill(template.Subject, values, text => text))}</h1>")
            .Append($"<p style=\"margin:0 0 28px 0;\">{Fill(template.Intro, values, Encode)}</p>");

        AppendAction(html, template, copy, values);

        foreach (var detail in template.Details)
        {
            html.Append($"<p style=\"margin:0 0 12px 0;color:#4B5563;\">{Fill(detail, values, Encode)}</p>");
        }

        html.Append("</td></tr>")
            .Append($"<tr><td style=\"padding:16px 32px;border-top:1px solid #E5E7EB;{_fontFamily}")
            .Append($"font-size:12px;line-height:18px;color:#6B7280;\">{Encode(copy.Footer)}</td></tr>")
            .Append("</table></td></tr></table></body></html>");

        return html.ToString();
    }

    private static void AppendAction(
        StringBuilder html,
        Template template,
        Copy copy,
        IReadOnlyDictionary<string, string> values)
    {
        var rawValue = ActionValue(template, values);

        switch (template.Action)
        {
            case ActionKind.Code:
                html.Append("<p style=\"margin:0 0 28px 0;padding:20px 16px;text-align:center;")
                    .Append("background-color:#EEF2FF;border:2px dashed #818CF8;border-radius:10px;")
                    .Append("font-family:'Courier New',Courier,monospace;font-size:38px;font-weight:bold;")
                    .Append($"letter-spacing:8px;color:{_primaryColor};\">{Encode(rawValue)}</p>");
                break;
            case ActionKind.Link:
                AppendLink(html, template, copy, rawValue);
                break;
        }
    }

    private static void AppendLink(StringBuilder html, Template template, Copy copy, string link)
    {
        var encodedLink = Encode(link);

        if (IsWebLink(link))
        {
            html.Append("<p style=\"margin:0 0 28px 0;text-align:center;\">")
                .Append($"<a href=\"{encodedLink}\" style=\"display:inline-block;padding:16px 36px;")
                .Append($"background-color:{_primaryColor};border-radius:10px;{_fontFamily}font-size:17px;")
                .Append("font-weight:bold;color:#FFFFFF;text-decoration:none;\">")
                .Append($"{Encode(template.ButtonLabel)}</a></p>");
        }

        html.Append($"<p style=\"margin:0 0 8px 0;font-size:14px;color:#4B5563;\">{Encode(copy.LinkHint)}</p>")
            .Append("<p style=\"margin:0 0 24px 0;font-size:14px;word-break:break-all;color:#111827;\">")
            .Append(encodedLink)
            .Append("</p>");
    }

    private static string ActionValue(Template template, IReadOnlyDictionary<string, string> values)
    {
        var key = template.Action == ActionKind.Code ? EmailValueKeys.Code : EmailValueKeys.Link;

        return values.TryGetValue(key, out var value) ? value : string.Empty;
    }

    private static bool IsWebLink(string link)
    {
        return Uri.TryCreate(link, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }

    private static string Encode(string text)
    {
        return text
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&#39;", StringComparison.Ordinal);
    }

    private static string Fill(
        string text,
        IReadOnlyDictionary<string, string> values,
        Func<string, string> encode)
    {
        return Placeholder().Replace(
            text,
            match => values.TryGetValue(match.Groups["key"].Value, out var value) ? encode(value) : match.Value);
    }

    [GeneratedRegex(@"\{(?<key>[a-z]+)\}")]
    private static partial Regex Placeholder();

    private enum ActionKind
    {
        None,
        Code,
        Link,
    }

    private sealed record Template(
        string Subject,
        string Intro,
        ActionKind Action,
        string ButtonLabel,
        string[] Details);

    private sealed record Copy(string LinkHint, string Footer);
}
