using DeclarationService.Application.Declarations;
using DeclarationService.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Contracts = DeclarationService.Api.Contracts;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/declarations")]
public class DeclarationsController : ControllerBase
{
    private readonly IDeclarationService _service;

    public DeclarationsController(IDeclarationService service)
    {
        _service = service;
    }

    [HttpPost]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DeclarationDto>> Create(
        [FromBody] Contracts.CreateDeclarationRequest request,
        CancellationToken ct)
    {
        var appRequest = new CreateDeclarationRequest(
            request.TaxYear,
            request.CountryCode
        );
        try
        {
            var result = await _service.CreateAsync(appRequest, ct);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeclarationDto>> Get(Guid id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, ct);
        if (item is null) return NotFound();
        return Ok(item);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DeclarationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DeclarationDto>>> List(CancellationToken ct)
    {
        var items = await _service.ListAsync(ct);
        return Ok(items);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeclarationDto>> Update(
        Guid id,
        [FromBody] Contracts.UpdateDeclarationRequest request,
        CancellationToken ct)
    {
        try
        {
            var appRequest = new UpdateDeclarationRequest(
                request.TaxYear,
                request.CountryCode
            );
            var result = await _service.UpdateAsync(id, appRequest, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeclarationDto>> Submit(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await _service.SubmitAsync(id, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
