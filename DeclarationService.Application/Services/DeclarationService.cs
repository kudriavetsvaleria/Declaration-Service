using DeclarationService.Application.Abstractions;
using DeclarationService.Application.Declarations;
using DeclarationService.Domain.Entities;
using DeclarationService.Domain.Exceptions;

namespace DeclarationService.Application.Services;

public class DeclarationService : IDeclarationService
{
    private readonly IDeclarationRepository _repository;

    public DeclarationService(IDeclarationRepository repository)
    {
        _repository = repository;
    }

    public async Task<DeclarationDto> CreateAsync(Guid userId, CreateDeclarationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CountryCode) || request.CountryCode.Length != 2)
            throw new ArgumentException("Country code must be exactly 2 letters.");

        if (request.TaxYear < 2000 || request.TaxYear > 2100)
            throw new ArgumentException("Tax year must be between 2000 and 2100.");

        const int MaxDrafts = 5;
        var draftCount = await _repository.CountDraftsByUserIdAsync(userId, ct);
        if (draftCount >= MaxDrafts)
            throw new InvalidOperationException(
                $"Draft limit reached ({MaxDrafts}). Delete an existing draft to create a new one.");

        var declaration = new Declaration
        {
            UserId          = userId,
            TaxYear         = request.TaxYear,
            CountryCode     = request.CountryCode.ToUpperInvariant(),
            Status          = DeclarationStatus.Draft,
            Name            = request.Name,
            ProfileSnapshot = request.ProfileSnapshot,
            WizardStepId    = request.WizardStepId,
            VisitedSteps    = request.VisitedSteps,
        };

        var created = await _repository.AddAsync(declaration, ct);
        return ToDto(created);
    }

    public async Task<DeclarationDto?> GetByIdAsync(Guid id, DeclarationAccessContext access, CancellationToken ct)
    {
        var declaration = await _repository.GetAsync(id, ct);
        if (declaration is null)
            return null;

        if (!access.CanAccess(declaration.UserId))
            return null; // Return null (404) to avoid leaking resource existence to unauthorized callers.

        return ToDto(declaration);
    }

    public async Task<IReadOnlyList<DeclarationDto>> ListAsync(DeclarationAccessContext access, CancellationToken ct)
    {
        var declarations = access.IsAdmin
            ? await _repository.ListAsync(ct)
            : await _repository.ListByUserIdAsync(access.UserId, ct);

        return declarations.Select(ToDto).ToList();
    }

    public async Task<DeclarationDto> UpdateAsync(
        Guid id, DeclarationAccessContext access, UpdateDeclarationRequest request, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct)
            ?? throw new NotFoundException(nameof(Declaration), id);

        if (!access.CanAccess(existing.UserId))
            throw new UnauthorizedAccessException("Access to this declaration is denied.");

        if (existing.Status is DeclarationStatus.Completed or DeclarationStatus.Submitted)
            throw new InvalidOperationException(
                $"Cannot update a declaration in '{existing.Status}' status.");

        existing.TaxYear         = request.TaxYear;
        existing.CountryCode     = request.CountryCode;
        existing.UpdatedAtUtc    = DateTime.UtcNow;
        if (request.Name            is not null) existing.Name            = request.Name;
        if (request.ProfileSnapshot is not null) existing.ProfileSnapshot = request.ProfileSnapshot;
        if (request.WizardStepId    is not null) existing.WizardStepId    = request.WizardStepId;
        if (request.VisitedSteps    is not null) existing.VisitedSteps    = request.VisitedSteps;

        await _repository.UpdateAsync(existing, ct);
        return ToDto(existing);
    }

    public async Task<DeclarationDto> SubmitAsync(Guid id, DeclarationAccessContext access, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct)
            ?? throw new NotFoundException(nameof(Declaration), id);

        if (!access.CanAccess(existing.UserId))
            throw new UnauthorizedAccessException("Access to this declaration is denied.");

        if (existing.Status is DeclarationStatus.Completed or DeclarationStatus.Submitted)
            throw new InvalidOperationException(
                $"Declaration is already in '{existing.Status}' status.");

        existing.Status        = DeclarationStatus.Submitted;
        existing.SubmittedAtUtc = DateTime.UtcNow;
        existing.UpdatedAtUtc  = DateTime.UtcNow;

        await _repository.UpdateAsync(existing, ct);
        return ToDto(existing);
    }

    public async Task DeleteAsync(Guid id, DeclarationAccessContext access, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct)
            ?? throw new NotFoundException(nameof(Declaration), id);

        if (!access.CanAccess(existing.UserId))
            throw new UnauthorizedAccessException("Access to this declaration is denied.");

        if (existing.Status != DeclarationStatus.Draft)
            throw new InvalidOperationException("Only declarations in Draft status can be deleted.");

        await _repository.DeleteAsync(id, ct);
    }

    private static DeclarationDto ToDto(Declaration d) =>
        new(d.Id, d.UserId, d.TaxYear, d.CountryCode, d.Status.ToString(),
            d.CreatedAtUtc, d.UpdatedAtUtc, d.SubmittedAtUtc,
            d.Name, d.ProfileSnapshot, d.WizardStepId, d.VisitedSteps);
}
