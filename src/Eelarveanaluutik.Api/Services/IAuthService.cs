using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<UserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken = default);
    Task<UserDto> CreateAccountAsync(RegisterRequest request, UserRole role, CancellationToken cancellationToken = default);
}
