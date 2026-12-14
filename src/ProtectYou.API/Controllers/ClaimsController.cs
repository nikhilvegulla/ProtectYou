using Microsoft.AspNetCore.Mvc;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Services;

namespace ProtectYou.API.Controllers;

/// <summary>Claim caseload, details, status, financial assessment, approval and history.</summary>
[Route("api/v1/claims")]
public sealed class ClaimsController : ClaimsControllerBase
{
    private readonly IClaimService _claimService;
    private readonly IClaimDetailsService _claimDetailsService;
    private readonly IClaimStatusService _claimStatusService;
    private readonly IClaimFinancialService _claimFinancialService;

    public ClaimsController(
        IClaimService claimService,
        IClaimDetailsService claimDetailsService,
        IClaimStatusService claimStatusService,
        IClaimFinancialService claimFinancialService)
    {
        _claimService = claimService;
        _claimDetailsService = claimDetailsService;
        _claimStatusService = claimStatusService;
        _claimFinancialService = claimFinancialService;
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
}
