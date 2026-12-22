using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.Common;

internal static class AccountAccess
{
    public static bool IsSessionValid(User user, int tokenVersion) =>
        user.Status == UserStatus.Active &&
        user.EmailVerifiedAt.HasValue &&
        user.TokenVersion == tokenVersion &&
        Enum.IsDefined(user.Role);
}
