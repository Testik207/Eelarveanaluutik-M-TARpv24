using System.Security.Claims;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Controllers;

[ApiController]
[Authorize(Roles = "User,Admin")]
[Route("api/budgets")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
public class BudgetsController(IBudgetService budgets) : ControllerBase
{
    /// <summary>Set or replace the current user's expense budget for a month in yyyy-MM format.</summary>
    [HttpPut("{month}")]
    [ProducesResponseType<MonthlyBudgetDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MonthlyBudgetDto>> Set(string month, BudgetRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var userId)) return Unauthorized();
        return Ok(await budgets.SetAsync(userId, month, request, cancellationToken));
    }

    /// <summary>Get monthly income, expenses, balance and remaining expense budget for the current user.</summary>
    /// <remarks>Month uses yyyy-MM. BudgetAmount and RemainingBudget are null until a budget is set. IsOverBudget is true when expenses exceed that budget.</remarks>
    [HttpGet("{month}/summary")]
    [ProducesResponseType<MonthlySummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MonthlySummaryDto>> Summary(string month, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var userId)) return Unauthorized();
        return Ok(await budgets.GetSummaryAsync(userId, month, cancellationToken));
    }
}
