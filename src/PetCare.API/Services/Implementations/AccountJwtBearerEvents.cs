using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using PetCare.API.Common;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class AccountJwtBearerEvents(IUserRepository userRepository) : JwtBearerEvents
{
    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (principal is null || principal.Identity is not ClaimsIdentity identity ||
            !JwtClaims.TryReadSession(principal, out var userId, out var tokenVersion))
        {
            context.Fail("Invalid access token.");
            return;
        }

        var roles = principal.FindAll(JwtClaims.Role).ToArray();
        if (roles.Length != 1)
        {
            context.Fail("Invalid access token.");
            return;
        }

        var user = await userRepository.GetByIdAsync(userId, context.HttpContext.RequestAborted);
        if (user is null || !AccountAccess.IsSessionValid(user, tokenVersion) ||
            !string.Equals(roles[0].Value, user.Role.ToString(), StringComparison.Ordinal))
        {
            context.Fail("Invalid access token.");
            return;
        }

        // Dùng trạng thái đổi mật khẩu hiện tại của tài khoản để kiểm tra Authorization.
        foreach (var existingClaim in identity.FindAll(JwtClaims.MustChangePassword).ToArray())
        {
            identity.RemoveClaim(existingClaim);
        }

        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(JwtClaims.MustChangePassword, "true", ClaimValueTypes.Boolean));
        }
    }
}
