
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using System.Data;

namespace RaWMVC.Seeders;

public static class ChapterLikeSeeder
{
    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        Console.WriteLine("Preparing chapter like data...");

        if (options.LikeCount < 0 ||
            options.BatchSize <= 0)
        {
            throw new InvalidOperationException(
                "Invalid chapter like seed options.");
        }

        var random = new Random(options.RandomSeed + 11);

        // Load valid users from Identity database.
        var userIds = await userManager.Users
            .AsNoTracking()
            .Select(u => u.Id)
            .ToListAsync();

        if (userIds.Count != options.UserCount)
        {
            throw new InvalidOperationException(
                "User count does not match SeedOptions.");
        }

        var validUsers = userIds.ToHashSet(
            StringComparer.OrdinalIgnoreCase);

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // Load published chapters only.
            var chapterIds = await context.Chapters
                .AsNoTracking()
                .Where(c => c.IsPublished && !c.IsDraft)
                .Select(c => c.ChapterId)
                .ToListAsync();

            var validChapters = chapterIds.ToHashSet();

            if (validChapters.Count == 0)
            {
                throw new InvalidOperationException(
                    "No published chapters found.");
            }

            // Preserve all existing likes.
            var existingLikes = await context.Like
                .AsNoTracking()
                .Select(l => new
                {
                    l.UserId,
                    l.ChapterId,
                    l.LikeCount
                })
                .ToListAsync();

            var existingPairs =
                new HashSet<(string UserId, Guid ChapterId)>();

            // Validate existing data.
            foreach (var like in existingLikes)
            {
                if (string.IsNullOrWhiteSpace(like.UserId) ||
                    !validUsers.Contains(like.UserId))
                {
                    throw new InvalidOperationException(
                        "Existing like contains an invalid user.");
                }

                if (!validChapters.Contains(like.ChapterId))
                {
                    throw new InvalidOperationException(
                        "Existing like contains an invalid chapter.");
                }

                if (like.LikeCount != 1)
                {
                    throw new InvalidOperationException(
                        "Existing LikeCount must equal 1.");
                }

                var pair = (
                    like.UserId.ToUpperInvariant(),
                    like.ChapterId);

                if (!existingPairs.Add(pair))
                {
                    throw new InvalidOperationException(
                        "Duplicate existing chapter likes found.");
                }
            }

            int existingCount = existingLikes.Count;

            int remaining = Math.Max(
                0,
                options.LikeCount - existingCount);

            Console.WriteLine(
                $"Existing likes: {existingCount:N0}");

            Console.WriteLine(
                $"Target likes: {options.LikeCount:N0}");

            Console.WriteLine(
                $"Likes to create: {remaining:N0}");

            // Idempotency: preserve data above the target.
            if (remaining == 0)
            {
                await transaction.CommitAsync();

                Console.WriteLine(
                    "Like target already reached or exceeded. Skipping.");

                return;
            }

            // Group reading history by user and chapter.
            var readPairs = await context.ChapterReadCounts
                .AsNoTracking()
                .GroupBy(r => new
                {
                    r.UserId,
                    r.ChapterId
                })
                .Select(g => new
                {
                    g.Key.UserId,
                    g.Key.ChapterId,
                    ReadCount = g.Count()
                })
                .OrderBy(r => r.ChapterId)
                .ThenBy(r => r.UserId)
                .ToListAsync();

            var canonicalUserIds = userIds.ToDictionary(
                id => id,
                id => id,
                StringComparer.OrdinalIgnoreCase);

            var candidatePairs =
                new HashSet<(string UserId, Guid ChapterId)>(
                    existingPairs);

            // Only users who have read a chapter can
            // receive a newly generated like for that chapter.
            var candidates = readPairs
                .Where(r =>
                    !string.IsNullOrWhiteSpace(r.UserId) &&
                    validUsers.Contains(r.UserId) &&
                    validChapters.Contains(r.ChapterId))
                .Where(r => candidatePairs.Add((
                    r.UserId.ToUpperInvariant(),
                    r.ChapterId)))
                .Select(r => new
                {
                    UserId = canonicalUserIds[r.UserId],
                    r.ChapterId,
                    r.ReadCount,

                    // Weighted random sampling without replacement.
                    // Repeated reads increase selection probability.
                    Priority = -Math.Log(
                        1.0 - random.NextDouble()) /
                        Math.Sqrt(r.ReadCount)
                })
                .OrderBy(r => r.Priority)
                .ThenBy(r => r.ChapterId)
                .ThenBy(r => r.UserId)
                .ToList();

            Console.WriteLine(
                $"Unique read pairs: {readPairs.Count:N0}");

            Console.WriteLine(
                $"Available like candidates: {candidates.Count:N0}");

            if (candidates.Count < remaining)
            {
                throw new InvalidOperationException(
                    $"Not enough like candidates. " +
                    $"Required: {remaining:N0}, " +
                    $"available: {candidates.Count:N0}.");
            }

            var selected = candidates
                .Take(remaining)
                .ToList();

            int processed = 0;

            // Insert likes in batches.
            foreach (var chunk in selected.Chunk(options.BatchSize))
            {
                var batch = chunk
                    .Select(candidate => new Like
                    {
                        LikeId = Guid.NewGuid(),
                        UserId = candidate.UserId,
                        ChapterId = candidate.ChapterId,
                        LikeCount = 1
                    })
                    .ToList();

                context.Like.AddRange(batch);

                await context.SaveChangesAsync();

                processed += batch.Count;

                // Reduce ChangeTracker memory usage.
                foreach (var like in batch)
                {
                    context.Entry(like).State =
                        EntityState.Detached;
                }

                Console.WriteLine(
                    $"Like progress: " +
                    $"{processed:N0}/{remaining:N0}");
            }

            // Verify final database state.
            var totalLikes = await context.Like.CountAsync();

            var expectedTotal = existingCount + remaining;

            if (totalLikes != expectedTotal)
            {
                throw new InvalidOperationException(
                    $"Expected {expectedTotal:N0} likes, " +
                    $"found {totalLikes:N0}.");
            }

            var hasDuplicates = await context.Like
                .GroupBy(l => new
                {
                    l.UserId,
                    l.ChapterId
                })
                .AnyAsync(g => g.Count() > 1);

            if (hasDuplicates)
            {
                throw new InvalidOperationException(
                    "Duplicate chapter likes detected.");
            }

            var invalidLikeCount = await context.Like
                .CountAsync(l => l.LikeCount != 1);

            if (invalidLikeCount != 0)
            {
                throw new InvalidOperationException(
                    "Invalid LikeCount detected.");
            }

            await transaction.CommitAsync();

            Console.WriteLine("==============================");
            Console.WriteLine("CHAPTER LIKE SEEDING SUMMARY");
            Console.WriteLine("==============================");

            Console.WriteLine(
                $"Published chapters: {validChapters.Count:N0}");

            Console.WriteLine(
                $"Existing likes preserved: {existingCount:N0}");

            Console.WriteLine(
                $"Available candidates: {candidates.Count:N0}");

            Console.WriteLine(
                $"New likes created: {processed:N0}");

            Console.WriteLine(
                $"Total likes: {totalLikes:N0}");

            Console.WriteLine(
                "Chapter like seeding completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            throw;
        }
    }
}
