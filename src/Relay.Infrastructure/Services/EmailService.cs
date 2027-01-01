using System.Net;
using System.Net.Mail;
using Relay.Application.Abstractions;
using Relay.Application.Common.Options;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Relay.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Relay.Infrastructure.Services;

public sealed class EmailService : IEmailService
{
    private readonly RelayDbContext _db;
    private readonly SmtpOptions _smtpOptions;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<EmailService> _logger;

    public EmailService(
        RelayDbContext db,
        IOptions<SmtpOptions> smtpOptions,
        IDateTimeProvider clock,
        ILogger<EmailService> logger)
    {
        _db = db;
        _smtpOptions = smtpOptions.Value;
        _clock = clock;
        _logger = logger;
    }

    public async Task QueueAsync(
        Guid organizationId,
        string toEmail,
        string subject,
        string body,
        string? correlationType = null,
        Guid? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var message = new EmailOutboxMessage
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            ToEmail = toEmail.Trim(),
            Subject = subject.Trim(),
            Body = body.Trim(),
            Status = _smtpOptions.Enabled ? EmailOutboxStatus.Pending : EmailOutboxStatus.Sent,
            AttemptCount = _smtpOptions.Enabled ? 0 : 1,
            SentAtUtc = _smtpOptions.Enabled ? null : now,
            CorrelationType = correlationType,
            CorrelationId = correlationId,
            CreatedAtUtc = now
        };

        _db.EmailOutboxMessages.Add(message);
        await _db.SaveChangesAsync(cancellationToken);

        if (!_smtpOptions.Enabled)
        {
            _logger.LogInformation(
                "[DEV EMAIL OUTBOX] To={ToEmail} | Subject={Subject} | Correlation={CorrelationType}:{CorrelationId}",
                message.ToEmail, message.Subject, correlationType, correlationId);
        }
    }

    public async Task SendPendingAsync(int batchSize = 20, CancellationToken cancellationToken = default)
    {
        if (!_smtpOptions.Enabled || string.IsNullOrWhiteSpace(_smtpOptions.Host))
            return;

        var pending = await _db.EmailOutboxMessages
            .IgnoreQueryFilters()
            .Where(m => m.Status == EmailOutboxStatus.Pending && m.AttemptCount < 5)
            .OrderBy(m => m.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
            return;

        using var client = new SmtpClient(_smtpOptions.Host, _smtpOptions.Port)
        {
            EnableSsl = _smtpOptions.UseSsl,
            Credentials = new NetworkCredential(_smtpOptions.Username, _smtpOptions.Password)
        };

        foreach (var msg in pending)
        {
            msg.AttemptCount++;
            try
            {
                using var mail = new MailMessage(
                    new MailAddress(_smtpOptions.FromAddress, _smtpOptions.FromName),
                    new MailAddress(msg.ToEmail))
                {
                    Subject = msg.Subject,
                    Body = msg.Body,
                    IsBodyHtml = false
                };

                await client.SendMailAsync(mail, cancellationToken);
                msg.Status = EmailOutboxStatus.Sent;
                msg.SentAtUtc = _clock.UtcNow;
                msg.LastError = null;
            }
            catch (Exception ex)
            {
                msg.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
                if (msg.AttemptCount >= 5)
                    msg.Status = EmailOutboxStatus.Failed;

                _logger.LogError(ex, "Failed sending outbox email {EmailId} to {ToEmail}", msg.Id, msg.ToEmail);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
