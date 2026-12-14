using Microsoft.AspNetCore.Mvc;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Services;

namespace ProtectYou.API.Controllers;

/// <summary>Payments against a claim's approved amount: record, list and change status.</summary>
[Route("api/v1/claims")]
public sealed class ClaimPaymentsController : ClaimsControllerBase
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const string IdempotentReplayedHeader = "Idempotent-Replayed";

    private readonly IClaimPaymentService _claimPaymentService;

    public ClaimPaymentsController(IClaimPaymentService claimPaymentService)
    {
        _claimPaymentService = claimPaymentService;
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
}
