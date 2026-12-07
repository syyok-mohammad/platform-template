using SASO.InternalAuth.Client;
using SASO.InternalAuth.Contracts;
using Skeleton.Modules.Platform.Contracts;

namespace Skeleton.Integrations.Iauth;

/// <summary>People search through iauth's directory (<c>Identity:Iauth:Features:Directory</c>).</summary>
internal sealed class IauthPeopleDirectory(IInternalAuthClient client) : IPeopleDirectory
{
    public async Task<IReadOnlyList<ExternalIdentity>> SearchAsync(string term, int maxResults, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(term) || term.Trim().Length < 2) return [];
        var result = await client.SearchUsersAsync(term.Trim(), maxResults, activeOnly: true, cancellationToken).ConfigureAwait(false);
        return result is { IsFound: true, Data: { } users } ? [.. users.Select(IauthIdentityProvider.Map)] : [];
    }
}

/// <summary>E-mail through iauth (<c>Identity:Iauth:Features:Notifications</c>).</summary>
internal sealed class IauthEmailSender(IInternalAuthClient client) : IEmailSender
{
    public async Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var response = await client.SendEmailAsync(new SendEmailRequest
        {
            To = [.. message.To], Cc = [.. message.Cc], Subject = message.Subject, Body = message.Body, IsHtml = message.IsHtml
        }, cancellationToken).ConfigureAwait(false);
        return response.Status switch
        {
            SendEmailStatus.Sent => EmailSendStatus.Sent,
            SendEmailStatus.Invalid => EmailSendStatus.Invalid,
            SendEmailStatus.Skipped => EmailSendStatus.Skipped,
            _ => EmailSendStatus.Unavailable
        };
    }
}
