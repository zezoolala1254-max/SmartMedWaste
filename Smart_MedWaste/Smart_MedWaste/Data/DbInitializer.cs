using Microsoft.AspNetCore.Identity;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Data;

public static class DbInitializer
{
    public static async Task SeedRolesAndAdminAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();

        string[] roles = ["Admin", "Facility", "Carrier", "Station"];

        foreach(var role in roles)
        {
            if(!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var adminEmail = configuration["AdminSettings:Email"];
        var adminPassword = configuration["AdminSettings:Password"];
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        if(string.IsNullOrWhiteSpace(adminEmail))
            throw new InvalidOperationException(
                "AdminSettings:Email is not configured. Set it in appsettings.json.");

        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if(adminUser != null)
        {
            // The admin already exists, so no password is needed to start the app.
            if(!await userManager.IsInRoleAsync(adminUser, "Admin"))
                await userManager.AddToRoleAsync(adminUser, "Admin");

            return;
        }

        if(string.IsNullOrWhiteSpace(adminPassword))
            throw new InvalidOperationException(
                "No admin account exists yet and AdminSettings:Password is not set. " +
                "From the Smart_MedWaste project folder run: dotnet user-secrets set \"AdminSettings:Password\" \"<choose a password>\"");

        adminUser = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true,
            IsApproved = true
        };

        var result = await userManager.CreateAsync(adminUser, adminPassword);
        if(!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Could not create the admin account: {errors}");
        }

        await userManager.AddToRoleAsync(adminUser, "Admin");
        logger.LogInformation("Admin account {Email} was created.", adminEmail);
    }
}
