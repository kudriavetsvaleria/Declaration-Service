using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Abstractions;

public interface IDeclarationRepository
{
    Task<Declaration> AddAsync(Declaration declaration, CancellationToken ct);
    Task<Declaration?> GetAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Declaration>> ListAsync(CancellationToken ct);
    Task<IReadOnlyList<Declaration>> ListByUserIdAsync(Guid userId, CancellationToken ct);
    Task<int> CountDraftsByUserIdAsync(Guid userId, CancellationToken ct);
    Task UpdateAsync(Declaration declaration, CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
}
