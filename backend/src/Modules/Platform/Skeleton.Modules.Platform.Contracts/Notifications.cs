namespace Skeleton.Modules.Platform.Contracts;

public sealed record EmailMessage(IReadOnlyList<string> To, string Subject, string Body, bool IsHtml = true)
{
    public IReadOnlyList<string> Cc { get; init; } = [];
}

public enum EmailSendStatus { Sent, Skipped, Invalid, Unavailable }

/// <summary>
/// Sends e-mail. The default implementation only logs; the iauth integration sends through iauth (<c>Identity:Iauth:Features:Notifications</c>).
/// </summary>
public interface IEmailSender
{
    Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>Directory lookup of people who have not signed in yet (e.g. to grant roles in advance). Optional: iauth provides one.</summary>
public interface IPeopleDirectory
{
    Task<IReadOnlyList<ExternalIdentity>> SearchAsync(string term, int maxResults, CancellationToken cancellationToken);
}
