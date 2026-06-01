namespace DeclarationService.Domain.Entities;

/// <summary>
/// String constants that mirror the <see cref="DeclarationStatus"/> enum values.
/// Used wherever EF Core or raw SQL requires string comparison (e.g., LINQ queries on string columns).
/// </summary>
public static class DeclarationStatuses
{
    public const string Draft     = nameof(DeclarationStatus.Draft);
    public const string Submitted = nameof(DeclarationStatus.Submitted);
    public const string Completed = nameof(DeclarationStatus.Completed);
}
