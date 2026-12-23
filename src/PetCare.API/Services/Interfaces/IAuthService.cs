using PetCare.API.DTOs.Auth;
using PetCare.API.DTOs.Users;

namespace PetCare.API.Services.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<LoginResponse> LoginWithEmailAsync(EmailLoginRequest request, CancellationToken cancellationToken);
    Task<LoginResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken cancellationToken);
    Task<CurrentUserResponse> GetCurrentUserAsync(Guid userId, int tokenVersion, CancellationToken cancellationToken);

    Task ChangePasswordAsync(Guid userId, int tokenVersion, ChangePasswordRequest request, CancellationToken cancellationToken);
}
