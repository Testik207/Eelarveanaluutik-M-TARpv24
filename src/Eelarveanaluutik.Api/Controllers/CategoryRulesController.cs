using System.Security.Claims;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Controllers;

[ApiController, Authorize(Roles = "User,Admin"), Route("api/category-rules")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class CategoryRulesController(ICategoryRuleService rules) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw new InvalidCredentialsException();

    /// <summary>List the current user's category rules, highest priority first.</summary>
    [HttpGet, ProducesResponseType<IReadOnlyList<CategoryRuleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryRuleDto>>> List(CancellationToken cancellationToken) =>
        Ok(await rules.ListAsync(UserId, cancellationToken));

    /// <summary>Get one of the current user's category rules.</summary>
    [HttpGet("{id:guid}"), ProducesResponseType<CategoryRuleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryRuleDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await rules.GetAsync(UserId, id, cancellationToken));

    /// <summary>Create a keyword rule using one of the current user's categories.</summary>
    [HttpPost, ProducesResponseType<CategoryRuleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryRuleDto>> Create(CategoryRuleRequest request, CancellationToken cancellationToken)
    {
        var rule = await rules.CreateAsync(UserId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = rule.Id }, rule);
    }

    /// <summary>Replace a category rule.</summary>
    [HttpPut("{id:guid}"), ProducesResponseType<CategoryRuleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryRuleDto>> Update(Guid id, CategoryRuleRequest request, CancellationToken cancellationToken) =>
        Ok(await rules.UpdateAsync(UserId, id, request, cancellationToken));

    /// <summary>Delete one of the current user's rules.</summary>
    [HttpDelete("{id:guid}"), ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await rules.DeleteAsync(UserId, id, cancellationToken);
        return NoContent();
    }

    /// <summary>Find a category for a description using the current user's rules.</summary>
    /// <remarks>Matches substrings without case sensitivity. Higher priority wins, then longer keyword, then rule ID. Returns 204 when nothing matches.</remarks>
    [HttpPost("match"), ProducesResponseType<RuleMatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RuleMatchDto>> Match(RuleMatchRequest request, CancellationToken cancellationToken)
    {
        var match = await rules.MatchAsync(UserId, request, cancellationToken);
        return match is null ? NoContent() : Ok(match);
    }
}
