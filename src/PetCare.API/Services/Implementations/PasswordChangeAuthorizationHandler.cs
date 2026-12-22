using Microsoft.AspNetCore.Authorization;
using PetCare.API.Common;

namespace PetCare.API.Services.Implementations;

public sealed class PasswordChangeAuthorizationHandler : IAuthorizationHandler
{
    public Task HandleAsync(AuthorizationHandlerContext context)
    {
        var endpoint = context.Resource is HttpContext httpContext
            ? httpContext.GetEndpoint()
            : context.Resource as Endpoint;

        // Áp dụng giới hạn cho mọi policy, kể cả các endpoint chỉ khai báo Role.
        if (context.User.HasClaim(JwtClaims.MustChangePassword, "true") &&
            endpoint?.Metadata.GetMetadata<AllowWhenPasswordChangeRequiredAttribute>() is null)
        {
            context.Fail();
        }

        return Task.CompletedTask;
    }
}
