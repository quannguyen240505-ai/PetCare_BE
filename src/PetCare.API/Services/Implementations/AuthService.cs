using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetCare.API.Common;
using PetCare.API.DTOs.Auth;
using PetCare.API.DTOs.Users;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class AuthService(
    IUserRepository userRepository,
    IPasswordHasher<User> passwordHasher,
    JwtTokenService jwtTokenService) : IAuthService
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw InvalidCredentials();
        }

        var username = request.Username.Trim().ToLowerInvariant();
        if (username.Length > 50)
        {
            throw InvalidCredentials();
        }

        var user = await userRepository.GetByUsernameAsync(username, cancellationToken, trackChanges: true);
        var verification = user is null
            ? PasswordVerificationResult.Failed
            : VerifyPassword(user, request.Password);

        if (user is null || verification == PasswordVerificationResult.Failed)
        {
            throw InvalidCredentials();
        }

        // Kiểm tra trạng thái sau khi xác minh mật khẩu của tài khoản.
        if (user.Status != UserStatus.Active)
        {
            throw new AppException("Account is locked.", "ACCOUNT_LOCKED", StatusCodes.Status403Forbidden);
        }

        if (!user.EmailVerifiedAt.HasValue)
        {
            throw new AppException("Email has not been verified.", "EMAIL_NOT_VERIFIED", StatusCodes.Status403Forbidden);
        }

        if (!Enum.IsDefined(user.Role) || user.TokenVersion < 0)
        {
            throw InvalidCredentials();
        }

        var now = DateTime.UtcNow;
        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            user.UpdatedAt = now;
        }

        user.LastLoginAt = now;

        try
        {
            await userRepository.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("The account has changed. Please try again.", "ACCOUNT_CHANGED", StatusCodes.Status409Conflict);
        }

        return new LoginResponse
        {
            AccessToken = jwtTokenService.CreateAccessToken(user),
            ExpiresIn = jwtTokenService.ExpiresIn,
            User = new LoginUserResponse(user.Id, user.Username, user.FullName, user.Role.ToString(), user.MustChangePassword)
        };
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(
        Guid userId,
        int tokenVersion,
        CancellationToken cancellationToken)
    {
        var user = await GetAuthenticatedUserAsync(userId, tokenVersion, cancellationToken);

        return new CurrentUserResponse(
            user.Id,
            user.Username,
            user.FullName,
            user.Email,
            user.PhoneNumber,
            user.Address,
            user.AvatarUrl,
            user.Role.ToString(),
            user.Status.ToString(),
            user.MustChangePassword,
            user.EmailVerifiedAt);
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        int tokenVersion,
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetAuthenticatedUserAsync(userId, tokenVersion, cancellationToken, trackChanges: true);

        if (VerifyPassword(user, request.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            throw new AppException("Current password is incorrect.", "INVALID_CURRENT_PASSWORD");
        }

        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
        {
            throw new AppException("Password confirmation does not match.", "PASSWORD_CONFIRMATION_MISMATCH");
        }

        if (!PasswordPolicy.IsValid(request.NewPassword))
        {
            throw new AppException(
                "New password must contain at least 8 characters, an uppercase letter, a lowercase letter, a digit and a special character.",
                "PASSWORD_POLICY_VIOLATION");
        }

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            throw new AppException("New password must differ from the current password.", "PASSWORD_UNCHANGED");
        }

        if (user.TokenVersion == int.MaxValue)
        {
            throw new AppException("The account version cannot be advanced.", "ACCOUNT_VERSION_CONFLICT", StatusCodes.Status409Conflict);
        }

        var now = DateTime.UtcNow;
        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.MustChangePassword = false;
        user.TokenVersion++;
        user.UpdatedAt = now;

        var auditLog = new AuditLog
        {
            ActorUserId = user.Id,
            Action = "PASSWORD_CHANGED",
            EntityType = nameof(User),
            EntityId = user.Id,
            CreatedAt = now
        };

        try
        {
            await userRepository.SavePasswordChangeAsync(auditLog, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw UnauthorizedSession();
        }
    }

    private async Task<User> GetAuthenticatedUserAsync(
        Guid userId,
        int tokenVersion,
        CancellationToken cancellationToken,
        bool trackChanges = false)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken, trackChanges);
        if (user is null || !AccountAccess.IsSessionValid(user, tokenVersion))
        {
            throw UnauthorizedSession();
        }

        return user;
    }

    private PasswordVerificationResult VerifyPassword(User user, string password)
    {
        var passwordHash = user.PasswordHash;
        if (string.IsNullOrWhiteSpace(passwordHash) || string.IsNullOrEmpty(password))
        {
            return PasswordVerificationResult.Failed;
        }

        try
        {
            return passwordHasher.VerifyHashedPassword(user, passwordHash, password);
        }
        catch (FormatException)
        {
            // Hash sai định dạng được xử lý như thông tin đăng nhập không hợp lệ.
            return PasswordVerificationResult.Failed;
        }
    }

    private static AppException InvalidCredentials() =>
        new("Invalid username or password.", "INVALID_CREDENTIALS", StatusCodes.Status401Unauthorized);

    private static AppException UnauthorizedSession() =>
        new("Authentication is required.", "UNAUTHORIZED", StatusCodes.Status401Unauthorized);
}
