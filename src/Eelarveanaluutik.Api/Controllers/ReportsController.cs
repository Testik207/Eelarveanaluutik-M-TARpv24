using System.Security.Claims;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Controllers;

[ApiController, Authorize, Route("api/reports/monthly")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
public class ReportsController(IReportService reports) : ControllerBase
{
    /// <summary>Create a saved report for a completed month. Service creates reports for all User and Admin accounts; other roles create only their own.</summary>
    /// <remarks>Existing reports are preserved. Repeated and concurrent requests do not create duplicates.</remarks>
    [HttpPost, Authorize(Roles = "User,Admin,Service")]
    [ProducesResponseType<MonthlyReportRunDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MonthlyReportRunDto>> Create(MonthlyReportRequest request, CancellationToken cancellationToken)
    {
        Guid? userId = null;
        if (!User.IsInRole("Service"))
        {
            if (!Guid.TryParse(User.FindFirstValue("sub"), out var id)) return Unauthorized();
            userId = id;
        }
        return Ok(await reports.CreateAsync(request.Month, userId, cancellationToken));
    }

    /// <summary>Get the current user's saved monthly report.</summary>
    [HttpGet("{month}"), Authorize(Roles = "User,Admin")]
    [ProducesResponseType<MonthlyReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MonthlyReportDto>> Get(string month, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var userId)) return Unauthorized();
        return Ok(await reports.GetAsync(userId, month, cancellationToken));
    }
}
