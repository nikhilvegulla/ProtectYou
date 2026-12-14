using Microsoft.AspNetCore.Mvc;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Application.Rules;

namespace ProtectYou.API.Controllers;

/// <summary>Documents attached to a claim: upload, list and download.</summary>
[Route("api/v1/claims")]
public sealed class ClaimDocumentsController : ClaimsControllerBase
{
    /// <summary>
    /// Request body limit for uploads: the 10 MB file limit plus room for the multipart framing. Larger bodies are
    /// refused by the server before the service sees them.
    /// </summary>
    private const long UploadRequestLimitBytes = DocumentUploadLimits.MaxRequestBytes;

    private readonly IClaimDocumentService _claimDocumentService;

    public ClaimDocumentsController(IClaimDocumentService claimDocumentService)
    {
        _claimDocumentService = claimDocumentService;
    }

    /// <summary>
    /// Uploads a PDF, JPEG or PNG (at most 10 MB) as <c>multipart/form-data</c> with the file in the <c>file</c> field.
    /// The file's content must match its type. Physical storage details are never returned.
    /// </summary>
    [HttpPost("{claimId}/documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadRequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadRequestLimitBytes)]
    [ProducesResponseType(typeof(ClaimDocumentItem), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimDocumentItem>> UploadDocumentAsync(
        Guid claimId,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        // The form reader buffers uploads above a small size to a temporary file, so this stream is seekable.
        await using Stream? content = file?.OpenReadStream();

        var request = new UploadDocumentRequest
        {
            FileName = file?.FileName,
            ContentType = file?.ContentType,
            Length = file?.Length ?? 0,
            Content = content
        };

        ServiceResult<ClaimDocumentItem> result =
            await _claimDocumentService.UploadAsync(claimId, request, cancellationToken);

        return result.Succeeded
            ? Created($"/api/v1/claims/{claimId}/documents/{result.Value!.DocumentId}/download", result.Value)
            : ToErrorResult(result);
    }

    /// <summary>Lists the claim's documents, newest first.</summary>
    [HttpGet("{claimId}/documents")]
    [ProducesResponseType(typeof(IReadOnlyList<ClaimDocumentItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ClaimDocumentItem>>> GetDocumentsAsync(
        Guid claimId, CancellationToken cancellationToken)
    {
        ServiceResult<IReadOnlyList<ClaimDocumentItem>> result =
            await _claimDocumentService.GetDocumentsAsync(claimId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>
    /// Downloads a document's file as an attachment. The document must belong to the claim in the route.
    /// </summary>
    [HttpGet("{claimId}/documents/{documentId}/download")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DownloadDocumentAsync(
        Guid claimId, Guid documentId, CancellationToken cancellationToken)
    {
        ServiceResult<DocumentDownload> result =
            await _claimDocumentService.DownloadAsync(claimId, documentId, cancellationToken);

        if (!result.Succeeded)
        {
            return ToErrorResult(result);
        }

        // The browser must not reinterpret the stored type (for example as HTML) when it opens the file.
        Response.Headers.XContentTypeOptions = "nosniff";
        DocumentDownload download = result.Value!;
        return File(download.Content, download.ContentType, download.FileName);
    }
}
