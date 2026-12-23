using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using PetCare.API.Common;
using PetCare.API.DTOs.Auth;
using PetCare.API.DTOs.Users;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Interfaces;
using PetCare.API.Settings;

namespace PetCare.API.Services.Implementations;

public sealed class AccountService(
    IUserRepository users, IAccountRepository accounts,
    IPasswordHasher<User> passwordHasher, IAccountEmailSender emailSender, IOptions<AccountOtpSettings> otpSettings)
{
    private const int MaxAttemptsPerCode = 5;
    private const int MaxAttemptsPerWindow = 10;
    private const int MaxSendsPerWindow = 5;
    private const string OtpHashPrefix = "otp1:";
    private static readonly TimeSpan SendCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan LimitWindow = TimeSpan.FromMinutes(15);
    internal const int OtpLifetimeMinutes = 5;
    private readonly byte[] _otpKey = Convert.FromBase64String(otpSettings.Value.HmacKey);

    public async Task RegisterAsync(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        await CreateAsync(request, UserRole.Customer, null, cancellationToken);
    }

    public Task<AccountDetails> CreateInternalAsync(
        Guid actor, UserRole actorRole, CreateAccountRequest request, CancellationToken cancellationToken) =>
        CreateAsync(request, actorRole switch
        {
            UserRole.Admin => UserRole.Manager,
            UserRole.Manager => UserRole.Staff,
            _ => throw Forbidden()
        }, actor, cancellationToken);

    private async Task<AccountDetails> CreateAsync(
        CreateAccountRequest request, UserRole role, Guid? actor, CancellationToken cancellationToken)
    {
        if (!PasswordPolicy.IsValid(request.Password))
        {
            throw new AppException("Password does not satisfy the password policy.", "PASSWORD_POLICY_VIOLATION");
        }

        emailSender.EnsureAvailable();
        var username = request.Username.Trim().ToLowerInvariant();
        if (username.Length == 0)
        {
            throw new AppException("Username is required.", "BAD_REQUEST");
        }

        var email = request.Email.Trim().ToLowerInvariant();
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
        {
            throw new AppException("A valid email is required.", "BAD_REQUEST");
        }

        if (await users.GetByUsernameAsync(username, cancellationToken) is not null ||
            await users.GetByEmailAsync(email, cancellationToken) is not null)
        {
            throw new AppException("The username or email is already registered.", "ACCOUNT_ALREADY_EXISTS",
                StatusCodes.Status409Conflict);
        }

        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            FullName = request.FullName.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Address = CleanAddress(request.Address),
            Role = role,
            CreatedByUserId = actor,
            MustChangePassword = actor.HasValue,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        await users.AddAsync(user, cancellationToken);
        var code = await AddCodeAsync(user, AccountTokenType.EmailVerification, now, cancellationToken);
        var audit = actor is { } actorId ? Audit(actorId, user, "ACCOUNT_CREATED", new { role = role.ToString() }) : null;
        await accounts.SaveAsync(audit, cancellationToken);
        await emailSender.SendVerificationAsync(email, code, cancellationToken);
        return AccountDetails.FromUser(user);
    }

    public async Task ResendVerificationAsync(EmailLoginRequest request, CancellationToken cancellationToken)
    {
        emailSender.EnsureAvailable();
        var existing = await users.GetByEmailAsync(NormalizeEmail(request.Email), cancellationToken);
        if (existing is null)
            throw InvalidCredentials();

        var message = await accounts.WithAccountLockAsync(existing.Id, async user =>
        {
            if (user is null || !string.Equals(user.Email, existing.Email, StringComparison.OrdinalIgnoreCase) ||
                !VerifyPassword(user, request.Password))
                throw InvalidCredentials();

            if (user.Status != UserStatus.Active || user.EmailVerifiedAt.HasValue)
            {
                throw new AppException("Verification is not pending for this account.", "VERIFICATION_NOT_PENDING",
                    StatusCodes.Status409Conflict);
            }

            var (code, error) = await RotateCodeAsync(user, AccountTokenType.EmailVerification, cancellationToken);
            if (error is not null)
                throw new AppException(error == "EMAIL_COOLDOWN"
                    ? "Wait before requesting another verification email."
                    : "Too many codes or attempts. Try again later.", error, StatusCodes.Status429TooManyRequests);

            return (user.Email, Code: code!);
        }, cancellationToken);
        await emailSender.SendVerificationAsync(message.Email, message.Code, cancellationToken);
    }

    public Task VerifyEmailAsync(VerifyAccountEmailRequest request, CancellationToken cancellationToken) =>
        UseCodeAsync(request.Email, request.Token, AccountTokenType.EmailVerification, request.Password, cancellationToken);

    public async Task SendPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = NormalizeEmail(email);
        var existing = await users.GetByEmailAsync(normalized, cancellationToken);
        if (existing is null) return;

        var message = await accounts.WithAccountLockAsync<(string Email, string Code)?>(existing.Id, async user =>
        {
            if (user is null || !CanResetPassword(user) ||
                !string.Equals(user.Email, normalized, StringComparison.OrdinalIgnoreCase)) return null;
            var (code, _) = await RotateCodeAsync(user, AccountTokenType.PasswordReset, cancellationToken);
            return code is null ? null : (user.Email, code);
        }, cancellationToken);
        if (message is { } value)
            await emailSender.SendPasswordResetAsync(value.Email, value.Code, cancellationToken);
    }

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
            throw new AppException("Password confirmation does not match.", "PASSWORD_CONFIRMATION_MISMATCH");
        if (!PasswordPolicy.IsValid(request.NewPassword))
            throw new AppException("Password does not satisfy the password policy.", "PASSWORD_POLICY_VIOLATION");

        return UseCodeAsync(request.Email, request.Token, AccountTokenType.PasswordReset, request.NewPassword, cancellationToken);
    }

    private async Task UseCodeAsync(string email, string code, AccountTokenType type,
        string password, CancellationToken cancellationToken)
    {
        var normalized = NormalizeEmail(email);
        var existing = await users.GetByEmailAsync(normalized, cancellationToken);
        if (existing is null) throw InvalidCode(type);

        var reset = type == AccountTokenType.PasswordReset;
        var error = await accounts.WithAccountLockAsync<AppException?>(existing.Id, async user =>
        {
            if (user is null || user.Status != UserStatus.Active ||
                !string.Equals(user.Email, normalized, StringComparison.OrdinalIgnoreCase) ||
                (reset ? !CanResetPassword(user) : !VerifyPassword(user, password)))
                return InvalidCode(type);

            var now = DateTime.UtcNow;
            var history = await accounts.GetRecentTokensAsync(user.Id, type, now - LimitWindow, now, cancellationToken);
            var issued = history.Where(IsOtp).ToArray();
            var token = issued.MaxBy(record => record.CreatedAt);
            if (token is null || !string.Equals(token.TargetEmail, user.Email, StringComparison.OrdinalIgnoreCase))
                return InvalidCode(type);

            if (token.FailedAttempts >= MaxAttemptsPerCode ||
                issued.Sum(record => record.FailedAttempts) >= MaxAttemptsPerWindow)
                return AttemptsExceeded(type);

            if (token.UsedAt.HasValue || token.RevokedAt.HasValue || (!reset && user.EmailVerifiedAt.HasValue))
                return InvalidCode(type);

            if (token.ExpiresAt <= now)
                return InvalidCode(type, "OTP_EXPIRED", "The code has expired. Request a new code.");

            if (!MatchesCode(token, user, code))
            {
                token.FailedAttempts++;
                var exhausted = token.FailedAttempts >= MaxAttemptsPerCode ||
                    issued.Sum(record => record.FailedAttempts) >= MaxAttemptsPerWindow;
                if (exhausted) token.RevokedAt = now;
                await accounts.SaveAsync(null, cancellationToken);
                return exhausted ? AttemptsExceeded(type) : InvalidCode(type);
            }

            token.UsedAt = now;
            user.UpdatedAt = now;
            AdvanceSession(user);
            AuditLog? audit = null;
            if (reset)
            {
                user.PasswordHash = passwordHasher.HashPassword(user, password);
                user.MustChangePassword = false;
                RevokeOutstanding(history, now);
                audit = Audit(user.Id, user, "PASSWORD_RESET");
            }
            else
            {
                user.EmailVerifiedAt = now;
            }

            await accounts.SaveAsync(audit, cancellationToken);
            return null;
        }, cancellationToken);

        // Business errors are surfaced after the transaction commits failed attempts.
        if (error is not null) throw error;
    }

    private async Task<(string? Code, string? Error)> RotateCodeAsync(User user, AccountTokenType type,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var history = await accounts.GetRecentTokensAsync(user.Id, type, now - LimitWindow, now, cancellationToken);
        var issued = history.Where(IsOtp).ToArray();
        if (issued.Any(token => token.CreatedAt > now - SendCooldown)) return (null, "EMAIL_COOLDOWN");
        if (issued.Length >= MaxSendsPerWindow ||
            issued.Sum(token => token.FailedAttempts) >= MaxAttemptsPerWindow)
            return (null, "OTP_RATE_LIMITED");

        RevokeOutstanding(history, now);
        var code = await AddCodeAsync(user, type, now, cancellationToken, issued);
        await accounts.SaveAsync(null, cancellationToken);
        return (code, null);
    }

    private async Task<string> AddCodeAsync(User user, AccountTokenType type, DateTime now,
        CancellationToken cancellationToken, IReadOnlyList<AccountToken>? recentOtps = null)
    {
        string code;
        do
        {
            code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        }
        while (recentOtps is not null && recentOtps.Any(token => MatchesCode(token, user, code)));

        var token = new AccountToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TargetEmail = user.Email,
            TokenHash = string.Empty,
            TokenType = type,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(OtpLifetimeMinutes)
        };
        token.TokenHash = OtpHashPrefix + Convert.ToHexString(ComputeCodeMac(token, user, code));
        await accounts.AddTokenAsync(token, cancellationToken);
        return code;
    }

    private static void RevokeOutstanding(IEnumerable<AccountToken> tokens, DateTime now)
    {
        foreach (var previous in tokens.Where(token => token.UsedAt is null && token.RevokedAt is null))
            previous.RevokedAt = now;
    }

    private static bool IsOtp(AccountToken token) =>
        token.TokenHash.StartsWith(OtpHashPrefix, StringComparison.Ordinal);

    private bool MatchesCode(AccountToken token, User user, string code) =>
        CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(token.TokenHash.AsSpan(OtpHashPrefix.Length)), ComputeCodeMac(token, user, code));

    private byte[] ComputeCodeMac(AccountToken token, User user, string code)
    {
        var version = token.TokenType == AccountTokenType.PasswordReset ? user.TokenVersion : 0;
        var input = FormattableString.Invariant($"otp1:{user.Id:N}:{token.TokenType}:{token.Id:N}:{version}:{code}");
        return HMACSHA256.HashData(_otpKey, Encoding.UTF8.GetBytes(input));
    }

    private static AppException AttemptsExceeded(AccountTokenType type) =>
        InvalidCode(type, "OTP_ATTEMPTS_EXCEEDED", "Too many incorrect codes. Request a new code when available.");

    private static bool CanResetPassword(User user) => user.Status == UserStatus.Active &&
        user.EmailVerifiedAt.HasValue && !string.IsNullOrWhiteSpace(user.PasswordHash);

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static AppException InvalidCode(AccountTokenType type, string code = "INVALID_VERIFICATION_TOKEN",
        string message = "Email verification code is invalid, used, or revoked.") =>
        type == AccountTokenType.PasswordReset
            ? new("Password reset code is invalid or expired. Request a new code if needed.", "INVALID_RESET_TOKEN")
            : new(message, code);

    private static AppException InvalidCredentials() =>
        new("Invalid email or password.", "INVALID_CREDENTIALS", StatusCodes.Status401Unauthorized);

    private bool VerifyPassword(User user, string password)
    {
        if (string.IsNullOrWhiteSpace(user.PasswordHash)) return false;
        try
        {
            return passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public Task<AccountPage> ListAsync(AccountListRequest request, CancellationToken cancellationToken) =>
        accounts.ListAsync(request.Search?.Trim(), ParseRole(request.Role),
            request.Status is null ? null : ParseStatus(request.Status),
            request.Page, request.PageSize, cancellationToken);

    public async Task<AccountDetails> GetAsync(Guid id, CancellationToken cancellationToken) =>
        AccountDetails.FromUser(await RequireUserAsync(id, false, cancellationToken));

    public async Task<AccountDetails> UpdateAsync(
        Guid actor, Guid id, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await RequireManagedUserAsync(id, cancellationToken);
        ApplyProfile(user, request);
        await accounts.SaveAsync(Audit(actor, user, "ACCOUNT_PROFILE_UPDATED"), cancellationToken);
        return AccountDetails.FromUser(user);
    }

    public async Task<AccountDetails> SetStatusAsync(
        Guid actor, Guid id, string value, CancellationToken cancellationToken)
    {
        var status = ParseStatus(value);
        var user = await RequireManagedUserAsync(id, cancellationToken);
        if (user.Status != status)
        {
            var previous = user.Status;
            AdvanceSession(user);
            user.Status = status;
            user.UpdatedAt = DateTime.UtcNow;
            await accounts.SaveAsync(Audit(actor, user, "ACCOUNT_STATUS_CHANGED",
                new { status = status.ToString() }, new { status = previous.ToString() }), cancellationToken);
        }
        return AccountDetails.FromUser(user);
    }

    public async Task<AccountDetails> RequirePasswordChangeAsync(Guid actor, Guid id, CancellationToken cancellationToken)
    {
        var user = await RequireManagedUserAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            throw new AppException("There is no password to change.", "PASSWORD_NOT_SET", StatusCodes.Status409Conflict);
        }

        if (!user.MustChangePassword)
        {
            AdvanceSession(user);
            user.MustChangePassword = true;
            user.UpdatedAt = DateTime.UtcNow;
            await accounts.SaveAsync(Audit(actor, user, "ACCOUNT_PASSWORD_CHANGE_REQUIRED",
                new { mustChangePassword = true }), cancellationToken);
        }
        return AccountDetails.FromUser(user);
    }

    public async Task<CurrentUserResponse> UpdateProfileAsync(
        Guid id, int tokenVersion, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(id, cancellationToken, trackChanges: true);
        if (user is null || !AccountAccess.IsSessionValid(user, tokenVersion))
        {
            throw new AppException("Authentication is required.", "UNAUTHORIZED", StatusCodes.Status401Unauthorized);
        }

        if (user.MustChangePassword) throw Forbidden();
        ApplyProfile(user, request);
        await accounts.SaveAsync(null, cancellationToken);
        return CurrentUserResponse.FromUser(user);
    }

    private async Task<User> RequireManagedUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await RequireUserAsync(id, true, cancellationToken);
        if (user.Role == UserRole.Admin) throw Forbidden();
        return user;
    }

    private async Task<User> RequireUserAsync(Guid id, bool trackChanges, CancellationToken cancellationToken) =>
        await users.GetByIdAsync(id, cancellationToken, trackChanges) ??
            throw new AppException("Account not found.", "ACCOUNT_NOT_FOUND", StatusCodes.Status404NotFound);

    private static void ApplyProfile(User user, UpdateProfileRequest request)
    {
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber.Trim();
        user.Address = CleanAddress(request.Address);
        user.UpdatedAt = DateTime.UtcNow;
    }

    private static string? CleanAddress(string? address) =>
        string.IsNullOrWhiteSpace(address) ? null : address.Trim();

    private static void AdvanceSession(User user)
    {
        if (user.TokenVersion == int.MaxValue)
        {
            throw new AppException("The account version cannot be advanced.", "ACCOUNT_VERSION_CONFLICT",
                StatusCodes.Status409Conflict);
        }
        user.TokenVersion++;
    }

    private static AuditLog Audit(Guid actor, User user, string action, object? after = null, object? before = null) => new()
    {
        ActorUserId = actor,
        EntityId = user.Id,
        EntityType = nameof(User),
        Action = action,
        OldValues = before is null ? null : JsonSerializer.Serialize(before),
        NewValues = after is null ? null : JsonSerializer.Serialize(after),
        CreatedAt = DateTime.UtcNow
    };

    private static UserRole? ParseRole(string? role) => role switch
    {
        null => null,
        "Admin" => UserRole.Admin,
        "Manager" => UserRole.Manager,
        "Staff" => UserRole.Staff,
        "Customer" => UserRole.Customer,
        _ => throw new AppException("Invalid role filter.", "INVALID_ACCOUNT_FILTER")
    };

    private static UserStatus ParseStatus(string status) => status switch
    {
        "Active" => UserStatus.Active,
        "Locked" => UserStatus.Locked,
        _ => throw new AppException("Invalid account status.", "INVALID_ACCOUNT_FILTER")
    };

    private static AppException Forbidden() => new("Access is forbidden.", "FORBIDDEN", StatusCodes.Status403Forbidden);
}
