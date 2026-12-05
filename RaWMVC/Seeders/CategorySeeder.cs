
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;
using RaWMVC.Data.Entities;

namespace RaWMVC.Seeders;

public static class CategorySeeder
{
    // ========================================
    // 1. GENRE DATA
    // ========================================

    private static readonly (string Name, string Description)[] Genres =
    {
        ("Fantasy", "Magical worlds, mythical creatures and extraordinary adventures."),
        ("Romance", "Stories about love, relationships and emotional connections."),
        ("Adventure", "Exciting journeys, discoveries and unexpected challenges."),
        ("Mystery", "Hidden secrets, puzzling events and unanswered questions."),
        ("Slice of Life", "Meaningful moments and experiences in everyday life."),
        ("Science Fiction", "Futuristic worlds, science and advanced technology."),
        ("Action", "Fast-paced stories filled with conflict and intense events."),
        ("Drama", "Emotional conflicts and complex human relationships."),
        ("Thriller", "Suspenseful stories filled with tension and uncertainty."),
        ("Historical", "Stories inspired by historical periods and events."),
        ("Horror", "Frightening encounters, dark mysteries and unsettling events."),
        ("Comedy", "Humorous situations and entertaining characters."),
        ("Supernatural", "Events and beings beyond the natural world."),
        ("School Life", "Friendships, challenges and experiences in school."),
        ("Psychological", "Exploration of the human mind, emotions and behavior.")
    };

    // ========================================
    // 2. TAG DATA
    // ========================================

    private static readonly (string Name, string Description)[] Tags =
    {
        // Fantasy
        ("Magic", "Stories featuring magical abilities and supernatural powers."),
        ("Dragons", "Stories involving dragons and legendary creatures."),
        ("Kingdom", "Stories set in kingdoms and fictional nations."),
        ("Royalty", "Characters belonging to royal families."),
        ("Mythology", "Stories inspired by myths and ancient legends."),
        ("Gods", "Stories featuring divine beings and deities."),
        ("Reincarnation", "Characters experiencing another life after death."),
        ("Isekai", "Characters transported into another world."),
        ("Witchcraft", "Stories involving witches, spells and magical rituals."),
        ("Prophecy", "Events shaped by predictions and foretold destinies."),

        // Romance
        ("First Love", "Characters experiencing love for the first time."),
        ("Slow Burn", "Romantic relationships that develop gradually."),
        ("Forbidden Love", "Love challenged by rules or social expectations."),
        ("Love Triangle", "Romantic conflicts involving three characters."),
        ("Friendship", "Stories emphasizing meaningful friendships."),
        ("Soulmates", "Characters connected by a special bond or destiny."),
        ("Heartbreak", "Emotional experiences of loss and broken relationships."),
        ("Second Chance", "Characters given another opportunity at love or life."),
        ("Fake Dating", "Characters pretending to be in a relationship."),
        ("Secret Love", "Romantic feelings kept hidden from others."),

        // Adventure
        ("Journey", "Characters traveling toward an important destination."),
        ("Exploration", "Discovering unfamiliar places and hidden worlds."),
        ("Survival", "Characters struggling to survive difficult situations."),
        ("Treasure", "Adventures involving valuable or mysterious objects."),
        ("Pirates", "Stories involving pirates and maritime adventures."),
        ("Quest", "Characters pursuing an important mission or goal."),
        ("Warriors", "Stories featuring skilled fighters and warriors."),
        ("Martial Arts", "Stories involving combat skills and martial arts."),
        ("Revenge", "Characters seeking justice or personal revenge."),
        ("Heroism", "Acts of courage, sacrifice and selflessness."),

        // Mystery
        ("Detective", "Stories featuring detectives and problem solving."),
        ("Crime", "Stories involving criminal activities and their consequences."),
        ("Secrets", "Hidden information that influences the story."),
        ("Investigation", "Characters searching for evidence and answers."),
        ("Suspense", "Uncertainty and tension surrounding future events."),
        ("Betrayal", "Broken trust and unexpected disloyalty."),
        ("Conspiracy", "Secret plans and hidden organizations."),
        ("Murder Mystery", "Investigations surrounding mysterious deaths."),
        ("Ghosts", "Stories featuring spirits and ghostly encounters."),
        ("Paranormal", "Unexplained events beyond scientific understanding."),

        // Science Fiction
        ("Artificial Intelligence", "Stories featuring intelligent machines and AI."),
        ("Time Travel", "Characters traveling between different time periods."),
        ("Space", "Stories set beyond Earth or involving space exploration."),
        ("Robots", "Stories featuring robots and mechanical beings."),
        ("Cyberpunk", "Advanced technology within complex futuristic societies."),
        ("Dystopia", "Stories set in oppressive or troubled future societies."),
        ("Aliens", "Encounters with extraterrestrial life."),
        ("Technology", "Stories influenced by technological innovation."),
        ("Future", "Stories set in imagined future environments."),
        ("Virtual Reality", "Characters exploring simulated digital worlds."),

        // Everyday Life
        ("Family", "Stories exploring family bonds and relationships."),
        ("School", "Experiences and relationships in school environments."),
        ("University", "Stories about university students and campus life."),
        ("Workplace", "Relationships and challenges in professional settings."),
        ("Coming of Age", "Characters growing into adulthood."),
        ("Healing", "Emotional recovery and personal growth."),
        ("Comedy", "Humorous events and lighthearted situations."),
        ("Music", "Stories inspired by music and musical experiences."),
        ("Cooking", "Stories involving food and culinary experiences."),
        ("Self Discovery", "Characters discovering their identity and purpose.")
    };

