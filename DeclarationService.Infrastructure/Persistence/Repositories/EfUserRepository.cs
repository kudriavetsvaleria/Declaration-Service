using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfUserRepository : IUserRepository
{
    private readonly AppDbContext _db;

    public EfUserRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<User> AddAsync(User user, CancellationToken ct)
    {
        var entity = new UserEntity
        {
            UserId = user.UserId,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            PasswordHash = user.PasswordHash,
            CountryCode = user.CountryCode,
            DateOfBirth = user.DateOfBirth,
            RegistrationDate = user.RegistrationDate,
            Role = user.Role.ToString(),
            LastLoginAtUtc = user.LastLoginAtUtc,
            IsActive = user.IsActive,
            EmailConfirmed = user.EmailConfirmed
        };

        _db.Users.Add(entity);
        await _db.SaveChangesAsync(ct);

        // Обновляем UserId из сохраненной entity
        user.UserId = entity.UserId;
        return user;
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == id, ct);

        if (entity is null) return null;

        return new User
        {
            UserId = entity.UserId,
            Email = entity.Email,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            PasswordHash = entity.PasswordHash,
            CountryCode = entity.CountryCode,
            DateOfBirth = entity.DateOfBirth,
            RegistrationDate = entity.RegistrationDate,
            Role = Enum.TryParse<UserRole>(entity.Role, out var role) ? role : UserRole.User,
            LastLoginAtUtc = entity.LastLoginAtUtc,
            IsActive = entity.IsActive,
            EmailConfirmed = entity.EmailConfirmed
        };
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        if (entity is null) return null;

        return new User
        {
            UserId = entity.UserId,
            Email = entity.Email,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            PasswordHash = entity.PasswordHash,
            CountryCode = entity.CountryCode,
            DateOfBirth = entity.DateOfBirth,
            RegistrationDate = entity.RegistrationDate,
            Role = Enum.TryParse<UserRole>(entity.Role, out var role) ? role : UserRole.User,
            LastLoginAtUtc = entity.LastLoginAtUtc,
            IsActive = entity.IsActive,
            EmailConfirmed = entity.EmailConfirmed
        };
    }

    public async Task UpdateAsync(User user, CancellationToken ct)
    {
        var entity = await _db.Users.FirstOrDefaultAsync(u => u.UserId == user.UserId, ct);
        if (entity is null) return;

        entity.Email = user.Email;
        entity.FirstName = user.FirstName;
        entity.LastName = user.LastName;
        entity.PasswordHash = user.PasswordHash;
        entity.CountryCode = user.CountryCode;
        entity.DateOfBirth = user.DateOfBirth;
        entity.RegistrationDate = user.RegistrationDate;
        entity.Role = user.Role.ToString();
        entity.LastLoginAtUtc = user.LastLoginAtUtc;
        entity.IsActive = user.IsActive;
        entity.EmailConfirmed = user.EmailConfirmed;

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<User>> ListAllAsync(CancellationToken ct)
    {
        var entities = await _db.Users.AsNoTracking()
            .OrderByDescending(u => u.RegistrationDate)
            .ToListAsync(ct);

        return entities.Select(e => new User
        {
            UserId = e.UserId,
            Email = e.Email,
            FirstName = e.FirstName,
            LastName = e.LastName,
            PasswordHash = e.PasswordHash,
            CountryCode = e.CountryCode,
            DateOfBirth = e.DateOfBirth,
            RegistrationDate = e.RegistrationDate,
            Role = Enum.TryParse<UserRole>(e.Role, out var role) ? role : UserRole.User,
            LastLoginAtUtc = e.LastLoginAtUtc,
            IsActive = e.IsActive,
            EmailConfirmed = e.EmailConfirmed
        }).ToList();
    }
}

