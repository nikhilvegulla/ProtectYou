using Microsoft.AspNetCore.Mvc;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Rules;
using ProtectYou.Application.Services;

namespace ProtectYou.API.Controllers;

[ApiController]
[Route("api/v1/claims")]
public sealed class ClaimsController : ControllerBase
{
    private const string ErrorCodeExtension = "code";

    private readonly IClaimService _claimService;
    private readonly IClaimDetailsService _claimDetailsService;
    private readonly IClaimStatusService _claimStatusService;
    private readonly IClaimFinancialService _claimFinancialService;
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const string IdempotentReplayedHeader = "Idempotent-Replayed";

    private readonly IClaimPaymentService _claimPaymentService;
    private readonly IClaimDocumentService _claimDocumentService;

    /// <summary>
    /// Request body limit for uploads: the 10 MB file limit plus room for the multipart framing. Larger bodies are
    /// refused by the server before the service sees them.
    /// </summary>
    private const long UploadRequestLimitBytes = DocumentUploadLimits.MaxRequestBytes;

    public ClaimsController(
        IClaimService claimService,
        IClaimDetailsService claimDetailsService,
        IClaimStatusService claimStatusService,
        IClaimFinancialService claimFinancialService,
        IClaimPaymentService claimPaymentService,
        IClaimDocumentService claimDocumentService)
    {
        _claimService = claimService;
        _claimDetailsService = claimDetailsService;
        _claimStatusService = claimStatusService;
        _claimFinancialService = claimFinancialService;
        _claimPaymentService = claimPaymentService;
        _claimDocumentService = claimDocumentService;
    }

