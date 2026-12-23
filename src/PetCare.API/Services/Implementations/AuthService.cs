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
    JwtTokenService jwtTokenService,
    IGoogleIdentityVerifier google,
    IAccountRepository accounts) : IAuthService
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
        return await CompleteLoginAsync(user, request.Password, cancellationToken);
    }

    public async Task<LoginResponse> LoginWithEmailAsync(EmailLoginRequest request, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByEmailAsync(
            request.Email.Trim().ToLowerInvariant(), cancellationToken, trackChanges: true);
        return await CompleteLoginAsync(user, request.Password, cancellationToken);
    }

    public async Task<LoginResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken cancellationToken)
    {
        var identity = await google.VerifyAsync(request.IdToken, cancellationToken);
        var email = identity.Email.ToLowerInvariant();
        var user = await userRepository.GetByGoogleSubjectAsync(identity.Subject, cancellationToken);
        if (user is not null)
        {
            if (user.Role != UserRole.Customer || !string.Equals(user.GoogleSubject, identity.Subject, StringComparison.Ordinal) ||
                !string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase))
                throw GoogleLinkConflict();
            return await IssueSessionAsync(user, null, cancellationToken);
        }

        if (await userRepository.GetByEmailAsync(email, cancellationToken) is not null)
            throw GoogleLinkConflict();

        var now = DateTime.UtcNow;
        var name = string.IsNullOrWhiteSpace(identity.Name) ? "Khách hàng PetCare" : identity.Name.Trim();
        user = new User
        {
            Id = Guid.NewGuid(),
            Username = $"g_{Guid.NewGuid():N}",
            Email = email,
            FullName = name.Length > 100 ? name[..100] : name,
            PhoneNumber = string.Empty,
            GoogleSubject = identity.Subject,
            EmailVerifiedAt = now,
            Role = UserRole.Customer,
            CreatedAt = now,
            UpdatedAt = now,
            LastLoginAt = now
        };
        await userRepository.AddAsync(user, cancellationToken);
        await accounts.SaveAsync(null, cancellationToken);
        return CreateLoginResponse(user);
    }

    private static AppException GoogleLinkConflict() => new(
        "Use the account's original sign-in method.", "GOOGLE_ACCOUNT_CONFLICT", StatusCodes.Status409Conflict);

    private async Task<LoginResponse> CompleteLoginAsync(User? user, string password, CancellationToken cancellationToken)
    {
        var verification = user is null
            ? PasswordVerificationResult.Failed
            : VerifyPassword(user, password);

        if (user is null || verification == PasswordVerificationResult.Failed)
        {
            throw InvalidCredentials();
        }

        return await IssueSessionAsync(user,
            verification == PasswordVerificationResult.SuccessRehashNeeded ? password : null,
            cancellationToken);
    }

    private async Task<LoginResponse> IssueSessionAsync(User user, string? passwordToRehash, CancellationToken cancellationToken)
    {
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
        if (passwordToRehash is not null)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, passwordToRehash);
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

        return CreateLoginResponse(user);
    }

    private LoginResponse CreateLoginResponse(User user) => new()
        {
            AccessToken = jwtTokenService.CreateAccessToken(user),
            ExpiresIn = jwtTokenService.ExpiresIn,
            User = new LoginUserResponse(user.Id, user.Username, user.FullName, user.Role.ToString(), user.MustChangePassword)
        };

    public async Task<CurrentUserResponse> GetCurrentUserAsync(
        Guid userId,
        int tokenVersion,
        CancellationToken cancellationToken)
    {
        var user = await GetAuthenticatedUserAsync(userId, tokenVersion, cancellationToken);

        return CurrentUserResponse.FromUser(user);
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
