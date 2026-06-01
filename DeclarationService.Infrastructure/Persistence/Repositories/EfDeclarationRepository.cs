using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Mapping;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfDeclarationRepository : IDeclarationRepository
{
    private readonly AppDbContext _db;

    public EfDeclarationRepository(AppDbContext db) => _db = db;

    public async Task<Declaration> AddAsync(Declaration declaration, CancellationToken ct)
    {
        var entity = declaration.ToEntity();
        _db.Declarations.Add(entity);
        await _db.SaveChangesAsync(ct);
        return declaration;
    }

    public async Task<Declaration?> GetAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Declarations.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        return entity?.ToDomain();
    }

    public async Task<IReadOnlyList<Declaration>> ListAsync(CancellationToken ct)
    {
        var items = await _db.Declarations.AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);
        return items.Select(e => e.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Declaration>> ListByUserIdAsync(Guid userId, CancellationToken ct)
    {
        var items = await _db.Declarations.AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);
        return items.Select(e => e.ToDomain()).ToList();
    }

    public Task<int> CountDraftsByUserIdAsync(Guid userId, CancellationToken ct) =>
        _db.Declarations.CountAsync(
            x => x.UserId == userId && x.Status == DeclarationStatuses.Draft, ct);

    public async Task UpdateAsync(Declaration declaration, CancellationToken ct)
    {
        var entity = await _db.Declarations.FirstOrDefaultAsync(x => x.Id == declaration.Id, ct);
        if (entity is null) return;
        entity.UpdateFrom(declaration);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Declarations.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return;
        _db.Declarations.Remove(entity);
        await _db.SaveChangesAsync(ct);
    }
}
