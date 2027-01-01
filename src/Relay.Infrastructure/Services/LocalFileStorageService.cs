using Relay.Application.Abstractions;
using Relay.Application.Common.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Relay.Infrastructure.Services;

public sealed class LocalFileStorageService : IFileStorageService
{
    private readonly string _rootDirectory;

    public LocalFileStorageService(IOptions<FileStorageOptions> options, IHostEnvironment environment)
    {
        var configured = string.IsNullOrWhiteSpace(options.Value.RootPath)
            ? "App_Data/uploads"
            : options.Value.RootPath;

        _rootDirectory = Path.IsPathRooted(configured)
            ? Path.GetFullPath(configured)
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, configured));

        Directory.CreateDirectory(_rootDirectory);
    }

    public async Task<string> SaveAsync(Guid organizationId, Stream content, string extension, CancellationToken cancellationToken = default)
    {
        var safeExt = SanitizeExtension(extension);
        var storedFileName = $"{Guid.NewGuid():N}{safeExt}";
        var orgFolder = ResolveOrgDirectory(organizationId);
        Directory.CreateDirectory(orgFolder);

        var targetPath = ResolveSafePath(orgFolder, storedFileName);
        await using var fileStream = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        await content.CopyToAsync(fileStream, cancellationToken);

        return storedFileName;
    }

    public Task<Stream?> OpenReadAsync(Guid organizationId, string storedFileName, CancellationToken cancellationToken = default)
    {
        var orgFolder = ResolveOrgDirectory(organizationId);
        var safePath = ResolveSafePath(orgFolder, storedFileName);

        if (!File.Exists(safePath))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(safePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(Guid organizationId, string storedFileName, CancellationToken cancellationToken = default)
    {
        var orgFolder = ResolveOrgDirectory(organizationId);
        var safePath = ResolveSafePath(orgFolder, storedFileName);

        if (File.Exists(safePath))
            File.Delete(safePath);

        return Task.CompletedTask;
    }

    private string ResolveOrgDirectory(Guid organizationId)
    {
        var dir = Path.GetFullPath(Path.Combine(_rootDirectory, organizationId.ToString("N")));
        if (!dir.StartsWith(_rootDirectory, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Resolved storage path escapes root directory.");
        return dir;
    }

    private static string ResolveSafePath(string orgFolder, string storedFileName)
    {
        var fileOnly = Path.GetFileName(storedFileName);
        if (string.IsNullOrWhiteSpace(fileOnly) || fileOnly != storedFileName || fileOnly.Contains("..", StringComparison.Ordinal))
            throw new InvalidOperationException("Invalid stored file name (path traversal blocked).");

        var fullPath = Path.GetFullPath(Path.Combine(orgFolder, fileOnly));
        if (!fullPath.StartsWith(orgFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Resolved file path escapes organization directory.");

        return fullPath;
    }

    private static string SanitizeExtension(string extension)
    {
        var ext = Path.GetExtension(extension ?? string.Empty).ToLowerInvariant();
        var cleaned = new string(ext.Where(c => char.IsLetterOrDigit(c) || c == '.').ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? ".bin" : cleaned;
    }
}
