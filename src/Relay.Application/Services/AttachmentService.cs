using Relay.Application.Abstractions;
using Relay.Application.Common.Exceptions;
using Relay.Application.Common.Options;
using Relay.Application.DTOs.Tickets;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Relay.Application.Services;

public interface IAttachmentService
{
    Task<TicketAttachmentDto> UploadAsync(
        Guid ticketId,
        string originalFileName,
        string contentType,
        long sizeBytes,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<(Stream Content, string ContentType, string FileName)> DownloadAsync(
        Guid ticketId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);
}

public sealed class AttachmentService : IAttachmentService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".gif",
        ".pdf", ".txt", ".log", ".csv", ".json", ".zip", ".docx", ".xlsx"
    };

    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png", "image/jpeg", "image/webp", "image/gif",
        "application/pdf", "text/plain", "text/csv", "application/json",
        "application/zip", "application/x-zip-compressed",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/octet-stream"
    };

    private readonly IApplicationDbContext _db;
    private readonly IFileStorageService _storage;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantProvider _tenantProvider;
    private readonly IDateTimeProvider _clock;
    private readonly ITicketRealtimeNotifier _realtime;
    private readonly FileStorageOptions _options;

    public AttachmentService(
        IApplicationDbContext db,
        IFileStorageService storage,
        ICurrentUserService currentUser,
        ITenantProvider tenantProvider,
        IDateTimeProvider clock,
        ITicketRealtimeNotifier realtime,
        IOptions<FileStorageOptions> options)
    {
        _db = db;
        _storage = storage;
        _currentUser = currentUser;
        _tenantProvider = tenantProvider;
        _clock = clock;
        _realtime = realtime;
        _options = options.Value;
    }

    public async Task<TicketAttachmentDto> UploadAsync(
        Guid ticketId,
        string originalFileName,
        string contentType,
        long sizeBytes,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null || _currentUser.Role is null || !_tenantProvider.HasTenant)
            throw new UnauthorizedException("Authentication required.");

        var userId = _currentUser.UserId.Value;
        var orgId = _tenantProvider.OrganizationId!.Value;
        var role = _currentUser.Role.Value;

        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken)
            ?? throw new NotFoundException("Ticket not found.");

        if (role == UserRole.Customer && ticket.RequesterId != userId)
            throw new ForbiddenException("You do not have permission to upload files to this ticket.");

        if (sizeBytes <= 0)
            throw new ValidationAppException(new Dictionary<string, string[]> { ["file"] = ["File cannot be empty."] });

        if (sizeBytes > _options.MaxFileSizeBytes)
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["file"] = [$"File exceeds the maximum size limit of {_options.MaxFileSizeBytes / (1024 * 1024)} MB."]
            });

        var safeName = SanitizeFileName(originalFileName);
        var ext = Path.GetExtension(safeName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["file"] = [$"File type '{ext}' is not allowed."]
            });
        }

        if (string.IsNullOrWhiteSpace(contentType) || !AllowedMimeTypes.Contains(contentType))
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["file"] = [$"MIME type '{contentType}' is not allowed."]
            });
        }

        var uploader = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("User not found.");

        var storedFileName = await _storage.SaveAsync(orgId, content, ext, cancellationToken);
        var now = _clock.UtcNow;

        var attachment = new TicketAttachment
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            TicketId = ticketId,
            UploadedById = userId,
            FileName = safeName,
            StoredFileName = storedFileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            CreatedAtUtc = now
        };

        ticket.UpdatedAtUtc = now;

        _db.TicketAttachments.Add(attachment);
        _db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            TicketId = ticketId,
            ActorUserId = userId,
            ActorName = uploader.FullName,
            Action = AuditAction.AttachmentAdded,
            EntityType = nameof(TicketAttachment),
            EntityId = attachment.Id,
            NewValue = safeName,
            Summary = $"Attached file '{safeName}' to {ticket.TicketNumber}",
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(cancellationToken);

        var dto = new TicketAttachmentDto(
            attachment.Id,
            attachment.TicketId,
            attachment.FileName,
            attachment.ContentType,
            attachment.SizeBytes,
            TicketService.MapUserSummary(uploader),
            attachment.CreatedAtUtc);

        await _realtime.NotifyAttachmentAddedAsync(orgId, ticketId, dto, cancellationToken);
        return dto;
    }

    public async Task<(Stream Content, string ContentType, string FileName)> DownloadAsync(
        Guid ticketId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null || _currentUser.Role is null || !_tenantProvider.HasTenant)
            throw new UnauthorizedException("Authentication required.");

        var userId = _currentUser.UserId.Value;
        var orgId = _tenantProvider.OrganizationId!.Value;
        var role = _currentUser.Role.Value;

        var attachment = await _db.TicketAttachments
            .AsNoTracking()
            .Include(a => a.Ticket)
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException("Attachment not found.");

        if (role == UserRole.Customer && attachment.Ticket.RequesterId != userId)
            throw new ForbiddenException("You do not have permission to download this attachment.");

        var stream = await _storage.OpenReadAsync(orgId, attachment.StoredFileName, cancellationToken)
            ?? throw new NotFoundException("Attachment file could not be found in storage.");

        return (stream, attachment.ContentType, attachment.FileName);
    }

    private static string SanitizeFileName(string fileName)
    {
        var baseName = Path.GetFileName(fileName ?? "attachment");
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(baseName.Where(c => !invalid.Contains(c)).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
            cleaned = "attachment";
        return cleaned.Length > 180 ? cleaned[^180..] : cleaned;
    }
}
