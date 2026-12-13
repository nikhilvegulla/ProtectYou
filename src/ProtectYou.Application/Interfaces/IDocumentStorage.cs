namespace ProtectYou.Application.Interfaces;

/// <summary>
/// Stores document files outside the database. A file is addressed by an opaque, server-generated storage key
/// (a relative path under the storage root, for example <c>3f2c…/9a1b….pdf</c>); callers never supply or see a
/// physical path. Files are immutable: nothing is overwritten.
/// </summary>
public interface IDocumentStorage
{
    /// <summary>
    /// Writes <paramref name="content"/> as a new file for the claim, named <paramref name="storedFileName"/>.
    /// Fails, without replacing anything, if a file with that key already exists; a partly written file is
    /// removed before the exception is rethrown.
    /// </summary>
    /// <returns>The storage key to keep with the document's metadata.</returns>
    Task<string> SaveAsync(Guid claimId, string storedFileName, Stream content, CancellationToken cancellationToken = default);

    /// <returns>The file for reading, or <c>null</c> when no file exists for the key (or the key is not a valid one).</returns>
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);

    /// <summary>Removes the file, if it exists. Used only to undo a save whose metadata could not be recorded.</summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
}
