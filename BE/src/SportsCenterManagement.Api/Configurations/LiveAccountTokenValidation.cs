using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Api.Configurations;

public static class LiveAccountTokenValidation
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var userId=context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
            ??context.Principal?.FindFirstValue("sub");
        var users=context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user=userId is null?null:await users.FindByIdAsync(userId);
        if(user is null ||user.AccountStatus!="Active"||!user.EmailConfirmed||await users.IsLockedOutAsync(user))
        {
            context.Fail("The account no longer permits access.");return;
        }
        var tokenStamp=context.Principal?.FindFirstValue("security_stamp");
        if(!string.IsNullOrEmpty(user.SecurityStamp)
            &&!string.Equals(tokenStamp,user.SecurityStamp,StringComparison.Ordinal))
        {
            context.Fail("The security stamp is no longer valid; sign in again.");return;
        }
        var currentRoles=await users.GetRolesAsync(user);
        var tokenRoles=context.Principal!.FindAll(ClaimTypes.Role).Select(x=>x.Value);
        if(tokenRoles.Any(role=>!currentRoles.Contains(role,StringComparer.OrdinalIgnoreCase)))
        {
            context.Fail("The account roles changed; sign in again.");
        }
    }
}
