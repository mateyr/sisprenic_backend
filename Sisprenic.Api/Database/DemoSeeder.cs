using Microsoft.AspNetCore.Identity;

using Sisprenic.Api.Authorization;

namespace Sisprenic.Api.Database;

// Public demo account for the portfolio deployment. Its credentials are shown on the
// login page, so it only gets the finished modules: users, roles, settings and reports
// stay hidden from its menu and return 403 from the API.
public static class DemoSeeder
{
    public static readonly IReadOnlyList<string> DemoPermissions =
    [
        Permissions.Dashboard.Read,

        Permissions.Clients.Read,
        Permissions.Clients.Create,
        Permissions.Clients.Update,
        Permissions.Clients.Delete,

        Permissions.Loans.Read,
        Permissions.Loans.Create,
        Permissions.Loans.Update,
        Permissions.Loans.Delete,

        Permissions.Payments.Read,
        Permissions.Payments.Create,
        Permissions.Payments.Delete,
    ];

    public static async Task SeedAsync(
        UserManager<IdentityUser> userManager,
        IConfiguration configuration)
    {
        // The demo account is opt-in: without a DemoUser section it is simply not created.
        IConfigurationSection section = configuration.GetSection("DemoUser");
        if (!section.Exists())
        {
            return;
        }

        string userName = section["UserName"]
            ?? throw new InvalidOperationException("Missing configuration value 'DemoUser:UserName'.");
        string email = section["Email"]
            ?? throw new InvalidOperationException("Missing configuration value 'DemoUser:Email'.");
        string password = section["Password"]
            ?? throw new InvalidOperationException("Missing configuration value 'DemoUser:Password'.");

        IdentityUser demo = await UserSeedHelper.EnsureUserAsync(userManager, userName, email, password);

        // The password is public, so anyone could lock the account by failing it on purpose.
        if (await userManager.GetLockoutEnabledAsync(demo))
        {
            await userManager.SetLockoutEnabledAsync(demo, false);
        }

        await UserSeedHelper.EnsurePermissionsAsync(userManager, demo, DemoPermissions);
    }
}
