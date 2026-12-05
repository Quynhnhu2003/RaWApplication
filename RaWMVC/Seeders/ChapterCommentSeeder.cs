
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;
using System.Data;

namespace RaWMVC.Seeders;

public static class ChapterCommentSeeder
{
    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        Console.WriteLine(
            "Preparing chapter comment data...");

        if (options.CommentCount < 0 ||
            options.BatchSize <= 0 ||
            options.HistoryMonths <= 0)
        {
            throw new InvalidOperationException(
                "Invalid comment seed options.");
        }

        var random = new Random(options.RandomSeed + 12);

        var now = DateTime.UtcNow;
        var historyStart =
            now.AddMonths(-options.HistoryMonths);

        // Load valid users.
        var users = await userManager.Users
            .AsNoTracking()
            .Select(u => new
            {
                u.Id,
                u.UserName,
                u.JoinedDate
            })
            .ToListAsync();

        if (users.Count != options.UserCount ||
            users.Any(u =>
                string.IsNullOrWhiteSpace(u.UserName) ||
                u.JoinedDate > now))
        {
            throw new InvalidOperationException(
                "Invalid user data.");
        }

        var usersById = users.ToDictionary(
            u => u.Id,
            StringComparer.OrdinalIgnoreCase);

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // Load published chapters and genres.
            var chapters = await context.Chapters
                .AsNoTracking()
                .Where(c => c.IsPublished && !c.IsDraft)
                .Select(c => new
                {
                    c.ChapterId,
                    c.PublishDate,
                    Genre = c.Story.Genre.GenreName
                })
                .ToListAsync();

            if (chapters.Count == 0 ||
                chapters.Any(c => c.PublishDate > now))
            {
                throw new InvalidOperationException(
                    "Invalid published chapter data.");
            }

            var chaptersById = chapters.ToDictionary(
                c => c.ChapterId);

            // Preserve existing comments.
            var existingComments = await context.Comments
                .AsNoTracking()
                .Select(c => new
                {
                    c.UserId,
                    c.Username,
                    c.ChapterId,
                    c.CommentContent,
                    c.CreateAt
                })
                .ToListAsync();

            var existingPairs =
                new HashSet<(string UserId, Guid ChapterId)>();

            foreach (var comment in existingComments)
            {
                if (string.IsNullOrWhiteSpace(comment.UserId) ||
                    !usersById.TryGetValue(
                        comment.UserId, out var user))
                {
                    throw new InvalidOperationException(
                        "Existing comment has an invalid user.");
                }

                if (!chaptersById.TryGetValue(
                    comment.ChapterId, out var chapter))
                {
                    throw new InvalidOperationException(
                        "Existing comment has an invalid chapter.");
                }

                if (comment.Username != user.UserName ||
                    string.IsNullOrWhiteSpace(
                        comment.CommentContent) ||
                    comment.CommentContent.Length >
                        CommentContentFactory.MaxLength ||
                    comment.CreateAt < user.JoinedDate ||
                    comment.CreateAt < chapter.PublishDate ||
                    comment.CreateAt > now)
                {
                    throw new InvalidOperationException(
                        "Invalid existing comment data.");
                }

                existingPairs.Add((
                    user.Id.ToUpperInvariant(),
                    comment.ChapterId));
            }

            int existingCount = existingComments.Count;

            int remaining = Math.Max(
                0,
                options.CommentCount - existingCount);

            Console.WriteLine(
                $"Existing comments: {existingCount:N0}");

            Console.WriteLine(
                $"Target comments: {options.CommentCount:N0}");

            Console.WriteLine(
                $"Comments to create: {remaining:N0}");

            if (remaining == 0)
            {
                await transaction.CommitAsync();

                Console.WriteLine(
                    "Comment target already reached or exceeded. Skipping.");

                return;
            }

            // Load valid reading history.
            var reads = await context.ChapterReadCounts
                .AsNoTracking()
                .Select(r => new
                {
                    r.UserId,
                    r.ChapterId,
                    r.ReadDate
                })
                .ToListAsync();

            var validReads = reads
                .Where(r =>
                    !string.IsNullOrWhiteSpace(r.UserId) &&
                    usersById.TryGetValue(
                        r.UserId, out var user) &&
                    chaptersById.TryGetValue(
                        r.ChapterId, out var chapter) &&
                    r.ReadDate >= user.JoinedDate &&
                    r.ReadDate >= chapter.PublishDate &&
                    r.ReadDate <= now)
                .ToList();

            // Group reading activity by user and chapter.
            var readPairs = validReads
                .GroupBy(r => (
                    UserId: r.UserId.ToUpperInvariant(),
                    r.ChapterId))
                .Select(g => new
                {
                    g.Key.UserId,
                    g.Key.ChapterId,
                    ReadCount = g.Count(),
                    FirstReadDate = g.Min(r => r.ReadDate)
                })
                .OrderBy(r => r.ChapterId)
                .ThenBy(r => r.UserId)
                .ToList();

