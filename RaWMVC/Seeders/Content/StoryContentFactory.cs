
namespace RaWMVC.Seeders.Content;

public static class StoryContentFactory
{
    private static readonly string[] Prefixes =
    {
        "The Lost",
        "The Forgotten",
        "The Hidden",
        "The Silent",
        "The Last",
        "The Secret",
        "Beyond the",
        "Beneath the",
        "Echoes of the",
        "Shadows of the",
        "Memories of the",
        "Return to the"
    };

    private static readonly Dictionary<string, string[]> Subjects =
        new(StringComparer.OrdinalIgnoreCase)
    {
        ["Fantasy"] = new[]
        {
            "Kingdom", "Dragon", "Moon", "Crown",
            "Forest", "Spell", "Prophecy", "Tower"
        },

        ["Romance"] = new[]
        {
            "Promise", "Letter", "Heart", "Summer",
            "Meeting", "Goodbye", "Rose", "Memory"
        },

        ["Adventure"] = new[]
        {
            "Island", "Ocean", "Expedition", "Compass",
            "Mountain", "Journey", "Treasure", "Horizon"
        },

        ["Mystery"] = new[]
        {
            "Witness", "Photograph", "Clue", "Diary",
            "Detective", "Evidence", "Case", "Message"
        },

        ["Slice of Life"] = new[]
        {
            "Morning", "Cafe", "Garden", "Bookshop",
            "Sunday", "Neighborhood", "Kitchen", "Home"
        },

        ["Science Fiction"] = new[]
        {
            "Planet", "Signal", "Timeline", "Satellite",
            "Machine", "Algorithm", "Station", "Galaxy"
        },

        ["Action"] = new[]
        {
            "Guardian", "Warrior", "Alliance", "Mission",
            "Fortress", "Battle", "Champion", "Resistance"
        },

        ["Drama"] = new[]
        {
            "Family", "Decision", "Dream", "Truth",
            "Friendship", "Chance", "Farewell", "Reunion"
        },

        ["Thriller"] = new[]
        {
            "Warning", "Stranger", "Conspiracy", "Escape",
            "Deadline", "Identity", "Footsteps", "Pursuit"
        },

        ["Historical"] = new[]
        {
            "Empire", "Dynasty", "Palace", "Emperor",
            "Manuscript", "City", "Rebellion", "Legacy"
        },

        ["Horror"] = new[]
        {
            "House", "Whisper", "Mirror", "Nightmare",
            "Room", "Ghost", "Doll", "Basement"
        },

        ["Comedy"] = new[]
        {
            "Roommate", "Wedding", "Holiday", "Mistake",
            "Office", "Neighbor", "Invitation", "Interview"
        },

        ["Supernatural"] = new[]
        {
            "Spirit", "Soul", "Portal", "Dream",
            "World", "Vision", "Curse", "Afterlife"
        },

        ["School Life"] = new[]
        {
            "Classroom", "Festival", "Club", "Semester",
            "Student", "Notebook", "Graduation", "School"
        },

        ["Psychological"] = new[]
        {
            "Mind", "Reflection", "Thought", "Memory",
            "Perception", "Identity", "Emotion", "Reality"
        }
    };

    private static readonly Dictionary<string, string[]> GenreTags =
        new(StringComparer.OrdinalIgnoreCase)
    {
        ["Fantasy"] = new[]
        {
            "Magic", "Dragons", "Kingdom",
            "Royalty", "Mythology", "Prophecy"
        },

        ["Romance"] = new[]
        {
            "First Love", "Slow Burn", "Soulmates",
            "Second Chance", "Secret Love"
        },

        ["Adventure"] = new[]
        {
            "Journey", "Exploration", "Survival",
            "Treasure", "Quest"
        },

        ["Mystery"] = new[]
        {
            "Detective", "Crime", "Secrets",
            "Investigation", "Suspense"
        },

        ["Slice of Life"] = new[]
        {
            "Family", "Healing", "Music",
            "Cooking", "Self Discovery"
        },

        ["Science Fiction"] = new[]
        {
            "Artificial Intelligence", "Time Travel",
            "Space", "Robots", "Technology", "Future"
        },

        ["Action"] = new[]
        {
            "Warriors", "Martial Arts",
            "Revenge", "Heroism"
        },

        ["Drama"] = new[]
        {
            "Family", "Friendship", "Heartbreak",
            "Betrayal", "Second Chance"
        },

        ["Thriller"] = new[]
        {
            "Crime", "Suspense",
            "Conspiracy", "Investigation"
        },

        ["Historical"] = new[]
        {
            "Kingdom", "Royalty",
            "Warriors", "Mythology"
        },

        ["Horror"] = new[]
        {
            "Ghosts", "Paranormal",
            "Suspense", "Secrets"
        },

        ["Comedy"] = new[]
        {
            "Comedy", "Friendship",
            "Fake Dating", "Workplace"
        },

        ["Supernatural"] = new[]
        {
            "Reincarnation", "Ghosts",
            "Paranormal", "Witchcraft"
        },

        ["School Life"] = new[]
        {
            "School", "University",
            "First Love", "Coming of Age"
        },

        ["Psychological"] = new[]
        {
            "Secrets", "Betrayal",
            "Self Discovery", "Healing"
        }
    };

