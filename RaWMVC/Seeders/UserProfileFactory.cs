
using Bogus;
using RaWMVC.Areas.Identity.Data;

namespace RaWMVC.Seeders;

public static class UserProfileFactory
{
    public static List<(RaWMVCUser Profile, string? Role)> Generate(
        SeedOptions options)
    {
        var profiles = new List<(RaWMVCUser Profile, string? Role)>();

        var usernames = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var faker = new Faker("en")
        {
            Random = new Randomizer(options.RandomSeed)
        };

        var now = DateTime.UtcNow;

        void AddProfile(
            string username,
            string firstName,
            string lastName,
            string introduction,
            string? role)
        {
            if (!usernames.Add(username))
                throw new InvalidOperationException(
                    $"Duplicate username: {username}");

            var profile = new RaWMVCUser
            {
                UserName = username,
                Email = username.ToLowerInvariant() + "@example.com",
                FirstName = firstName,
                LastName = lastName,
                Introduction = introduction,

                DateOfBirth = DateOnly.FromDateTime(
                    faker.Date.Between(
                        now.AddYears(-45),
                        now.AddYears(-18))),

                JoinedDate = faker.Date.Between(
                    now.AddMonths(-options.HistoryMonths),
                    now),

                ProfilePicture = UserAvatarSeeder.GetAvatarPath(
                    profiles.Count),

                AvatarUrl = UserAvatarSeeder.GetAvatarPath(
                    profiles.Count)
            };

            profiles.Add((profile, role));
        }

        // 1. Administrators

        AddProfile(
            "RaWOfficial",
            "RaW",
            "Administration",
            "The official account of RaW. A home for readers and writers.",
            RoleSeeder.AdminRole);

        AddProfile(
            "AlexMorgan",
            "Alexander",
            "Morgan",
            "Community moderator, book enthusiast and lifelong learner.",
            RoleSeeder.AdminRole);

        // 2. Featured authors

        AddProfile(
            "LunaWrites",
            "Luna",
            "Bennett",
            "Writing fantasy stories about forgotten worlds and unexpected journeys.",
            RoleSeeder.AuthorRole);

        AddProfile(
            "EthanInk",
            "Ethan",
            "Walker",
            "Adventure writer inspired by history, mythology and distant places.",
            RoleSeeder.AuthorRole);

        AddProfile(
            "VelvetQuill",
            "Olivia",
            "Mitchell",
            "Turning everyday moments into heartfelt romance stories.",
            RoleSeeder.AuthorRole);

        AddProfile(
            "MidnightQuill",
            "Sophia",
            "Morgan",
            "Mystery writer exploring secrets hidden beneath ordinary lives.",
            RoleSeeder.AuthorRole);

        AddProfile(
            "PaperAndInk",
            "Amelia",
            "Collins",
            "Coffee, quiet mornings and stories that stay with you.",
            RoleSeeder.AuthorRole);

        AddProfile(
            "TheQuietPen",
            "Charlotte",
            "Hayes",
            "Writing about human connections and the beauty of small things.",
            RoleSeeder.AuthorRole);

        // 3. Featured readers

        AddProfile(
            "BookishMia",
            "Mia",
            "Anderson",
            "Always looking for another book to fall in love with.",
            null);

        AddProfile(
            "RainyPages",
            "Emma",
            "Parker",
            "Rainy afternoons, warm tea and a good story.",
            null);

        AddProfile(
            "OliverReads",
            "Oliver",
            "James",
            "Fantasy and science fiction are my favorite escapes.",
            null);

        AddProfile(
            "SilentReader",
            "Noah",
            "Carter",
            "Usually reading quietly, occasionally leaving a comment.",
            null);

        // 4. Random profile content

        string[] authorBios =
        {
            "Aspiring novelist exploring new worlds through fiction.",
            "Writing stories one chapter at a time.",
            "Inspired by imagination, music and everyday life.",
            "Creating characters and worlds worth remembering.",
            "Sharing original stories with fellow book lovers.",
            "A storyteller with a passion for creative writing.",
            "Writing fiction about life, dreams and human connections.",
            "Building imaginary worlds in my spare time."
        };

        string[] readerBios =
        {
            "Always searching for my next favorite story.",
            "Reading is my favorite way to relax.",
            "A lover of fantasy, adventure and mystery.",
            "Collecting stories and discovering new authors.",
            "Books, coffee and peaceful afternoons.",
            "Enjoying fictional worlds whenever I have free time.",
            "Here to discover stories and support talented writers.",
            "One more chapter before bedtime.",
            "A curious reader who enjoys exploring different genres.",
            "Reading stories from around the world."
        };

        void GenerateRandomProfiles(
            int count,
            string? role,
            string[] bios)
        {
            for (int i = 0; i < count; i++)
            {
                var firstName = faker.Name.FirstName();
                var lastName = faker.Name.LastName();

                var baseName = new string(
                    (firstName + lastName)
                    .Where(c =>
                        (c >= 'a' && c <= 'z') ||
                        (c >= 'A' && c <= 'Z'))
                    .ToArray());

                if (string.IsNullOrEmpty(baseName))
                    baseName = "BookLover";

                var username = baseName;
                var suffix = 2;

                while (usernames.Contains(username))
                {
                    username = baseName + suffix;
                    suffix++;
                }

                AddProfile(
                    username,
                    firstName,
                    lastName,
                    faker.PickRandom(bios),
                    role);
            }
        }

        // 5. Complete the remaining profiles

        GenerateRandomProfiles(
            options.AdminCount - 2,
            RoleSeeder.AdminRole,
            new[] { "Supporting the RaW reading community." });

        GenerateRandomProfiles(
            options.AuthorCount - 6,
            RoleSeeder.AuthorRole,
            authorBios);

        GenerateRandomProfiles(
            options.ReaderCount - 4,
            null,
            readerBios);

        if (profiles.Count != options.UserCount)
        {
            throw new InvalidOperationException(
                "Generated user count does not match SeedOptions.");
        }

        return profiles;
    }
}
