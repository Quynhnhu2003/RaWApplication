using Microsoft.AspNetCore.Identity;
using RaWMVC.Areas.Identity.Data;

namespace RaWMVC.Seeders;

public static class RoleSeeder
{
    public const string AdminRole = "Admintrator";
    public const string AuthorRole = "Author";

    public static async Task SeedAsync(
        RoleManager<RaWMVCRole> roleManager)
    {
        var roles = new[]
        {
            new RaWMVCRole
            {
                Name = AdminRole,
                Description = "Manages the RaW platform and community.",
                Position = 1
            },
            new RaWMVCRole
            {
                Name = AuthorRole,
                Description = "Creates and publishes original stories.",
                Position = 2
            }
        };

        foreach (var role in roles)
        {
            if (await roleManager.RoleExistsAsync(role.Name!))
            {
                Console.WriteLine($"Role already exists: {role.Name}");
                continue;
            }

            var result = await roleManager.CreateAsync(role);

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    string.Join("; ",
                        result.Errors.Select(e => e.Description)));
            }

            Console.WriteLine($"Created role: {role.Name}");
        }
    }
}
