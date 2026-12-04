namespace Life.Infrastructure.Email;

public sealed record RenderedEmail(string Subject, string TextBody, string HtmlBody);