    private static readonly string[] CharacterNames =
    {
        "Emma", "Oliver", "Sophia", "Noah",
        "Amelia", "Ethan", "Charlotte", "Lucas",
        "Isabella", "Henry", "Clara", "James",
        "Lily", "Daniel", "Grace", "Leo"
    };

    public static List<StorySeedModel> Generate(
        SeedOptions options,
        IReadOnlyList<string> authorUsernames,
        IReadOnlyDictionary<string, int> existingGenreCounts,
        IReadOnlyDictionary<string, int> existingStatusCounts,
        IEnumerable<string> existingTitles)
    {
        if (authorUsernames.Count == 0)
        {
            throw new InvalidOperationException(
                "No authors available.");
        }

        var random = new Random(options.RandomSeed);

        var stories = FeaturedStories.GetStories();

        var usedTitles = new HashSet<string>(
            existingTitles,
            StringComparer.OrdinalIgnoreCase);

        foreach (var story in stories)
        {
            if (!usedTitles.Add(story.Title))
            {
                throw new InvalidOperationException(
                    $"Duplicate featured title: {story.Title}");
            }
        }

        var genreTargets = new Dictionary<string, int>
        {
            ["Fantasy"] = 18,
            ["Romance"] = 16,
            ["Adventure"] = 12,
            ["Mystery"] = 10,
            ["Slice of Life"] = 9,
            ["Science Fiction"] = 8,
            ["Action"] = 8,
            ["Drama"] = 7,
            ["Thriller"] = 6,
            ["Historical"] = 5,
            ["Horror"] = 5,
            ["Comedy"] = 5,
            ["Supernatural"] = 4,
            ["School Life"] = 4,
            ["Psychological"] = 3
        };

        var statusTargets = new Dictionary<string, int>
        {
            ["Ongoing"] = 75,
            ["Completed"] = 35,
            ["On Hiatus"] = 10
        };

        var statusPool = new List<string>();

        foreach (var target in statusTargets)
        {
            var existing = existingStatusCounts.TryGetValue(
                target.Key, out var count) ? count : 0;

            var featured = stories.Count(
                s => s.StatusName == target.Key);

            var remaining = target.Value - existing - featured;

            if (remaining < 0)
            {
                throw new InvalidOperationException(
                    $"Status target exceeded: {target.Key}");
            }

            for (int i = 0; i < remaining; i++)
            {
                statusPool.Add(target.Key);
            }
        }

        statusPool = statusPool
            .OrderBy(_ => random.Next())
            .ToList();

        int statusIndex = 0;

        foreach (var target in genreTargets)
        {
            var genre = target.Key;

            var existing = existingGenreCounts.TryGetValue(
                genre, out var count) ? count : 0;

            var featured = stories.Count(
                s => s.GenreName == genre);

            var remaining = target.Value - existing - featured;

            if (remaining < 0)
            {
                throw new InvalidOperationException(
                    $"Genre target exceeded: {genre}");
            }

            var availableTitles =
                (from prefix in Prefixes
                 from subject in Subjects[genre]
                 select $"{prefix} {subject}")
                .Where(title => !usedTitles.Contains(title))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(_ => random.Next())
                .ToList();

            for (int i = 0; i < remaining; i++)
            {
                var title = availableTitles.FirstOrDefault(
                    t => !usedTitles.Contains(t));

                if (title == null)
                {
                    throw new InvalidOperationException(
                        $"Not enough titles for {genre}");
                }

                usedTitles.Add(title);

                var author = authorUsernames[
                    random.Next(authorUsernames.Count)];

                var tags = GenreTags[genre];

                var tag = tags[random.Next(tags.Length)];

                stories.Add(new StorySeedModel
                {
                    Title = title,
                    Description = CreateDescription(
                        genre, title, random),

                    GenreName = genre,
                    TagName = tag,
                    StatusName = statusPool[statusIndex++],
                    AuthorUsername = author,
                    IsFeatured = false,

                    // Chapter allocation will be handled
                    // by ChapterSeeder.
                    ChapterCount = 0
                });
            }
        }

        if (statusIndex != statusPool.Count)
        {
            throw new InvalidOperationException(
                "Status allocation does not match story count.");
        }

        if (stories.Count + existingTitles.Count()
            != options.StoryCount)
        {
            throw new InvalidOperationException(
                "Story count does not match the target.");
        }

        return stories;
    }

