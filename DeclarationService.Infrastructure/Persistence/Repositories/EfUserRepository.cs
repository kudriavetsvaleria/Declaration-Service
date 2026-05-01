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
            Username = user.Username,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            PasswordHash = user.PasswordHash,
            GoogleId = user.GoogleId,
            CountryCode = user.CountryCode,
            DateOfBirth = user.DateOfBirth,
            RegistrationDate = user.RegistrationDate,
            Role = user.Role.ToString(),
            LastLoginAtUtc = user.LastLoginAtUtc,
            IsActive = user.IsActive,
            EmailConfirmed = user.EmailConfirmed,
            EmailVerificationToken = user.EmailVerificationToken,
            EmailVerificationExpires = user.EmailVerificationExpires,
            PasswordResetToken = user.PasswordResetToken,
            PasswordResetExpires = user.PasswordResetExpires
        };

        _db.Users.Add(entity);
        await _db.SaveChangesAsync(ct);

        user.UserId = entity.UserId;
        return user;
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == id, ct);
        return entity is null ? null : MapToDomain(entity);
    }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username, ct);
        return entity is null ? null : MapToDomain(entity);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email, ct);
        return entity is null ? null : MapToDomain(entity);
    }

    public async Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.GoogleId == googleId, ct);
        return entity is null ? null : MapToDomain(entity);
    }

    public async Task<User?> GetByEmailVerificationTokenAsync(string token, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.EmailVerificationToken == token, ct);
        return entity is null ? null : MapToDomain(entity);
    }

    public async Task<User?> GetByPasswordResetTokenAsync(string token, CancellationToken ct)
    {
        var entity = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.PasswordResetToken == token, ct);
        return entity is null ? null : MapToDomain(entity);
    }

    public async Task UpdateAsync(User user, CancellationToken ct)
    {
        var entity = await _db.Users.FirstOrDefaultAsync(u => u.UserId == user.UserId, ct);
        if (entity is null) return;

        entity.Username = user.Username;
        entity.Email = user.Email;
        entity.FirstName = user.FirstName;
        entity.LastName = user.LastName;
        entity.PasswordHash = user.PasswordHash;
        entity.GoogleId = user.GoogleId;
        entity.CountryCode = user.CountryCode;
        entity.DateOfBirth = user.DateOfBirth;
        entity.RegistrationDate = user.RegistrationDate;
        entity.Role = user.Role.ToString();
        entity.LastLoginAtUtc = user.LastLoginAtUtc;
        entity.IsActive = user.IsActive;
        entity.EmailConfirmed = user.EmailConfirmed;
        entity.EmailVerificationToken = user.EmailVerificationToken;
        entity.EmailVerificationExpires = user.EmailVerificationExpires;
        entity.PasswordResetToken = user.PasswordResetToken;
        entity.PasswordResetExpires = user.PasswordResetExpires;

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<User>> ListAllAsync(CancellationToken ct)
    {
        var entities = await _db.Users.AsNoTracking()
            .OrderByDescending(u => u.RegistrationDate)
            .ToListAsync(ct);

        return entities.Select(MapToDomain).ToList();
    }

    private static User MapToDomain(UserEntity e) => new()
    {
        UserId = e.UserId,
        Username = e.Username,
        Email = e.Email,
        FirstName = e.FirstName,
        LastName = e.LastName,
        PasswordHash = e.PasswordHash,
        GoogleId = e.GoogleId,
        CountryCode = e.CountryCode,
        DateOfBirth = e.DateOfBirth,
        RegistrationDate = e.RegistrationDate,
        Role = Enum.TryParse<UserRole>(e.Role, out var role) ? role : UserRole.User,
        LastLoginAtUtc = e.LastLoginAtUtc,
        IsActive = e.IsActive,
        EmailConfirmed = e.EmailConfirmed,
        EmailVerificationToken = e.EmailVerificationToken,
        EmailVerificationExpires = e.EmailVerificationExpires,
        PasswordResetToken = e.PasswordResetToken,
        PasswordResetExpires = e.PasswordResetExpires
    };
}
