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
            UserId = declaration.UserId,
            TaxYear = declaration.TaxYear,
            CountryCode = declaration.CountryCode,
            Status = declaration.Status.ToString(),
            CreatedAtUtc = declaration.CreatedAtUtc,
            UpdatedAtUtc = declaration.UpdatedAtUtc,
            SubmittedAtUtc = declaration.SubmittedAtUtc,
            Name = declaration.Name,
            ProfileSnapshot = declaration.ProfileSnapshot,
            WizardStepId = declaration.WizardStepId,
            VisitedSteps = declaration.VisitedSteps,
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

        return MapToDomain(x);
    }

    public async Task<IReadOnlyList<Declaration>> ListAsync(CancellationToken ct)
    {
        var items = await _db.Declarations.AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);

        return items.Select(MapToDomain).ToList();
    }

    public async Task<IReadOnlyList<Declaration>> ListByUserIdAsync(Guid userId, CancellationToken ct)
    {
        var items = await _db.Declarations.AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);

        return items.Select(MapToDomain).ToList();
    }

    public Task<int> CountDraftsByUserIdAsync(Guid userId, CancellationToken ct) =>
        _db.Declarations.CountAsync(x => x.UserId == userId && x.Status == "Draft", ct);

    public async Task UpdateAsync(Declaration declaration, CancellationToken ct)
    {
        var entity = await _db.Declarations.FirstOrDefaultAsync(x => x.Id == declaration.Id, ct);
        if (entity is null) return;

        entity.TaxYear = declaration.TaxYear;
        entity.CountryCode = declaration.CountryCode;
        entity.Status = declaration.Status.ToString();
        entity.UpdatedAtUtc = DateTime.UtcNow;
        entity.SubmittedAtUtc = declaration.SubmittedAtUtc;
        entity.Name = declaration.Name;
        entity.ProfileSnapshot = declaration.ProfileSnapshot;
        entity.WizardStepId = declaration.WizardStepId;
        entity.VisitedSteps = declaration.VisitedSteps;

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Declarations.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return;
        _db.Declarations.Remove(entity);
        await _db.SaveChangesAsync(ct);
    }

    private static Declaration MapToDomain(DeclarationEntity x) => new()
    {
        Id = x.Id,
        UserId = x.UserId,
        TaxYear = x.TaxYear,
        CountryCode = x.CountryCode,
        Status = Enum.TryParse<DeclarationStatus>(x.Status, out var status) ? status : DeclarationStatus.Draft,
        CreatedAtUtc = x.CreatedAtUtc,
        UpdatedAtUtc = x.UpdatedAtUtc,
        SubmittedAtUtc = x.SubmittedAtUtc,
        Name = x.Name,
        ProfileSnapshot = x.ProfileSnapshot,
        WizardStepId = x.WizardStepId,
        VisitedSteps = x.VisitedSteps,
    };
}
