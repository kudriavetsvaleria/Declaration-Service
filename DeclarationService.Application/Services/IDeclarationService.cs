using DeclarationService.Application.Declarations;

namespace DeclarationService.Application.Services;

public interface IDeclarationService
{
    Task<DeclarationDto> CreateAsync(Guid userId, CreateDeclarationRequest request, CancellationToken ct);
    Task<DeclarationDto?> GetByIdAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct);
    Task<IReadOnlyList<DeclarationDto>> ListAsync(Guid userId, bool isAdmin, CancellationToken ct);
    Task<DeclarationDto> UpdateAsync(Guid id, Guid userId, bool isAdmin, UpdateDeclarationRequest request, CancellationToken ct);
    Task<DeclarationDto> SubmitAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct);
    Task DeleteAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct);
}

