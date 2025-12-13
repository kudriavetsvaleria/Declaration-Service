using DeclarationService.Application.Declarations;

namespace DeclarationService.Application.Services;

public interface IDeclarationService
{
    Task<DeclarationDto> CreateAsync(CreateDeclarationRequest request, CancellationToken ct);
    Task<DeclarationDto?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<DeclarationDto>> ListAsync(CancellationToken ct);
    Task<DeclarationDto> UpdateAsync(Guid id, UpdateDeclarationRequest request, CancellationToken ct);
    Task<DeclarationDto> SubmitAsync(Guid id, CancellationToken ct);
}