    // ========================================
    // 3. STATUS DATA
    // ========================================

    private static readonly (string Name, string Description)[] Statuses =
    {
        ("Ongoing", "The story is currently being written and updated."),
        ("Completed", "The story has been finished by its author."),
        ("On Hiatus", "The story is temporarily paused.")
    };

    // ========================================
    // 4. MAIN SEED METHOD
    // ========================================

    public static async Task SeedAsync(
        RaWDbContext dbContext,
        SeedOptions options)
    {
        Console.WriteLine("==============================");
        Console.WriteLine("CATEGORY SEEDING");
        Console.WriteLine("==============================");

        // Validate predefined data before inserting.

        ValidateData(
            Genres, options.GenreCount, 25, 75, "Genre");

        ValidateData(
            Tags, options.TagCount, 75, 200, "Tag");

        ValidateData(
            Statuses, options.StatusCount, 75, 200, "Status");

        // Load existing categories.

        var existingGenres = await dbContext.Genres
            .ToListAsync();

        var existingTags = await dbContext.Tags
            .ToListAsync();

        var existingStatuses = await dbContext.Status
            .ToListAsync();

        // Protect existing data.

        ValidateExisting(
            existingGenres.Select(g => g.GenreName),
            Genres,
            "Genre");

        ValidateExisting(
            existingTags.Select(t => t.TagName),
            Tags,
            "Tag");

        ValidateExisting(
            existingStatuses.Select(s => s.StatusName),
            Statuses,
            "Status");

        // Prepare new categories.

        SeedGenres(dbContext, existingGenres);

        SeedTags(dbContext, existingTags);

        SeedStatuses(dbContext, existingStatuses);

        // Save all changes together.

        await dbContext.SaveChangesAsync();

        // Verify final counts.

        var genreCount = await dbContext.Genres.CountAsync();

        var tagCount = await dbContext.Tags.CountAsync();

        var statusCount = await dbContext.Status.CountAsync();

        Console.WriteLine("==============================");
        Console.WriteLine("CATEGORY SEEDING SUMMARY");
        Console.WriteLine("==============================");

        Console.WriteLine($"Genres: {genreCount}");
        Console.WriteLine($"Tags: {tagCount}");
        Console.WriteLine($"Statuses: {statusCount}");

        if (genreCount != options.GenreCount ||
            tagCount != options.TagCount ||
            statusCount != options.StatusCount)
        {
            throw new InvalidOperationException(
                "Category counts do not match SeedOptions.");
        }

        Console.WriteLine(
            "Category seeding completed successfully.");
    }

