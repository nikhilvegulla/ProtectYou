using ProtectYou.Application.Interfaces;

namespace ProtectYou.Infrastructure.Storage;

/// <summary>
/// Stores document files on the local disk under one root directory, outside anything the API serves.
/// A storage key is the path relative to the root, <c>{claimId:N}/{storedFileName}</c>; keys never contain
/// user-supplied names, and every key is checked to resolve inside the root before it is used.
/// </summary>
public sealed class LocalDocumentStorage : IDocumentStorage
{
    private const int BufferSize = 81920;

    private readonly string _rootPath;

    public LocalDocumentStorage(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("The document storage root path is required.", nameof(rootPath));
        }

        _rootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
    }

    /// <summary>The absolute root directory; used by the host for logging only, never sent to clients.</summary>
    public string RootPath => _rootPath;

    public async Task<string> SaveAsync(
        Guid claimId, string storedFileName, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (string.IsNullOrWhiteSpace(storedFileName)
            || storedFileName != Path.GetFileName(storedFileName)
            || storedFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("The stored file name must be a plain file name.", nameof(storedFileName));
        }

        string key = $"{claimId:N}/{storedFileName}";
        string fullPath = ResolveKey(key)
            ?? throw new InvalidOperationException("The storage key does not resolve inside the storage root.");

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        // CreateNew fails if the file exists, so an existing document can never be overwritten.
        await using (var target = new FileStream(
            fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, useAsync: true))
        {
            try
            {
                await content.CopyToAsync(target, BufferSize, cancellationToken);
                await target.FlushAsync(cancellationToken);
            }
            catch
            {
                await target.DisposeAsync();
                TryDelete(fullPath);
                throw;
            }
        }

        return key;
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        string? fullPath = ResolveKey(storageKey);

        if (fullPath is null || !File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        try
        {
            Stream stream = new FileStream(
                fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true);
            return Task.FromResult<Stream?>(stream);
        }
        catch (FileNotFoundException)
        {
            return Task.FromResult<Stream?>(null);
        }
        catch (DirectoryNotFoundException)
        {
            return Task.FromResult<Stream?>(null);
        }
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        string? fullPath = ResolveKey(storageKey);

        if (fullPath is not null)
        {
            TryDelete(fullPath);
        }

        return Task.CompletedTask;
    }

    /// <returns>The absolute path for <paramref name="storageKey"/>, or <c>null</c> when it is empty, rooted or escapes the root.</returns>
    private string? ResolveKey(string? storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || Path.IsPathRooted(storageKey))
        {
            return null;
        }

        string fullPath = Path.GetFullPath(Path.Combine(_rootPath, storageKey));
        string rootWithSeparator = _rootPath + Path.DirectorySeparatorChar;

        return fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) ? fullPath : null;
    }

    private static void TryDelete(string fullPath)
    {
        try
        {
            File.Delete(fullPath);
        }
        catch (IOException)
        {
            // Best effort: an orphaned file wastes space but is never listed or served without metadata.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
