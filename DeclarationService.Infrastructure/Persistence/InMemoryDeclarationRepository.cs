using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;

namespace DeclarationService.Infrastructure.Persistence;

public class InMemoryDeclarationRepository : IDeclarationRepository
{
    private static readonly List<Declaration> _items = new();

    public Task<Declaration> AddAsync(Declaration declaration, CancellationToken ct)
    {
        _items.Add(declaration);
        return Task.FromResult(declaration);
    }

    public Task<Declaration?> GetAsync(Guid id, CancellationToken ct)
    {
        var item = _items.FirstOrDefault(x => x.Id == id);
        return Task.FromResult(item);
    }

    public Task<IReadOnlyList<Declaration>> ListAsync(CancellationToken ct)
    {
        return Task.FromResult((IReadOnlyList<Declaration>)_items.ToList());
    }
}
