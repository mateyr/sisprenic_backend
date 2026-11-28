using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using Sisprenic.Api.Authorization;

namespace Sisprenic.Api.Database;

public static class AdminSeeder
{
    public static async Task SeedAsync(
        UserManager<IdentityUser> userManager,
        SisprenicContext context,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        string adminEmail = configuration["AdminUser:Email"]
            ?? throw new InvalidOperationException("Missing configuration value 'AdminUser:Email'.");
        string adminPassword = configuration["AdminUser:Password"]
            ?? throw new InvalidOperationException("Missing configuration value 'AdminUser:Password'.");

        IdentityUser admin = await UserSeedHelper.EnsureUserAsync(userManager, adminEmail, adminEmail, adminPassword);

        List<string> menuClaims = await context.Menu
            .Where(m => m.RequiredClaim != null)
            .Select(m => m.RequiredClaim!)
            .ToListAsync(cancellationToken);

        // The admin gets every defined permission (create/update/delete included, not only
        // the menu's read claims), plus any menu claim not declared in Permissions.
        HashSet<string> desiredPermissions = Permissions.All.ToHashSet();
        desiredPermissions.UnionWith(menuClaims);

        await UserSeedHelper.EnsurePermissionsAsync(userManager, admin, desiredPermissions);
    }
}
