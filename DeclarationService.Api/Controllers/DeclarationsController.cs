using DeclarationService.Api.Contracts;
using DeclarationService.Application.Abstractions;
using DeclarationService.Application.Declarations;
using DeclarationService.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/declarations")]
public class DeclarationsController : ControllerBase
{
    private readonly IDeclarationRepository _repo;

    public DeclarationsController(IDeclarationRepository repo)
    {
        _repo = repo;
    }

    [HttpPost]
    public async Task<ActionResult<DeclarationDto>> Create(
        [FromBody] CreateDeclarationRequest request,
        CancellationToken ct)
    {
        var decl = new Declaration
        {
            TaxYear = request.TaxYear,
            CountryCode = request.CountryCode
        };

        var created = await _repo.AddAsync(decl, ct);

        return Ok(ToDto(created));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DeclarationDto>> Get(Guid id, CancellationToken ct)
    {
        var item = await _repo.GetAsync(id, ct);
        if (item is null) return NotFound();
        return Ok(ToDto(item));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeclarationDto>>> List(CancellationToken ct)
    {
        var items = await _repo.ListAsync(ct);
        return Ok(items.Select(ToDto).ToList());
    }

    private static DeclarationDto ToDto(Declaration d) =>
        new(d.Id, d.TaxYear, d.CountryCode, d.Status, d.CreatedAtUtc);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateDeclarationRequest request, CancellationToken ct)
    {
        var existing = await _repo.GetAsync(id, ct);
        if (existing is null) return NotFound();

        existing.TaxYear = request.TaxYear;
        existing.CountryCode = request.CountryCode;

        // понадобится метод UpdateAsync в репозитории — добавим ниже
        await _repo.UpdateAsync(existing, ct);

        return Ok(existing);
    }

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var existing = await _repo.GetAsync(id, ct);
        if (existing is null) return NotFound();

        existing.Status = "Submitted";
        await _repo.UpdateAsync(existing, ct);

        return Ok(existing);
    }


}
