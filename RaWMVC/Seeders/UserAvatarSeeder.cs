
using Microsoft.AspNetCore.Identity;
using RaWMVC.Areas.Identity.Data;

namespace RaWMVC.Seeders;

public static class UserAvatarSeeder
{
    private const int AvatarCount = 17;

    public static string GetAvatarPath(int index)
    {
        var avatarNumber = (index % AvatarCount) + 1;

        return $"/assets/img/avatar{avatarNumber}.jpg";
    }

    public static void ValidateAssets(
        IWebHostEnvironment environment)
    {
        for (int i = 0; i < AvatarCount; i++)
        {
            var relativePath = GetAvatarPath(i)
                .TrimStart('/');

            var fullPath = Path.Combine(
                environment.WebRootPath,
                relativePath);

            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException(
                    $"Avatar asset not found: {fullPath}");
            }
        }
    }

    public static async Task SeedAsync(
        UserManager<RaWMVCUser> userManager,
        IEnumerable<(RaWMVCUser Profile, string? Role)> profiles)
    {
        int updated = 0;
        int skipped = 0;
        int index = 0;

        foreach (var item in profiles)
        {
            var avatarPath = GetAvatarPath(index);

            index++;

            var user = await userManager.FindByNameAsync(
                item.Profile.UserName!);

            if (user == null)
            {
                throw new InvalidOperationException(
                    $"Demo user not found: {item.Profile.UserName}");
            }

            // Preserve existing profile pictures.
            if (!string.IsNullOrWhiteSpace(user.ProfilePicture) ||
                !string.IsNullOrWhiteSpace(user.AvatarUrl))
            {
                skipped++;
                continue;
            }

            user.ProfilePicture = avatarPath;
            user.AvatarUrl = avatarPath;

            var result = await userManager.UpdateAsync(user);

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to update avatar for {user.UserName}: " +
                    string.Join("; ",
                        result.Errors.Select(e => e.Description)));
            }

            updated++;

            Console.WriteLine(
                $"Updated avatar: {user.UserName} -> {avatarPath}");
        }

        Console.WriteLine("==============================");
        Console.WriteLine("AVATAR SEEDING SUMMARY");
        Console.WriteLine("==============================");
        Console.WriteLine($"Updated avatars: {updated}");
        Console.WriteLine($"Skipped users: {skipped}");
        Console.WriteLine($"Processed users: {updated + skipped}");
    }
}
