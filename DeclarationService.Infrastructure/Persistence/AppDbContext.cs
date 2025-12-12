using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<DeclarationEntity> Declarations => Set<DeclarationEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DeclarationEntity>(e =>
        {
            e.ToTable("Declarations");
            e.HasKey(x => x.Id);

            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();

            e.Property(x => x.CreatedAtUtc).IsRequired();
        });
    }
}