            // Load existing likes.
            var likes = await context.Like
                .AsNoTracking()
                .Select(l => new
                {
                    l.UserId,
                    l.ChapterId
                })
                .ToListAsync();

            var likedPairs = likes
                .Where(l =>
                    !string.IsNullOrWhiteSpace(l.UserId))
                .Select(l => (
                    l.UserId.ToUpperInvariant(),
                    l.ChapterId))
                .ToHashSet();

            // Weighted sampling without replacement.
            var candidates = readPairs
                .Where(r => !existingPairs.Contains((
                    r.UserId,
                    r.ChapterId)))
                .Select(r =>
                {
                    bool hasLike = likedPairs.Contains((
                        r.UserId,
                        r.ChapterId));

                    double weight =
                        Math.Sqrt(r.ReadCount) *
                        (hasLike ? 2.0 : 1.0);

                    double priority =
                        -Math.Log(
                            1.0 - random.NextDouble()) /
                        weight;

                    return new
                    {
                        r.UserId,
                        r.ChapterId,
                        r.FirstReadDate,
                        HasLike = hasLike,
                        Priority = priority
                    };
                })
                .OrderBy(r => r.Priority)
                .ThenBy(r => r.ChapterId)
                .ThenBy(r => r.UserId)
                .ToList();

            Console.WriteLine(
                $"Valid reading records: {validReads.Count:N0}");

            Console.WriteLine(
                $"Available comment candidates: {candidates.Count:N0}");

            if (candidates.Count < remaining)
            {
                throw new InvalidOperationException(
                    $"Not enough comment candidates. " +
                    $"Required: {remaining:N0}, " +
                    $"available: {candidates.Count:N0}.");
            }

            var selected = candidates
                .Take(remaining)
                .ToList();

            int processed = 0;
            int commentsFromLikedPairs = 0;

            foreach (var chunk in selected.Chunk(
                options.BatchSize))
            {
                var batch = new List<Comment>();

                foreach (var candidate in chunk)
                {
                    var user = usersById[candidate.UserId];

                    var chapter =
                        chaptersById[candidate.ChapterId];

                    // A comment cannot predate the first read.
                    var earliest = new[]
                    {
                        candidate.FirstReadDate,
                        chapter.PublishDate,
                        user.JoinedDate,
                        historyStart
                    }.Max();

                    var createAt =
                        InteractionDataFactory.GenerateActivityDate(
                            earliest,
                            user.JoinedDate,
                            historyStart,
                            now,
                            random);

                    var content =
                        CommentContentFactory.Generate(
                            chapter.Genre,
                            random);

                    batch.Add(new Comment
                    {
                        CommentId = Guid.NewGuid(),
                        UserId = user.Id,
                        Username = user.UserName!,
                        ChapterId = chapter.ChapterId,
                        CommentContent = content,
                        CreateAt = createAt
                    });

                    if (candidate.HasLike)
                    {
                        commentsFromLikedPairs++;
                    }
                }

                context.Comments.AddRange(batch);

                await context.SaveChangesAsync();

                processed += batch.Count;

                foreach (var comment in batch)
                {
                    context.Entry(comment).State =
                        EntityState.Detached;
                }

                Console.WriteLine(
                    $"Comment progress: " +
                    $"{processed:N0}/{remaining:N0}");
            }

            // Verify final database count.
            var totalComments =
                await context.Comments.CountAsync();

            if (totalComments != existingCount + remaining)
            {
                throw new InvalidOperationException(
                    "Unexpected final comment count.");
            }

            var invalidContent =
                await context.Comments.CountAsync(c =>
                    c.CommentContent == null ||
                    c.CommentContent.Trim() == "" ||
                    c.CommentContent.Length >
                        CommentContentFactory.MaxLength);

            if (invalidContent != 0)
            {
                throw new InvalidOperationException(
                    "Invalid comment content detected.");
            }

            await transaction.CommitAsync();

            Console.WriteLine("==============================");
            Console.WriteLine("CHAPTER COMMENT SEEDING SUMMARY");
            Console.WriteLine("==============================");

            Console.WriteLine(
                $"Published chapters: {chapters.Count:N0}");

            Console.WriteLine(
                $"Existing comments preserved: {existingCount:N0}");

            Console.WriteLine(
                $"Available candidates: {candidates.Count:N0}");

            Console.WriteLine(
                $"Comments from liked pairs: {commentsFromLikedPairs:N0}");

            Console.WriteLine(
                $"New comments created: {processed:N0}");

            Console.WriteLine(
                $"Total comments: {totalComments:N0}");

            Console.WriteLine(
                "Chapter comment seeding completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            throw;
        }
    }
}
