using Microsoft.AspNetCore.Mvc;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Services;

namespace ProtectYou.API.Controllers;

[ApiController]
[Route("api/v1/claims")]
public sealed class ClaimsController : ControllerBase
{
    private readonly IClaimService _claimService;

    public ClaimsController(IClaimService claimService)
    {
        _claimService = claimService;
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

        if (!result.Succeeded)
        {
            foreach ((string field, string[] messages) in result.ValidationErrors)
            {
                foreach (string message in messages)
                {
                    ModelState.AddModelError(field, message);
                }
            }

            return ValidationProblem(ModelState);
        }

        return Ok(result.Value);
    }
}
