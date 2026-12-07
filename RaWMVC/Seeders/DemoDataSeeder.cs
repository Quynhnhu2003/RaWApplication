
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using System.Security.Cryptography;

namespace RaWMVC.Seeders;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(
        IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<RaWMVCRole>>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<RaWMVCUser>>();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<RaWDbContext>();

        var identityContext = scope.ServiceProvider
            .GetRequiredService<RaWIdentityContext>();

        var configuration = scope.ServiceProvider
            .GetRequiredService<IConfiguration>();

        ValidateDatabase(dbContext, "RaWDbContextDemo");

        ValidateDatabase(
            identityContext,
            "RaWIdentityContext");

        var options = new SeedOptions();
        var environment = scope.ServiceProvider
            .GetRequiredService<IWebHostEnvironment>();

        UserAvatarSeeder.ValidateAssets(environment);

        var demoPassword = configuration["DemoSeed:Password"];

        if (string.IsNullOrWhiteSpace(demoPassword))
        {
            throw new InvalidOperationException(
                "DemoSeed:Password has not been configured.");
        }

        var profiles = UserProfileFactory.Generate(options);

        var expectedUsernames = profiles
            .Select(p => p.Profile.UserName!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingUsernames = await userManager.Users
            .Select(u => u.UserName)
            .ToListAsync();

        if (existingUsernames.Any(u =>
            u == null || !expectedUsernames.Contains(u)))
        {
            throw new InvalidOperationException(
                "Unexpected accounts found. Seeding aborted.");
        }

        Console.WriteLine("==============================");
        Console.WriteLine("RaW Demo Data Seeder");
        Console.WriteLine("==============================");

        // Step 1: Roles

        Console.WriteLine("Step 1: Seeding roles...");

        await RoleSeeder.SeedAsync(roleManager);

        // Step 2: Users

        Console.WriteLine("Step 2: Seeding users...");

        var demoAccounts = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            "RaWOfficial",
            "AlexMorgan",
            "LunaWrites",
            "EthanInk",
            "VelvetQuill",
            "MidnightQuill",
            "PaperAndInk",
            "TheQuietPen",
            "BookishMia",
            "RainyPages",
            "OliverReads",
            "SilentReader"
        };

        int processed = 0;

        foreach (var item in profiles)
        {
            var password = demoAccounts.Contains(
                item.Profile.UserName!)
                ? demoPassword
                : "Aa1!" + Convert.ToHexString(
                    RandomNumberGenerator.GetBytes(24));

            await UserSeeder.CreateUserAsync(
                userManager,
                dbContext,
                item.Profile,
                password,
                item.Role);

            processed++;

            Console.WriteLine(
                $"Progress: {processed}/{options.UserCount}");
        }
        // Step 2.1: User avatars
        Console.WriteLine("Step 2.1: Seeding user avatars...");

        await UserAvatarSeeder.SeedAsync(
            userManager,
            profiles);

        // Step 3: Verify

        var totalUsers = await userManager.Users.CountAsync();

        var admins = await userManager.GetUsersInRoleAsync(
            RoleSeeder.AdminRole);

        var authors = await userManager.GetUsersInRoleAsync(
            RoleSeeder.AuthorRole);

        var readers = 0;

        foreach (var user in await userManager.Users.ToListAsync())
        {
            var roles = await userManager.GetRolesAsync(user);

            if (roles.Count == 0)
                readers++;
        }

        var readingLists = await dbContext.ReadingLists.CountAsync(r => r.Name == "Current List");

        var libraries = await dbContext.Libraries
            .CountAsync(l => l.StoryId == null);

        Console.WriteLine("==============================");
        Console.WriteLine("USER SEEDING SUMMARY");
        Console.WriteLine("==============================");

        Console.WriteLine($"Total users: {totalUsers}");
        Console.WriteLine($"Administrators: {admins.Count}");
        Console.WriteLine($"Authors: {authors.Count}");
        Console.WriteLine($"Readers: {readers}");
        Console.WriteLine($"Default reading lists: {readingLists}");
        Console.WriteLine($"Default libraries: {libraries}");

        if (totalUsers != options.UserCount ||
            admins.Count != options.AdminCount ||
            authors.Count != options.AuthorCount ||
            readers != options.ReaderCount ||
            readingLists != options.UserCount ||
            libraries != options.UserCount)
        {
            throw new InvalidOperationException(
                "Seeded data does not match expected counts.");
        }

        Console.WriteLine("User seeding completed successfully.");
        Console.WriteLine("Step 4: Seeding categories...");

        await CategorySeeder.SeedAsync(
            dbContext,
            options);

            // Step 5: Stories
        Console.WriteLine("Step 5: Seeding stories...");

        await StorySeeder.SeedAsync(
            dbContext,
            userManager,
            environment,
            options);
        
        // Step 6: Chapters
        Console.WriteLine("Step 6: Seeding chapters...");

        await ChapterSeeder.SeedAsync(
            dbContext,
            options);

        // Step 7: Chapter reads
        Console.WriteLine(
            "Step 7: Seeding chapter reads...");

        await ChapterReadSeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        // Step 8: Chapter likes
        Console.WriteLine(
            "Step 8: Seeding chapter likes...");

        await ChapterLikeSeeder.SeedAsync(
            dbContext,
            userManager,
            options);
            
        // Step 9: Chapter comments
        Console.WriteLine(
            "Step 9: Seeding chapter comments...");

        await ChapterCommentSeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        // Step 10: Follows
        Console.WriteLine(
            "Step 10: Seeding follows...");

        await FollowSeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        // Step 11: Seed reading lists
        Console.WriteLine();
        Console.WriteLine(
            "===== Step 11: Reading List Seeding =====");

        await ReadingListSeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        // Step 12: Seed libraries
        Console.WriteLine();
        Console.WriteLine(
            "===== Step 12: Library Seeding =====");

        await LibrarySeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        // Step 13: Seed community
        Console.WriteLine();
        Console.WriteLine(
            "===== Step 13: Community Seeding =====");

        await CommunitySeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        // Step 14: Seed notifications
        Console.WriteLine();

        Console.WriteLine(
            "===== Step 14: Notification Seeding =====");

        await NotificationSeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        Console.WriteLine("==============================");
        Console.WriteLine("===== Step 15: Report Seeding =====");
        await ReportSeeder.SeedAsync(dbContext, userManager, options);

        Console.WriteLine("DEMO SEEDING COMPLETED");
        Console.WriteLine("==============================");
    }

    public static async Task SeedNotificationsAsync(
    IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var environment = scope.ServiceProvider
            .GetRequiredService<IWebHostEnvironment>();

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Notification seeding is only allowed " +
                "in the Development environment.");
        }

        var dbContext = scope.ServiceProvider
            .GetRequiredService<RaWDbContext>();

        var identityContext = scope.ServiceProvider
            .GetRequiredService<RaWIdentityContext>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<RaWMVCUser>>();

        ValidateDatabase(
            dbContext,
            "RaWDbContextDemo");

        ValidateDatabase(
            identityContext,
            "RaWIdentityContext");

        var options = new SeedOptions();

        Console.WriteLine(
            "========================================");

        Console.WriteLine(
            "RaW Standalone Notification Seeder");

        Console.WriteLine(
            "========================================");

        await NotificationSeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        Console.WriteLine(
            "Standalone notification seeding completed.");
    }

    public static async Task SeedReportsAsync(
    IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var environment = scope.ServiceProvider
            .GetRequiredService<IWebHostEnvironment>();

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Report seeding is only allowed " +
                "in the Development environment.");
        }

        var dbContext = scope.ServiceProvider
            .GetRequiredService<RaWDbContext>();

        var identityContext = scope.ServiceProvider
            .GetRequiredService<RaWIdentityContext>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<RaWMVCUser>>();

        ValidateDatabase(
            dbContext,
            "RaWDbContextDemo");

        ValidateDatabase(
            identityContext,
            "RaWIdentityContext");

        var options = new SeedOptions();

        Console.WriteLine(
            "========================================");

        Console.WriteLine(
            "RaW Standalone Report Seeder");

        Console.WriteLine(
            "========================================");

        await ReportSeeder.SeedAsync(
            dbContext,
            userManager,
            options);

        Console.WriteLine(
            "Standalone report seeding completed.");
    }

    public static async Task BackfillEmailsAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RaWIdentityContext>();
        ValidateDatabase(db, "RaWIdentityContext");
        var normalizer = scope.ServiceProvider.GetRequiredService<ILookupNormalizer>();
        var profiles = UserProfileFactory.Generate(new SeedOptions());
        var expected = profiles.ToDictionary(p => p.Profile.UserName!, p => p.Profile.Email!, StringComparer.OrdinalIgnoreCase);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var users = await db.Users.ToListAsync();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var user in users)
        {
            if (!string.IsNullOrWhiteSpace(user.Email)) used.Add(normalizer.NormalizeEmail(user.Email)!);
            if (!string.IsNullOrWhiteSpace(user.NormalizedEmail)) used.Add(user.NormalizedEmail);
        }
        int updated = 0;
        foreach (var user in users)
        {
            if (!string.IsNullOrWhiteSpace(user.Email) || user.UserName == null || !expected.TryGetValue(user.UserName, out var email)) continue;
            var normalized = normalizer.NormalizeEmail(email)!;
            if (!used.Add(normalized)) throw new InvalidOperationException("Demo email collision; no changes committed.");
            user.Email = email;
            user.NormalizedEmail = normalized;
            updated++;
        }
        var remaining = users.Count(u => string.IsNullOrWhiteSpace(u.Email));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"Demo emails updated: {updated}; remaining missing emails (non-demo): {remaining}");
    }

    private static void ValidateDatabase(
        DbContext context,
        string expectedDatabase)
    {
        var connection = new SqlConnectionStringBuilder(
            context.Database.GetConnectionString());

        if (connection.InitialCatalog != expectedDatabase ||
            connection.DataSource != "127.0.0.1,1433")
        {
            throw new InvalidOperationException(
                "Unexpected database. Demo seeding aborted.");
        }
    }
}
