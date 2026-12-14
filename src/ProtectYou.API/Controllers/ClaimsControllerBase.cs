using Microsoft.AspNetCore.Mvc;
using ProtectYou.Application.DTOs;

namespace ProtectYou.API.Controllers;

/// <summary>
/// Shared base for the claim controllers: the one place that turns a failed <see cref="ServiceResult{T}"/>
/// into a ProblemDetails response, so every claim endpoint keeps the same error contract. <c>[ApiController]</c>
/// is declared here once and inherited by every claim controller.
/// </summary>
[ApiController]
public abstract class ClaimsControllerBase : ControllerBase
{
    private const string ErrorCodeExtension = "code";

    /// <summary>
    /// Translates a failed service result: validation errors to 400 <see cref="ValidationProblemDetails"/>,
    /// not found to 404 and conflicts to 409 <see cref="ProblemDetails"/> carrying the error code.
    /// </summary>
    protected ActionResult ToErrorResult<T>(ServiceResult<T> result)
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