    // ========================================
    // 5. SEED GENRES
    // ========================================

    private static void SeedGenres(
        RaWDbContext dbContext,
        List<Genre> existingGenres)
    {
        for (int i = 0; i < Genres.Length; i++)
        {
            var item = Genres[i];

            var existing = existingGenres.FirstOrDefault(g =>
                string.Equals(
                    g.GenreName,
                    item.Name,
                    StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                Console.WriteLine(
                    $"Genre already exists: {item.Name}");

                continue;
            }

            dbContext.Genres.Add(new Genre
            {
                GenreId = Guid.NewGuid(),
                GenreName = item.Name,
                GenreDescription = item.Description,
                Position = i + 1
            });

            Console.WriteLine($"Prepared genre: {item.Name}");
        }
    }

    // ========================================
    // 6. SEED TAGS
    // ========================================

    private static void SeedTags(
        RaWDbContext dbContext,
        List<Tag> existingTags)
    {
        for (int i = 0; i < Tags.Length; i++)
        {
            var item = Tags[i];

            var existing = existingTags.FirstOrDefault(t =>
                string.Equals(
                    t.TagName,
                    item.Name,
                    StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                Console.WriteLine(
                    $"Tag already exists: {item.Name}");

                continue;
            }

            dbContext.Tags.Add(new Tag
            {
                TagId = Guid.NewGuid(),
                TagName = item.Name,
                TagDescription = item.Description,
                Position = i + 1
            });

            Console.WriteLine($"Prepared tag: {item.Name}");
        }
    }

    // ========================================
    // 7. SEED STATUSES
    // ========================================

    private static void SeedStatuses(
        RaWDbContext dbContext,
        List<Status> existingStatuses)
    {
        for (int i = 0; i < Statuses.Length; i++)
        {
            var item = Statuses[i];

            var existing = existingStatuses.FirstOrDefault(s =>
                string.Equals(
                    s.StatusName,
                    item.Name,
                    StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                Console.WriteLine(
                    $"Status already exists: {item.Name}");

                continue;
            }

            dbContext.Status.Add(new Status
            {
                StatusId = Guid.NewGuid(),
                StatusName = item.Name,
                StatusDescription = item.Description,
                Position = i + 1
            });

            Console.WriteLine($"Prepared status: {item.Name}");
        }
    }

    // ========================================
    // 8. VALIDATION
    // ========================================

    private static void ValidateData(
        (string Name, string Description)[] items,
        int expectedCount,
        int maxNameLength,
        int maxDescriptionLength,
        string entityName)
    {
        if (items.Length != expectedCount)
        {
            throw new InvalidOperationException(
                $"{entityName} data count is incorrect.");
        }

        var names = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Name) ||
                item.Name.Length > maxNameLength)
            {
                throw new InvalidOperationException(
                    $"Invalid {entityName} name: {item.Name}");
            }

            if (item.Description.Length > maxDescriptionLength)
            {
                throw new InvalidOperationException(
                    $"Description too long: {item.Name}");
            }

            if (!names.Add(item.Name))
            {
                throw new InvalidOperationException(
                    $"Duplicate {entityName}: {item.Name}");
            }
        }
    }

    private static void ValidateExisting(
        IEnumerable<string> existingNames,
        (string Name, string Description)[] expectedItems,
        string entityName)
    {
        var expectedNames = expectedItems
            .Select(x => x.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var seen = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var name in existingNames)
        {
            if (!expectedNames.Contains(name))
            {
                throw new InvalidOperationException(
                    $"Unexpected {entityName}: {name}. Seeding aborted.");
            }

            if (!seen.Add(name))
            {
                throw new InvalidOperationException(
                    $"Duplicate existing {entityName}: {name}.");
            }
        }
    }
}
