using Final_Project.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Final_Project.Services;

internal static class AccountSetup
{
    public static async Task RunAsync(IServiceProvider services, string[] args)
    {
        if (args is ["db-update"])
        {
            await services.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
            return;
        }

        if (args is not ["create-account", var role, var email, var fullName] ||
            !AccountRole.All.Contains(role, StringComparer.Ordinal))
        {
            throw new ArgumentException("Use create-account <Customer|Worker|Administrator> <email> <full-name>.");
        }

        var password = Environment.GetEnvironmentVariable("GREENLAWN_ACCOUNT_PASSWORD")
            ?? throw new InvalidOperationException("Set GREENLAWN_ACCOUNT_PASSWORD for this command.");
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync(role))
        {
            EnsureSucceeded(await roles.CreateAsync(new IdentityRole(role)));
        }

        var db = services.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new ApplicationUser
        {
            UserName = Guid.NewGuid().ToString("N"),
            Email = email.Trim(),
            FullName = fullName.Trim()
        };
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        EnsureSucceeded(await users.CreateAsync(user, password));
        EnsureSucceeded(await users.AddToRoleAsync(user, role));
        await transaction.CommitAsync();
        Console.WriteLine($"Created {role} account for {email}.");
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
        }
    }
}
