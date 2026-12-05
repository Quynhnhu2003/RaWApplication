using Bogus;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;

namespace RaWMVC.Seeders;

public static class ChapterSeeder
{
    public static async Task SeedAsync(
        RaWDbContext context,
        SeedOptions options)
    {
        Console.WriteLine("Preparing chapter data...");

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        try
        {
            var existingChapterCount =
                await context.Chapters.CountAsync();


        // Prevent duplicate seeding and preserve
        // chapters created during normal application usage.
        if (existingChapterCount >= options.ChapterCount)
        {
            Console.WriteLine(
                $"Existing chapters: {existingChapterCount}");

            Console.WriteLine(
                $"Target chapters: {options.ChapterCount}");

            Console.WriteLine(
                "Chapter target already reached or exceeded. Skipping.");

            await transaction.CommitAsync();
            return;
        }

            // Protect existing chapter data.
            if (existingChapterCount != 0)
            {
                throw new InvalidOperationException(
                    "Unexpected existing chapters. " +
                    "Chapter seeding aborted to protect data.");
            }

            var stories = await context.Stories
                .Include(s => s.Status)
                .Include(s => s.Genre)
                .OrderBy(s => s.StoryTitle)
                .ThenBy(s => s.StoryId)
                .ToListAsync();

            if (stories.Count != options.StoryCount)
            {
                throw new InvalidOperationException(
                    "Story count does not match SeedOptions.");
            }

            var random = new Random(
                options.RandomSeed + 2);

            var faker = new Faker("en")
            {
                Random = new Randomizer(
                    options.RandomSeed + 3)
            };

            var now = DateTime.UtcNow;

            var allocation = CreateAllocation(
                stories,
                options,
                random);

            int totalPublished = 0;
            int totalDrafts = 0;
            int totalCreated = 0;
            int processed = 0;

            foreach (var story in stories)
            {
                int chapterCount =
                    allocation[story.StoryId];

                bool isCompleted = string.Equals(
                    story.Status.StatusName,
                    "Completed",
                    StringComparison.OrdinalIgnoreCase);

                bool isOngoing = string.Equals(
                    story.Status.StatusName,
                    "Ongoing",
                    StringComparison.OrdinalIgnoreCase);

                int draftCount = 0;

                if (isOngoing && chapterCount >= 3 && chapterCount <= 40)
                {
                    draftCount = random.Next(
                        0,
                        Math.Min(3, chapterCount - 1) + 1);
                }

                int publishedCount =
                    chapterCount - draftCount;

                if (story.PublishDate > now)
                {
                    throw new InvalidOperationException(
                        $"Invalid story date: {story.StoryTitle}");
                }

                var availableSeconds =
                    (now - story.PublishDate).TotalSeconds;

                // Generate a different last-update date for each story.
                var activityRatio = random.NextDouble();
                availableSeconds *= activityRatio;

                for (int position = 1;
                     position <= chapterCount;
                     position++)
                {
                    bool isDraft =
                        position > publishedCount;

                    var publishDate =
                        story.PublishDate.AddSeconds(
                            availableSeconds *
                            position / chapterCount);

                    var title =
                        ChapterContentFactory.GenerateTitle(
                            position,
                            chapterCount,
                            isCompleted,
                            random);

                    var content =
                        ChapterContentFactory.GenerateContent(
                            story.StoryTitle,
                            title,
                            position,
                            faker,
                            random);

                    var chapter = new Chapter
                    {
                        ChapterId = Guid.NewGuid(),

                        StoryId = story.StoryId,

                        ChapterTitle = title,

                        ChapterContent = content,

                        Position = position,

                        PublishDate = publishDate,

                        IsPublished = !isDraft,

                        IsDraft = isDraft,

                        ReadCount = 0
                    };

                    context.Chapters.Add(chapter);

                    totalCreated++;

                    if (isDraft)
                    {
                        totalDrafts++;
                    }
                    else
                    {
                        totalPublished++;
                    }
                }

                story.PostedChapter = publishedCount;
                story.DraftChapter = draftCount;

                processed++;

                Console.WriteLine(
                    $"[{processed}/{stories.Count}] " +
                    $"{story.StoryTitle} | " +
                    $"Published: {publishedCount} | " +
                    $"Drafts: {draftCount}");
            }

            if (totalCreated != options.ChapterCount)
            {
                throw new InvalidOperationException(
                    $"Expected {options.ChapterCount} chapters, " +
                    $"created {totalCreated}.");
            }

            await context.SaveChangesAsync();

            var totalChapters =
                await context.Chapters.CountAsync();

            if (totalChapters != options.ChapterCount)
            {
                throw new InvalidOperationException(
                    "Chapter count verification failed.");
            }

            await transaction.CommitAsync();

            Console.WriteLine("==============================");
            Console.WriteLine("CHAPTER SEEDING SUMMARY");
            Console.WriteLine("==============================");

            Console.WriteLine(
                $"Total stories: {stories.Count}");

            Console.WriteLine(
                $"Total chapters: {totalChapters}");

            Console.WriteLine(
                $"Published chapters: {totalPublished}");

            Console.WriteLine(
                $"Draft chapters: {totalDrafts}");

            Console.WriteLine(
                $"Stories without chapters: " +
                $"{allocation.Count(x => x.Value == 0)}");

            Console.WriteLine(
                "Chapter seeding completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            throw;
        }
    }

    private static Dictionary<Guid, int> CreateAllocation(
        List<Story> stories,
        SeedOptions options,
        Random random)
    {
        if (options.StoryCount != 120 ||
            options.ChapterCount != 1200)
        {
            throw new InvalidOperationException(
                "Chapter allocation requires " +
                "120 stories and 1200 chapters.");
        }

        var allocation = new Dictionary<Guid, int>();

        // Select 10 unfinished stories without chapters.
        var emptyStories = stories
            .Where(s => !string.Equals(
                s.Status.StatusName,
                "Completed",
                StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => random.Next())
            .Take(10)
            .ToList();

        if (emptyStories.Count != 10)
        {
            throw new InvalidOperationException(
                "Not enough unfinished stories.");
        }

        foreach (var story in emptyStories)
        {
            allocation[story.StoryId] = 0;
        }

        var remainingStories = stories
            .Where(s => !allocation.ContainsKey(s.StoryId))
            .OrderBy(s => random.Next())
            .ToList();

        var chapterCounts = new List<int>();

        // 50 short stories: 150 chapters.
        for (int i = 0; i < 10; i++)
        {
            chapterCounts.AddRange(
                new[] { 1, 2, 3, 4, 5 });
        }

        // 45 medium stories: 450 chapters.
        for (int i = 0; i < 9; i++)
        {
            chapterCounts.AddRange(
                new[] { 6, 8, 10, 12, 14 });
        }

        // 10 long stories: 350 chapters.
        chapterCounts.AddRange(new[]
        {
            30, 31, 32, 33, 34,
            36, 37, 38, 39, 40
        });

        // 5 very long stories: 250 chapters.
        chapterCounts.AddRange(new[]
        {
            42, 46, 50, 54, 58
        });

        if (chapterCounts.Count != remainingStories.Count ||
            chapterCounts.Sum() != options.ChapterCount)
        {
            throw new InvalidOperationException(
                "Invalid chapter allocation.");
        }

        for (int i = 0; i < remainingStories.Count; i++)
        {
            allocation[remainingStories[i].StoryId] =
                chapterCounts[i];
        }

        return allocation;
    }
}