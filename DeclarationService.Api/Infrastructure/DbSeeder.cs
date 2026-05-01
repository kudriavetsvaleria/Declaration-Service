using System.Security.Cryptography;
using System.Text;
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Api.Infrastructure;

public static class DbSeeder
{
    private const string AdminEmail = "admin@declaration.local";
    private const string AdminPassword = "Admin123!";

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        await EnsureCountriesAsync(db, ct);
        var adminUser = await EnsureAdminAsync(db, ct);
        await EnsurePolandTestDeclarationsAsync(db, adminUser.UserId, ct);
    }

    private static async Task EnsureCountriesAsync(AppDbContext db, CancellationToken ct)
    {
        var supportedCountries = new[]
        {
            new { Code = "BG", Name = "Bulgaria", Currency = "EUR", TaxSystemType = "FLAT", IncomeTaxRate = 10m },
            new { Code = "PL", Name = "Poland", Currency = "PLN", TaxSystemType = "PROGRESSIVE", IncomeTaxRate = 12m },
            new { Code = "DE", Name = "Germany", Currency = "EUR", TaxSystemType = "PROGRESSIVE", IncomeTaxRate = 14m },
            new { Code = "ES", Name = "Spain", Currency = "EUR", TaxSystemType = "PROGRESSIVE", IncomeTaxRate = 19m },
            new { Code = "FR", Name = "France", Currency = "EUR", TaxSystemType = "PROGRESSIVE", IncomeTaxRate = 11m },
            new { Code = "CZ", Name = "Czech Republic", Currency = "CZK", TaxSystemType = "PROGRESSIVE", IncomeTaxRate = 15m }
        };

        var existingCodes = await db.Countries
            .Select(c => c.CountryCode)
            .ToListAsync(ct);

        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        foreach (var country in supportedCountries)
        {
            if (existingSet.Contains(country.Code))
            {
                continue;
            }

            db.Countries.Add(new CountryEntity
            {
                CountryId = Guid.NewGuid(),
                CountryCode = country.Code,
                CountryName = country.Name,
                Currency = country.Currency,
                TaxSystemType = country.TaxSystemType,
                IncomeTaxRates = country.IncomeTaxRate
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task<UserEntity> EnsureAdminAsync(AppDbContext db, CancellationToken ct)
    {
        var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == AdminEmail, ct);
        if (existing is not null)
        {
            var changed = false;
            if (existing.Role != "Admin") { existing.Role = "Admin"; changed = true; }
            if (!existing.IsActive) { existing.IsActive = true; changed = true; }
            if (!existing.EmailConfirmed) { existing.EmailConfirmed = true; changed = true; }
            if (string.IsNullOrEmpty(existing.Username)) { existing.Username = "admin"; changed = true; }
            if (changed) await db.SaveChangesAsync(ct);

            return existing;
        }

        var user = new UserEntity
        {
            UserId = Guid.NewGuid(),
            Username = "admin",
            FirstName = "System",
            LastName = "Admin",
            Email = AdminEmail,
            PasswordHash = HashPassword(AdminPassword),
            CountryCode = "PL",
            RegistrationDate = DateTime.UtcNow,
            Role = "Admin",
            IsActive = true,
            EmailConfirmed = true
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return user;
    }

    private static async Task EnsurePolandTestDeclarationsAsync(AppDbContext db, Guid adminUserId, CancellationToken ct)
    {
        var testYears = new[] { 2024, 2023, 2022, 2021, 2020, 2019, 2018, 2017, 2016, 2015 };

        foreach (var year in testYears)
        {
            var exists = await db.Declarations.AnyAsync(d => d.UserId == adminUserId && d.CountryCode == "PL" && d.TaxYear == year, ct);
            if (exists) continue;

            db.Declarations.Add(new DeclarationEntity
            {
                Id = Guid.NewGuid(),
                UserId = adminUserId,
                TaxYear = year,
                CountryCode = "PL",
                Status = year % 2 == 0 ? "Submitted" : "Draft",
                CreatedAtUtc = DateTime.UtcNow.AddDays(-(2025 - year) * 10),
                UpdatedAtUtc = DateTime.UtcNow.AddDays(-(2025 - year) * 9),
                SubmittedAtUtc = year % 2 == 0 ? DateTime.UtcNow.AddDays(-(2025 - year) * 8) : null
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private static string HashPassword(string password)
    {
        var salt = new byte[16];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(salt);
        }

        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, 100000, HashAlgorithmName.SHA256);
        var hash = pbkdf2.GetBytes(32);
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }
}

