using DeclarationService.Application.Abstractions;
using DeclarationService.Application.Declarations;
using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Services;

public class DeclarationService : IDeclarationService
{
    private readonly IDeclarationRepository _repository;

    public DeclarationService(IDeclarationRepository repository)
    {
        _repository = repository;
    }

    public async Task<DeclarationDto> CreateAsync(CreateDeclarationRequest request, CancellationToken ct)
    {
        var declaration = new Declaration
        {
            TaxYear = request.TaxYear,
            CountryCode = request.CountryCode,
            Status = DeclarationStatus.Draft
        };

        var created = await _repository.AddAsync(declaration, ct);
        return ToDto(created);
    }

    public async Task<DeclarationDto?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var declaration = await _repository.GetAsync(id, ct);
        return declaration is null ? null : ToDto(declaration);
    }

    public async Task<IReadOnlyList<DeclarationDto>> ListAsync(CancellationToken ct)
    {
        var declarations = await _repository.ListAsync(ct);
        return declarations.Select(ToDto).ToList();
    }

    public async Task<DeclarationDto> UpdateAsync(Guid id, UpdateDeclarationRequest request, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct);
        if (existing is null)
        {
            throw new InvalidOperationException($"Declaration with id {id} not found");
        }

        // Нельзя обновлять завершенные декларации
        if (existing.Status == DeclarationStatus.Completed)
        {
            throw new InvalidOperationException("Cannot update a completed declaration");
        }

        existing.TaxYear = request.TaxYear;
        existing.CountryCode = request.CountryCode;

        await _repository.UpdateAsync(existing, ct);
        return ToDto(existing);
    }

    public async Task<DeclarationDto> SubmitAsync(Guid id, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct);
        if (existing is null)
        {
            throw new InvalidOperationException($"Declaration with id {id} not found");
        }

        existing.Status = DeclarationStatus.Completed;
        await _repository.UpdateAsync(existing, ct);
        return ToDto(existing);
    }

    private static DeclarationDto ToDto(Declaration declaration) =>
        new(declaration.Id, declaration.TaxYear, declaration.CountryCode, declaration.Status.ToString(), declaration.CreatedAtUtc);
}

