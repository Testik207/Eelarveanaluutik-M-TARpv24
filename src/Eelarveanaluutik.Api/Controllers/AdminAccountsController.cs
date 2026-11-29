using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Controllers;

[ApiController]
[Authorize(Roles = nameof(UserRole.Admin))]
[Route("api/admin/accounts")]
public class AdminAccountsController(IAuthService authentication) : ControllerBase
{
    /// <summary>Create an Admin or Service account.</summary>
    [HttpPost]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Create(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var role = Enum.Parse<UserRole>(request.Role);
        var user = await authentication.CreateAccountAsync(request, role, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, user);
    }
}
