using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    /// <summary>Check whether the API process is running.</summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<ApiStatusDto>(StatusCodes.Status200OK)]
    public ActionResult<ApiStatusDto> Get()
    {
        return Ok(new ApiStatusDto
        {
            Name = "Eelarveanaluutik API",
            Status = "ok"
        });
    }
}
