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

    public async Task<DeclarationDto> CreateAsync(Guid userId, CreateDeclarationRequest request, CancellationToken ct)
    {
        // Валідація коду країни
        if (string.IsNullOrWhiteSpace(request.CountryCode) || request.CountryCode.Length != 2)
            throw new ArgumentException("Код країни має містити рівно 2 літери");

        // Валідація року
        if (request.TaxYear < 2000 || request.TaxYear > 2100)
            throw new ArgumentException("Рік має бути в діапазоні 2000–2100");

        // Ліміт: максимум 5 чернеток на користувача
        const int MaxDrafts = 5;
        var draftCount = await _repository.CountDraftsByUserIdAsync(userId, ct);
        if (draftCount >= MaxDrafts)
            throw new InvalidOperationException($"Досягнуто ліміт чернеток ({MaxDrafts}). Видаліть стару, щоб створити нову.");

        var declaration = new Declaration
        {
            UserId = userId,
            TaxYear = request.TaxYear,
            CountryCode = request.CountryCode.ToUpperInvariant(),
            Status = DeclarationStatus.Draft,
            Name = request.Name,
            ProfileSnapshot = request.ProfileSnapshot,
            WizardStepId = request.WizardStepId,
            VisitedSteps = request.VisitedSteps,
        };

        var created = await _repository.AddAsync(declaration, ct);
        return ToDto(created);
    }

    public async Task<DeclarationDto?> GetByIdAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct)
    {
        var declaration = await _repository.GetAsync(id, ct);
        if (declaration is null)
        {
            return null;
        }

        // Перевірка доступу: адмін може бачити всі декларації, звичайний користувач - тільки свої
        if (!isAdmin && declaration.UserId != userId)
        {
            return null;
        }

        return ToDto(declaration);
    }

    public async Task<IReadOnlyList<DeclarationDto>> ListAsync(Guid userId, bool isAdmin, CancellationToken ct)
    {
        IReadOnlyList<Declaration> declarations;
        if (isAdmin)
        {
            declarations = await _repository.ListAsync(ct);
        }
        else
        {
            declarations = await _repository.ListByUserIdAsync(userId, ct);
        }

        return declarations.Select(ToDto).ToList();
    }

    public async Task<DeclarationDto> UpdateAsync(Guid id, Guid userId, bool isAdmin, UpdateDeclarationRequest request, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct);
        if (existing is null)
        {
            throw new InvalidOperationException($"Декларацію з id {id} не знайдено");
        }

        // Перевірка доступу
        if (!isAdmin && existing.UserId != userId)
        {
            throw new UnauthorizedAccessException("Немає доступу до цієї декларації");
        }

        // Не можна оновлювати завершені або відправлені декларації
        if (existing.Status == DeclarationStatus.Completed)
        {
            throw new InvalidOperationException("Неможливо оновити завершену декларацію");
        }

        if (existing.Status == DeclarationStatus.Submitted)
        {
            throw new InvalidOperationException("Неможливо оновити відправлену декларацію");
        }

        existing.TaxYear = request.TaxYear;
        existing.CountryCode = request.CountryCode;
        existing.UpdatedAtUtc = DateTime.UtcNow;
        if (request.Name is not null) existing.Name = request.Name;
        if (request.ProfileSnapshot is not null) existing.ProfileSnapshot = request.ProfileSnapshot;
        if (request.WizardStepId is not null) existing.WizardStepId = request.WizardStepId;
        if (request.VisitedSteps is not null) existing.VisitedSteps = request.VisitedSteps;

        await _repository.UpdateAsync(existing, ct);
        return ToDto(existing);
    }

    public async Task<DeclarationDto> SubmitAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct);
        if (existing is null)
        {
            throw new InvalidOperationException($"Декларацію з id {id} не знайдено");
        }

        // Перевірка доступу
        if (!isAdmin && existing.UserId != userId)
        {
            throw new UnauthorizedAccessException("Немає доступу до цієї декларації");
        }

        // Перевірка, що декларація ще не завершена або відправлена
        if (existing.Status == DeclarationStatus.Completed)
        {
            throw new InvalidOperationException("Декларація вже завершена");
        }

        if (existing.Status == DeclarationStatus.Submitted)
        {
            throw new InvalidOperationException("Декларація вже відправлена");
        }

        existing.Status = DeclarationStatus.Submitted;
        existing.SubmittedAtUtc = DateTime.UtcNow;
        existing.UpdatedAtUtc = DateTime.UtcNow;
        await _repository.UpdateAsync(existing, ct);
        return ToDto(existing);
    }

    public async Task DeleteAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct)
    {
        var existing = await _repository.GetAsync(id, ct);
        if (existing is null)
            throw new InvalidOperationException($"Декларацію з id {id} не знайдено");

        if (!isAdmin && existing.UserId != userId)
            throw new UnauthorizedAccessException("Немає доступу до цієї декларації");

        if (existing.Status != DeclarationStatus.Draft)
            throw new InvalidOperationException("Видаляти можна лише чернетки (Draft)");

        await _repository.DeleteAsync(id, ct);
    }

    private static DeclarationDto ToDto(Declaration d) =>
        new(d.Id, d.UserId, d.TaxYear, d.CountryCode, d.Status.ToString(),
            d.CreatedAtUtc, d.UpdatedAtUtc, d.SubmittedAtUtc,
            d.Name, d.ProfileSnapshot, d.WizardStepId, d.VisitedSteps);
}

