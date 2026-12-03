using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Controllers;

public class ImportUploadRequest
{
    [Required]
    public IFormFile File { get; set; } = null!;
}

[ApiController, Authorize, Route("api/imports")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class ImportsController(IImportService imports, IImportProcessor processor) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw new InvalidCredentialsException();

    /// <summary>Upload a UTF-8 CSV and queue its rows for processing.</summary>
    /// <remarks>Multipart field: file. Maximum 2 MiB and 10000 rows. Required columns: date,amount,type,description. Optional column: category.</remarks>
    [HttpPost, Authorize(Roles = "User,Admin"), Consumes("multipart/form-data")]
    [RequestSizeLimit(CsvImportParser.MaxBytes + 65536), RequestFormLimits(MultipartBodyLengthLimit = CsvImportParser.MaxBytes + 65536)]
    [ProducesResponseType<ImportDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<ImportDto>> Upload([FromForm] ImportUploadRequest request, CancellationToken cancellationToken)
    {
        await using var stream = request.File.OpenReadStream();
        var import = await imports.UploadAsync(UserId, request.File.FileName, request.File.Length, stream, cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id = import.Id }, import);
    }

    /// <summary>Get the current user's import progress and up to 50 row errors.</summary>
    [HttpGet("{id:guid}"), Authorize(Roles = "User,Admin")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await imports.GetAsync(UserId, id, cancellationToken));

    /// <summary>Get up to 20 queued imports, oldest first, for the background service.</summary>
    [HttpGet("pending"), Authorize(Roles = "Service")]
    [ProducesResponseType<IReadOnlyList<PendingImportDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PendingImportDto>>> Pending(CancellationToken cancellationToken) =>
        Ok(await processor.ListPendingAsync(cancellationToken));

    /// <summary>Process up to 100 pending CSV rows for the background service.</summary>
    /// <remarks>Each batch commits progress and transactions together. Retrying a completed batch never reimports processed rows.</remarks>
    [HttpPost("{id:guid}/process-batch"), Authorize(Roles = "Service")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportDto>> Process(Guid id, [FromQuery, Range(1, 100)] int size = 100, CancellationToken cancellationToken = default) =>
        Ok(await processor.ProcessBatchAsync(id, size, cancellationToken));
}
