using DeclarationService.Application.Declarations;

namespace DeclarationService.Application.Services;

public interface IDeclarationService
{
    Task<DeclarationDto> CreateAsync(Guid userId, CreateDeclarationRequest request, CancellationToken ct);
    Task<DeclarationDto?> GetByIdAsync(Guid id, DeclarationAccessContext access, CancellationToken ct);
    Task<IReadOnlyList<DeclarationDto>> ListAsync(DeclarationAccessContext access, CancellationToken ct);
    Task<DeclarationDto> UpdateAsync(Guid id, DeclarationAccessContext access, UpdateDeclarationRequest request, CancellationToken ct);
    Task<DeclarationDto> SubmitAsync(Guid id, DeclarationAccessContext access, CancellationToken ct);
    Task DeleteAsync(Guid id, DeclarationAccessContext access, CancellationToken ct);
}
