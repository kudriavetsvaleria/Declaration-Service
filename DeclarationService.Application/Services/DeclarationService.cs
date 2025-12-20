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
        {
            throw new ArgumentException("Код країни має містити рівно 2 літери");
        }

        // Валідація року
        if (request.TaxYear < 2000 || request.TaxYear > 2100)
        {
            throw new ArgumentException("Рік має бути в діапазоні 2000–2100");
        }

        var declaration = new Declaration
        {
            UserId = userId,
            TaxYear = request.TaxYear,
            CountryCode = request.CountryCode.ToUpperInvariant(),
            Status = DeclarationStatus.Draft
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

    private static DeclarationDto ToDto(Declaration declaration) =>
        new(declaration.Id, declaration.UserId, declaration.TaxYear, declaration.CountryCode, declaration.Status.ToString(), declaration.CreatedAtUtc, declaration.UpdatedAtUtc, declaration.SubmittedAtUtc);
}

