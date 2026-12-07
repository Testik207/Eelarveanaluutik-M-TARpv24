using System.Security.Claims;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Controllers;

[ApiController, Authorize(Roles = "User,Admin"), Route("api/analytics")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class AnalyticsController(IAnalyticsService analytics) : ControllerBase
{
    /// <summary>Get the current user's category expenses and a six-month spending series ending in the selected month.</summary>
    [HttpGet("spending"), ProducesResponseType<SpendingAnalyticsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SpendingAnalyticsDto>> Spending([FromQuery] string month, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var userId)) return Unauthorized();
        return Ok(await analytics.GetSpendingAsync(userId, month, cancellationToken));
    }

    /// <summary>Forecast next month's expenses from the current user's last three completed calendar months.</summary>
    /// <remarks>Current and future months are excluded. Months without expenses count as zero. Amount is null until transaction history reaches three completed months.</remarks>
    [HttpGet("forecast"), ProducesResponseType<ExpenseForecastDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ExpenseForecastDto>> Forecast(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var userId)) return Unauthorized();
        return Ok(await analytics.GetForecastAsync(userId, cancellationToken));
    }
}
