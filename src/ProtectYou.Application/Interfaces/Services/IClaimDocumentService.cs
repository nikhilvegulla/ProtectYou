using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Interfaces.Services;

/// <summary>Documents attached to a claim: upload, list and download. Documents are never edited or deleted.</summary>
public interface IClaimDocumentService
{
    /// <summary>Validates the file, stores it and records its metadata; the stored file is removed if recording fails.</summary>
    Task<ServiceResult<ClaimDocumentItem>> UploadAsync(
        Guid claimId, UploadDocumentRequest request, CancellationToken cancellationToken = default);

    /// <returns>The claim's documents, newest first; <c>NotFound</c> when the claim does not exist.</returns>
    Task<ServiceResult<IReadOnlyList<ClaimDocumentItem>>> GetDocumentsAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <returns>
    /// The file, when the document exists and belongs to <paramref name="claimId"/>; <c>NotFound</c> otherwise,
    /// including when the metadata exists but its file does not.
    /// </returns>
    Task<ServiceResult<DocumentDownload>> DownloadAsync(Guid claimId, Guid documentId, CancellationToken cancellationToken = default);
}
