namespace DeclarationService.Application.Declarations;

/// <summary>
/// Carries the identity and access level of the caller for declaration operations.
/// Replaces the <c>bool isAdmin</c> primitive that was leaking authorization logic
/// into the Application layer as a raw boolean.
/// </summary>
public sealed record DeclarationAccessContext(Guid UserId, bool IsAdmin)
{
    /// <summary>Returns true when the caller owns the resource OR is an admin.</summary>
    public bool CanAccess(Guid resourceOwnerId) =>
        IsAdmin || resourceOwnerId == UserId;
}