    private static string CreateDescription(
        string genre,
        string title,
        Random random)
    {
        var name = CharacterNames[
            random.Next(CharacterNames.Length)];

        return genre switch
        {
            "Fantasy" =>
                $"{name} discovers a forgotten power that changes " +
                "everything. An unexpected journey reveals ancient " +
                "secrets and a world filled with magic.",

            "Romance" =>
                $"An unexpected meeting changes {name}'s ordinary life. " +
                "As two strangers grow closer, they must overcome " +
                "their fears and learn to trust each other.",

            "Adventure" =>
                $"{name} leaves familiar surroundings behind to explore " +
                "an unknown destination. Every discovery brings new " +
                "challenges, friendships and unforgettable experiences.",

            "Mystery" =>
                $"A mysterious discovery leads {name} into an investigation " +
                "filled with unanswered questions. Every clue reveals " +
                "another layer of a carefully hidden secret.",

            "Slice of Life" =>
                $"{name} begins a new chapter in life, discovering " +
                "unexpected happiness through ordinary moments, " +
                "meaningful conversations and small acts of kindness.",

            "Science Fiction" =>
                $"In a world shaped by advanced technology, {name} " +
                "makes a discovery that challenges humanity's understanding " +
                "of the future and its place in the universe.",

            "Action" =>
                $"{name} faces an unexpected challenge that demands " +
                "courage and determination. New alliances and difficult " +
                "decisions will shape the outcome of the journey.",

            "Drama" =>
                $"An unexpected event forces {name} to reconsider " +
                "important relationships and life decisions. The journey " +
                "reveals the meaning of forgiveness and personal growth.",

            "Thriller" =>
                $"{name} becomes involved in a dangerous mystery where " +
                "nothing is quite what it seems. Each discovery brings " +
                "new questions and increasingly difficult choices.",

            "Historical" =>
                $"During a period of great change, {name} must navigate " +
                "tradition, ambition and loyalty while searching for " +
                "a place in an uncertain world.",

            "Horror" =>
                $"{name} encounters a series of unexplained events " +
                "that disturb an otherwise ordinary life. The truth " +
                "behind these occurrences is more unsettling than expected.",

            "Comedy" =>
                $"A series of misunderstandings turns {name}'s simple " +
                "plans into an unexpected adventure filled with awkward " +
                "situations, laughter and unlikely friendships.",

            "Supernatural" =>
                $"{name} discovers a hidden connection to a world " +
                "beyond ordinary reality. Strange encounters reveal " +
                "secrets that challenge everything once believed.",

            "School Life" =>
                $"A new school year brings unexpected friendships " +
                $"and challenges for {name}. Between classes, dreams " +
                "and personal discoveries, everyday life becomes memorable.",

            "Psychological" =>
                $"{name} begins questioning familiar memories and " +
                "personal beliefs. A journey of self-discovery reveals " +
                "the complicated relationship between perception and reality.",

            _ =>
                $"{title} follows {name} through a journey of discovery, " +
                "unexpected encounters and meaningful personal growth."
        };
    }
}
