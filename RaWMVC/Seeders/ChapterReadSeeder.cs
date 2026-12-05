
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using System.Data;

namespace RaWMVC.Seeders;

public static class ChapterReadSeeder
{
    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        Console.WriteLine(
            "Preparing chapter read data...");

        if (options.BatchSize <= 0 ||
            options.ChapterReadCount < 0 ||
            options.HistoryMonths <= 0)
        {
            throw new InvalidOperationException(
                "Invalid interaction seed options.");
        }

        var random = new Random(
            options.RandomSeed + 10);

        var now = DateTime.UtcNow;

        var historyStart = now.AddMonths(
            -options.HistoryMonths);

        // 1. Load valid users

        var users = await userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.UserName)
            .ThenBy(u => u.Id)
            .Select(u => new
            {
                u.Id,
                u.JoinedDate
            })
            .ToListAsync();

        if (users.Count != options.UserCount)
        {
            throw new InvalidOperationException(
                "User count does not match SeedOptions.");
        }

        if (users.Any(u => u.JoinedDate > now))
        {
            throw new InvalidOperationException(
                "Invalid user joined date.");
        }

        var usersById = users.ToDictionary(
            u => u.Id);

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // 2. Load published chapters

            var chapters = await context.Chapters
                .AsNoTracking()
                .Where(c =>
                    c.IsPublished &&
                    !c.IsDraft)
                .OrderBy(c => c.StoryId)
                .ThenBy(c => c.Position)
                .ThenBy(c => c.ChapterId)
                .Select(c => new
                {
                    c.ChapterId,
                    c.StoryId,
                    c.Position,
                    c.PublishDate
                })
                .ToListAsync();

            if (chapters.Count == 0)
            {
                throw new InvalidOperationException(
                    "No published chapters found.");
            }

            if (chapters.Any(c => c.PublishDate > now))
            {
                throw new InvalidOperationException(
                    "Invalid chapter publish date.");
            }

            var chaptersById = chapters.ToDictionary(
                c => c.ChapterId);

            // 3. Validate existing reads

            var existingReads = await context
                .ChapterReadCounts
                .AsNoTracking()
                .Select(r => new
                {
                    r.ChapterId,
                    r.UserId,
                    r.ReadDate
                })
                .ToListAsync();

            foreach (var read in existingReads)
            {
                if (!chaptersById.TryGetValue(
                        read.ChapterId,
                        out var chapter))
                {
                    throw new InvalidOperationException(
                        "Existing read references an invalid chapter.");
                }

                if (!usersById.TryGetValue(
                        read.UserId,
                        out var user))
                {
                    throw new InvalidOperationException(
                        "Existing read references an invalid user.");
                }

                if (read.ReadDate < chapter.PublishDate ||
                    read.ReadDate < user.JoinedDate ||
                    read.ReadDate > now)
                {
                    throw new InvalidOperationException(
                        "Existing read has an invalid date.");
                }
            }

            int existingCount = existingReads.Count;

            int remaining = Math.Max(
                0,
                options.ChapterReadCount - existingCount);

            Console.WriteLine(
                $"Existing reads: {existingCount:N0}");

            Console.WriteLine(
                $"Target reads: {options.ChapterReadCount:N0}");

            Console.WriteLine(
                $"Reads to create: {remaining:N0}");

            // 4. Create popularity groups

            var storyGroups = chapters
                .GroupBy(c => c.StoryId)
                .OrderBy(g => g.Key)
                .Select(g => new
                {
                    StoryId = g.Key,
                    Chapters = g
                        .OrderBy(c => c.Position)
                        .ThenBy(c => c.ChapterId)
                        .ToList()
                })
                .OrderBy(_ => random.Next())
                .ToList();

            var storyWeights = storyGroups
                .Select((_, index) =>
                    InteractionDataFactory
                        .GetStoryWeight(index))
                .ToList();

            var chapterWeights = storyGroups
                .ToDictionary(
                    g => g.StoryId,
                    g => g.Chapters
                        .Select(c =>
                            InteractionDataFactory
                                .GetChapterWeight(c.Position))
                        .ToList());

            // 5. Generate read records in batches

            var batch = new List<ChapterReadCount>(
                options.BatchSize);

            int created = 0;

            while (created < remaining)
            {
                var story =
                    InteractionDataFactory.PickWeighted(
                        storyGroups,
                        storyWeights,
                        random);

                var chapter =
                    InteractionDataFactory.PickWeighted(
                        story.Chapters,
                        chapterWeights[story.StoryId],
                        random);

                var user = users[
                    random.Next(users.Count)];

                var readDate =
                    InteractionDataFactory
                        .GenerateActivityDate(
                            chapter.PublishDate,
                            user.JoinedDate,
                            historyStart,
                            now,
                            random);

                batch.Add(new ChapterReadCount
                {
                    ChapterReadId = Guid.NewGuid(),
                    ChapterId = chapter.ChapterId,
                    UserId = user.Id,
                    ReadDate = readDate
                });

                created++;

                if (batch.Count >= options.BatchSize ||
                    created == remaining)
                {
                    context.ChapterReadCounts
                        .AddRange(batch);

                    await context.SaveChangesAsync();

                    foreach (var read in batch)
                    {
                        context.Entry(read).State =
                            EntityState.Detached;
                    }

                    batch.Clear();

                    Console.WriteLine(
                        $"Read progress: " +
                        $"{created:N0}/{remaining:N0}");
                }
            }

            // 6. Synchronize chapter read counters

            var actualReadCounts = await context
                .ChapterReadCounts
                .GroupBy(r => r.ChapterId)
                .Select(g => new
                {
                    ChapterId = g.Key,
                    Count = g.Count()
                })
                .ToDictionaryAsync(
                    x => x.ChapterId,
                    x => x.Count);

            var allChapters = await context.Chapters
                .ToListAsync();

            int synchronized = 0;

            foreach (var chapter in allChapters)
            {
                int actualCount =
                    actualReadCounts.TryGetValue(
                        chapter.ChapterId,
                        out var count)
                    ? count
                    : 0;

                if (chapter.ReadCount != actualCount)
                {
                    chapter.ReadCount = actualCount;
                    synchronized++;
                }
            }

            await context.SaveChangesAsync();

            // 7. Verify final result

            int totalReads = await context
                .ChapterReadCounts
                .CountAsync();

            int expectedCount = Math.Max(
                existingCount,
                options.ChapterReadCount);

            if (totalReads != expectedCount)
            {
                throw new InvalidOperationException(
                    "Chapter read count verification failed.");
            }

            if (allChapters.Sum(c => (long)c.ReadCount)
                != totalReads)
            {
                throw new InvalidOperationException(
                    "Chapter read synchronization failed.");
            }

            await transaction.CommitAsync();

            Console.WriteLine(
                "==============================");

            Console.WriteLine(
                "CHAPTER READ SEEDING SUMMARY");

            Console.WriteLine(
                "==============================");

            Console.WriteLine(
                $"Published chapters: {chapters.Count:N0}");

            Console.WriteLine(
                $"Existing reads preserved: {existingCount:N0}");

            Console.WriteLine(
                $"New reads created: {created:N0}");

            Console.WriteLine(
                $"Total reads: {totalReads:N0}");

            Console.WriteLine(
                $"Synchronized chapters: {synchronized:N0}");

            Console.WriteLine(
                "Chapter read seeding completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            throw;
        }
    }
}
