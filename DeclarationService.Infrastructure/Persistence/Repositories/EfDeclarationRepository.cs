using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfDeclarationRepository : IDeclarationRepository
{
    private readonly AppDbContext _db;

    public EfDeclarationRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<Declaration> AddAsync(Declaration declaration, CancellationToken ct)
    {
        var entity = new DeclarationEntity
        {
            Id = declaration.Id,
            TaxYear = declaration.TaxYear,
            CountryCode = declaration.CountryCode,
            Status = declaration.Status.ToString(),
            CreatedAtUtc = declaration.CreatedAtUtc
        };

        _db.Declarations.Add(entity);
        await _db.SaveChangesAsync(ct);

        return declaration;
    }


    public async Task<Declaration?> GetAsync(Guid id, CancellationToken ct)
    {
        var x = await _db.Declarations.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, ct);

        if (x is null) return null;

        return new Declaration
        {
            Id = x.Id,
            TaxYear = x.TaxYear,
            CountryCode = x.CountryCode,
            Status = Enum.TryParse<DeclarationStatus>(x.Status, out var status) ? status : DeclarationStatus.Draft,
            CreatedAtUtc = x.CreatedAtUtc
        };
    }

    public async Task<IReadOnlyList<Declaration>> ListAsync(CancellationToken ct)
    {
        var items = await _db.Declarations.AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);

        return items.Select(x => new Declaration
        {
            Id = x.Id,
            TaxYear = x.TaxYear,
            CountryCode = x.CountryCode,
            Status = Enum.TryParse<DeclarationStatus>(x.Status, out var status) ? status : DeclarationStatus.Draft,
            CreatedAtUtc = x.CreatedAtUtc
        }).ToList();
    }

    public async Task UpdateAsync(Declaration declaration, CancellationToken ct)
    {
        var entity = await _db.Declarations.FirstOrDefaultAsync(x => x.Id == declaration.Id, ct);
        if (entity is null) return;

        entity.TaxYear = declaration.TaxYear;
        entity.CountryCode = declaration.CountryCode;
        entity.Status = declaration.Status.ToString();

        await _db.SaveChangesAsync(ct);
    }

}