    /// <summary>Lists claims page by page, newest first, with optional filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ClaimListItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ClaimListItem>>> GetClaimsAsync(
        [FromQuery] ClaimListQuery query,
        CancellationToken cancellationToken)
    {
        ServiceResult<PagedResult<ClaimListItem>> result = await _claimService.GetClaimsAsync(query, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>
    /// Counts the claims in each status that match the same filters as the list (without status and paging).
    /// </summary>
    /// <remarks>The literal route segment takes precedence over <c>{claimId}</c>.</remarks>
    [HttpGet("status-counts")]
    [ProducesResponseType(typeof(ClaimStatusCounts), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ClaimStatusCounts>> GetStatusCountsAsync(
        [FromQuery] ClaimStatusCountQuery query,
        CancellationToken cancellationToken)
    {
        ServiceResult<ClaimStatusCounts> result = await _claimService.GetStatusCountsAsync(query, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>
    /// Outstanding liability exposure of the open claims matching the same filters as the status counts,
    /// one entry per policy currency.
    /// </summary>
    /// <remarks>The literal route segment takes precedence over <c>{claimId}</c>.</remarks>
    [HttpGet("exposure-summary")]
    [ProducesResponseType(typeof(ClaimExposureSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ClaimExposureSummary>> GetExposureSummaryAsync(
        [FromQuery] ClaimStatusCountQuery query,
        CancellationToken cancellationToken)
    {
        ServiceResult<ClaimExposureSummary> result =
            await _claimService.GetExposureSummaryAsync(query, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>Returns one claim with its parties, policy, payment summary, documents and history.</summary>
    /// <remarks>
    /// The route has no <c>:guid</c> constraint on purpose: a malformed ID is a 400 (model binding),
    /// not a 404 for an unmatched route.
    /// </remarks>
    [HttpGet("{claimId}")]
    [ProducesResponseType(typeof(ClaimDetails), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimDetails>> GetClaimAsync(Guid claimId, CancellationToken cancellationToken)
    {
        ServiceResult<ClaimDetails> result = await _claimDetailsService.GetClaimDetailsAsync(claimId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>
    /// Moves the claim to a new status, if the claim lifecycle and the claim's amounts allow it.
    /// The acting adjuster is the current user (development: <c>DevelopmentUser:UserId</c>, or the
    /// <c>X-Adjuster-Id</c> header in the Development environment).
    /// </summary>
    [HttpPost("{claimId}/status")]
    [ProducesResponseType(typeof(ClaimStatusUpdateResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClaimStatusUpdateResult>> UpdateStatusAsync(
        Guid claimId,
        [FromBody] UpdateClaimStatusRequest request,
        CancellationToken cancellationToken)
    {
        ServiceResult<ClaimStatusUpdateResult> result =
            await _claimStatusService.UpdateStatusAsync(claimId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>
    /// Replaces the claim's estimated liability and repairer estimate. Allowed while the claim is
    /// UnderReview or PendingInformation.
    /// </summary>
    [HttpPut("{claimId}/financial-assessment")]
    [ProducesResponseType(typeof(ClaimFinancialAssessmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClaimFinancialAssessmentResult>> UpdateFinancialAssessmentAsync(
        Guid claimId,
        [FromBody] UpdateFinancialAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        ServiceResult<ClaimFinancialAssessmentResult> result =
            await _claimFinancialService.UpdateAssessmentAsync(claimId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>
    /// Approves the claim for an amount. The claim becomes Approved when the amount equals the estimated
    /// liability and PartiallyApproved when it is lower.
    /// </summary>
    [HttpPost("{claimId}/approval")]
    [ProducesResponseType(typeof(ClaimApprovalResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClaimApprovalResult>> ApproveAsync(
        Guid claimId,
        [FromBody] ApproveClaimRequest request,
        CancellationToken cancellationToken)
    {
        ServiceResult<ClaimApprovalResult> result = await _claimFinancialService.ApproveAsync(claimId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>
    /// Records a payment against the approved amount. A completed payment moves the claim to
    /// PartiallySettled or Settled.
    /// </summary>
    [HttpPost("{claimId}/payments")]
    [ProducesResponseType(typeof(RecordPaymentResult), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RecordPaymentResult>> RecordPaymentAsync(
        Guid claimId,
        [FromBody] RecordPaymentRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        ServiceResult<RecordPaymentResult> result =
            await _claimPaymentService.RecordPaymentAsync(claimId, request, idempotencyKey, cancellationToken);

        if (!result.Succeeded)
        {
            return ToErrorResult(result);
        }

        // A replay returns the original response and status code; the header tells the client nothing new was recorded.
        if (result.Value!.Replayed)
        {
            Response.Headers[IdempotentReplayedHeader] = "true";
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>
    /// Moves a Pending payment to Completed or Failed. A completion counts towards the settled amount and can
    /// move the claim to PartiallySettled or Settled. Completed and Failed are final.
    /// </summary>
    [HttpPost("{claimId}/payments/{paymentId}/status")]
    [ProducesResponseType(typeof(PaymentStatusUpdateResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentStatusUpdateResult>> UpdatePaymentStatusAsync(
        Guid claimId,
        Guid paymentId,
        [FromBody] UpdatePaymentStatusRequest request,
        CancellationToken cancellationToken)
    {
        ServiceResult<PaymentStatusUpdateResult> result =
            await _claimPaymentService.UpdatePaymentStatusAsync(claimId, paymentId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>Lists the claim's payments, newest first, with its approved, settled and remaining amounts.</summary>
    [HttpGet("{claimId}/payments")]
    [ProducesResponseType(typeof(ClaimPaymentHistory), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimPaymentHistory>> GetPaymentsAsync(Guid claimId, CancellationToken cancellationToken)
    {
        ServiceResult<ClaimPaymentHistory> result = await _claimPaymentService.GetPaymentsAsync(claimId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
    }

    /// <summary>Lists the claim's audit history, newest first.</summary>
    [HttpGet("{claimId}/history")]
    [ProducesResponseType(typeof(IReadOnlyList<ClaimHistoryItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ClaimHistoryItem>>> GetHistoryAsync(Guid claimId, CancellationToken cancellationToken)
    {
        ServiceResult<IReadOnlyList<ClaimHistoryItem>> result =
            await _claimDetailsService.GetHistoryAsync(claimId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result);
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

    /// <summary>
    /// Translates a failed service result: validation errors to 400 <see cref="ValidationProblemDetails"/>,
    /// not found to 404 and conflicts to 409 <see cref="ProblemDetails"/> carrying the error code.
    /// </summary>
    private ActionResult ToErrorResult<T>(ServiceResult<T> result)
    {
        switch (result.Status)
        {
            case ServiceResultStatus.Invalid:
                foreach ((string field, string[] messages) in result.ValidationErrors)
                {
                    foreach (string message in messages)
                    {
                        ModelState.AddModelError(field, message);
                    }
                }

                return ValidationProblem(ModelState);

            case ServiceResultStatus.NotFound:
                return ErrorProblem(StatusCodes.Status404NotFound, result.Error!);

            case ServiceResultStatus.Conflict:
                return ErrorProblem(StatusCodes.Status409Conflict, result.Error!);

            default:
                throw new InvalidOperationException($"No HTTP mapping for service result status '{result.Status}'.");
        }
    }

    private ObjectResult ErrorProblem(int statusCode, ServiceError error)
    {
        ObjectResult problem = Problem(detail: error.Detail, statusCode: statusCode, title: error.Title);
        ((ProblemDetails)problem.Value!).Extensions[ErrorCodeExtension] = error.Code;
        return problem;
    }
}
