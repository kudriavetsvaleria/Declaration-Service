namespace DeclarationService.Infrastructure.Persistence.Entities;

public class EmailVerificationTokenEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Token { get; set; } = default!;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public UserEntity User { get; set; } = default!;
}
