using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Interfaces.Repositories;

/// <summary>
/// Persistence for document metadata. Documents are immutable once attached, so there is no update or delete.
/// Storing the file itself is not handled here.
/// </summary>
public interface IDocumentRepository
{
    /// <returns>The document, or <c>null</c> if it does not exist.</returns>
    Task<Document?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default);

    /// <returns>The claim's documents, oldest first.</returns>
    Task<IReadOnlyList<Document>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts the metadata. A new <see cref="Document.DocumentId"/> is generated when it is empty.
    /// <see cref="Document.UploadedOn"/> (UTC) is set from the database.
    /// </summary>
    Task CreateAsync(Document document, CancellationToken cancellationToken = default);
}
