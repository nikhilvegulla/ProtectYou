using ProtectYou.Application.Common;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Errors;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Application.Mappings;
using ProtectYou.Application.Rules;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Services;

public sealed class ClaimDocumentService : IClaimDocumentService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDocumentStorage _storage;
    private readonly IUserContext _userContext;
    private readonly UploadDocumentRequestValidator _validator;

    public ClaimDocumentService(
        IUnitOfWork unitOfWork,
        IDocumentStorage storage,
        IUserContext userContext,
        UploadDocumentRequestValidator validator)
    {
        _unitOfWork = unitOfWork;
        _storage = storage;
        _userContext = userContext;
        _validator = validator;
    }

    public async Task<ServiceResult<ClaimDocumentItem>> UploadAsync(
        Guid claimId, UploadDocumentRequest request, CancellationToken cancellationToken = default)
    {
        Guid? actingUserId = _userContext.UserId;
        IReadOnlyDictionary<string, string[]> errors = _validator.Validate(claimId, request, actingUserId);

        if (errors.Count > 0)
        {
            return ServiceResult<ClaimDocumentItem>.Invalid(errors);
        }

        if (!await ActingAdjuster.IsValidAsync(_unitOfWork, actingUserId!.Value, cancellationToken))
        {
            return ActingAdjuster.Invalid<ClaimDocumentItem>();
        }

        if (await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken) is null)
        {
            return ServiceResult<ClaimDocumentItem>.NotFound(ClaimErrors.NotFound(claimId));
        }

        string fileName = DocumentFileRules.ToDisplayName(request.FileName!);
        DocumentFileType type = DocumentFileRules.GetType(fileName)!;
        Stream content = request.Content!;

        if (!await HasSignatureAsync(content, type, cancellationToken))
        {
            return ServiceResult<ClaimDocumentItem>.Invalid(
                UploadDocumentRequestValidator.FileKey,
                $"The file's content is not a valid {type.DisplayName}, although its name says it is.");
        }

        // The physical name is server-generated: the uploader's name is metadata only. If the write fails, the
        // exception propagates and no metadata is recorded.
        string storedFileName = $"{Guid.NewGuid():N}{Path.GetExtension(fileName).ToLowerInvariant()}";
        string storageKey = await _storage.SaveAsync(claimId, storedFileName, content, cancellationToken);

        var document = new Document
        {
            ClaimId = claimId,
            FileName = fileName,
            StoredFileName = storedFileName,
            ContentType = type.ContentType,
            FileSize = request.Length,
            StoragePath = storageKey,
            UploadedBy = actingUserId.Value
        };

        try
        {
            await _unitOfWork.Documents.CreateAsync(document, cancellationToken);
        }
        catch
        {
            // The metadata was not recorded, so the file must not stay behind as an orphan.
            await _storage.DeleteAsync(storageKey, CancellationToken.None);
            throw;
        }

        return ServiceResult<ClaimDocumentItem>.Success(ClaimMappings.ToDocumentItem(document));
    }

    public async Task<ServiceResult<IReadOnlyList<ClaimDocumentItem>>> GetDocumentsAsync(
        Guid claimId, CancellationToken cancellationToken = default)
    {
        if (claimId == Guid.Empty)
        {
            return ServiceResult<IReadOnlyList<ClaimDocumentItem>>.Invalid("ClaimId", "ClaimId must not be an empty GUID.");
        }

        if (await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken) is null)
        {
            return ServiceResult<IReadOnlyList<ClaimDocumentItem>>.NotFound(ClaimErrors.NotFound(claimId));
        }

        IReadOnlyList<Document> documents = await _unitOfWork.Documents.GetByClaimIdAsync(claimId, cancellationToken);

        // The repository returns oldest first; the list endpoint shows the newest first, like payments and history.
        return ServiceResult<IReadOnlyList<ClaimDocumentItem>>.Success(
            documents.Reverse().Select(ClaimMappings.ToDocumentItem).ToList());
    }

    public async Task<ServiceResult<DocumentDownload>> DownloadAsync(
        Guid claimId, Guid documentId, CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>();

        if (claimId == Guid.Empty)
        {
            errors["ClaimId"] = ["ClaimId must not be an empty GUID."];
        }

        if (documentId == Guid.Empty)
        {
            errors["DocumentId"] = ["DocumentId must not be an empty GUID."];
        }

        if (errors.Count > 0)
        {
            return ServiceResult<DocumentDownload>.Invalid(errors);
        }

        Document? document = await _unitOfWork.Documents.GetByIdAsync(documentId, cancellationToken);

        // A document of another claim is reported exactly like a missing one, so IDs cannot be probed across claims.
        if (document is null || document.ClaimId != claimId)
        {
            return ServiceResult<DocumentDownload>.NotFound(ClaimErrors.DocumentNotFound(claimId, documentId));
        }

        Stream? content = await _storage.OpenReadAsync(document.StoragePath, cancellationToken);

        if (content is null)
        {
            return ServiceResult<DocumentDownload>.NotFound(ClaimErrors.DocumentFileMissing(documentId));
        }

        return ServiceResult<DocumentDownload>.Success(new DocumentDownload
        {
            Content = content,
            FileName = document.FileName,
            ContentType = document.ContentType
        });
    }

    /// <summary>Reads the first bytes, compares them with the type's signature, then rewinds for storage.</summary>
    private static async Task<bool> HasSignatureAsync(Stream content, DocumentFileType type, CancellationToken cancellationToken)
    {
        if (!content.CanSeek)
        {
            throw new InvalidOperationException("The upload stream must be seekable so its signature can be checked.");
        }

        content.Position = 0;
        byte[] header = new byte[DocumentFileRules.SignatureLength];
        int read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        content.Position = 0;

        return type.MatchesSignature(header.AsSpan(0, read));
    }
}
