namespace Relay.Application.Abstractions;

public interface IFileStorageService
{
    Task<string> SaveAsync(Guid organizationId, Stream content, string extension, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(Guid organizationId, string storedFileName, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid organizationId, string storedFileName, CancellationToken cancellationToken = default);
}
