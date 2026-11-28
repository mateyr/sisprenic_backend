using System.Security.Claims;

using Microsoft.AspNetCore.Identity;

using Sisprenic.Api.Authorization;

namespace Sisprenic.Api.Database;

internal static class UserSeedHelper
{
    public static async Task<IdentityUser> EnsureUserAsync(
        UserManager<IdentityUser> userManager,
        string userName,
        string email,
        string password)
    {
        IdentityUser? existing = await userManager.FindByNameAsync(userName);
        if (existing is not null)
        {
            return existing;
        }

        IdentityUser user = new IdentityUser
        {
            UserName = userName,
            Email = email
        };

        IdentityResult result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            string errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to create user '{userName}': {errors}");
        }

        return user;
    }

    // Only adds missing permission claims; never removes existing ones.
    public static async Task EnsurePermissionsAsync(
        UserManager<IdentityUser> userManager,
        IdentityUser user,
        IEnumerable<string> desiredPermissions)
    {
        IList<Claim> existingClaims = await userManager.GetClaimsAsync(user);

        HashSet<string> existingPermissions = existingClaims
            .Where(c => c.Type == Permissions.ClaimType)
            .Select(c => c.Value)
            .ToHashSet();

        List<Claim> claims = desiredPermissions
            .Distinct()
            .Where(value => !existingPermissions.Contains(value))
            .Select(value => new Claim(Permissions.ClaimType, value))
            .ToList();

        if (claims.Count == 0)
        {
            return;
        }

        IdentityResult result = await userManager.AddClaimsAsync(user, claims);
        if (!result.Succeeded)
        {
            string errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to assign permission claims to user '{user.UserName}': {errors}");
        }
    }
}
