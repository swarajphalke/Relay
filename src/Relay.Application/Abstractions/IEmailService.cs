namespace Relay.Application.Abstractions;

public interface IEmailService
{
    Task QueueAsync(
        Guid organizationId,
        string toEmail,
        string subject,
        string body,
        string? correlationType = null,
        Guid? correlationId = null,
        CancellationToken cancellationToken = default);

    Task SendPendingAsync(int batchSize = 20, CancellationToken cancellationToken = default);
}
