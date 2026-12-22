using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using PetCare.API.Exceptions;

namespace PetCare.API.Common;

public static class JwtClaims
{
    public const string Role = "role";
    public const string TokenVersion = "ver";
    public const string MustChangePassword = "must_change_password";

    public static bool TryReadSession(
        ClaimsPrincipal principal,
        out Guid userId,
        out int tokenVersion)
    {
        userId = Guid.Empty;
        tokenVersion = 0;

        var subjects = principal.FindAll(JwtRegisteredClaimNames.Sub).ToArray();
        var versions = principal.FindAll(TokenVersion).ToArray();

        return subjects.Length == 1 &&
               versions.Length == 1 &&
               Guid.TryParse(subjects[0].Value, out userId) &&
               userId != Guid.Empty &&
               int.TryParse(versions[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out tokenVersion);
    }

    public static (Guid UserId, int TokenVersion) GetRequiredSession(ClaimsPrincipal principal)
    {
        if (!TryReadSession(principal, out var userId, out var tokenVersion))
        {
            throw new AppException("Authentication is required.", "UNAUTHORIZED", StatusCodes.Status401Unauthorized);
        }

        return (userId, tokenVersion);
    }
}
