using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Mapping;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfUserRepository : IUserRepository
{
    private readonly AppDbContext _db;

    public EfUserRepository(AppDbContext db) => _db = db;

    public async Task<User> AddAsync(User user, CancellationToken ct)
    {
        var entity = user.ToEntity();
        _db.Users.Add(entity);
        await _db.SaveChangesAsync(ct);
        user.UserId = entity.UserId;
        return user;
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == id, ct);
        return entity?.ToDomain();
    }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username, ct);
        return entity?.ToDomain();
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email, ct);
        return entity?.ToDomain();
    }

    public async Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.GoogleId == googleId, ct);
        return entity?.ToDomain();
    }

    public async Task UpdateAsync(User user, CancellationToken ct)
    {
        var entity = await _db.Users.FirstOrDefaultAsync(u => u.UserId == user.UserId, ct);
        if (entity is null) return;
        entity.UpdateFrom(user);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<User>> ListAllAsync(CancellationToken ct)
    {
        var entities = await _db.Users.AsNoTracking()
            .OrderByDescending(u => u.RegistrationDate)
            .ToListAsync(ct);
        return entities.Select(e => e.ToDomain()).ToList();
    }
}
