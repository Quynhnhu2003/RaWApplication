
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using System.Data;

namespace RaWMVC.Seeders;

public static class FollowSeeder
{
    private sealed class UserInfo
    {
        public Guid Id { get; init; }
        public DateTime JoinedDate { get; init; }
        public string Role { get; init; } = "";
    }

    private sealed class ActivityStats
    {
        public int Reads { get; set; }
        public int Likes { get; set; }
        public int Comments { get; set; }
    }

    private sealed class FollowCandidate
    {
        public Guid FollowerId { get; init; }
        public Guid FolloweeId { get; init; }
        public string Role { get; init; } = "";
        public double Priority { get; init; }
    }

    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        Console.WriteLine("Preparing follow data...");

        if (options.FollowCount < 0 ||
            options.BatchSize <= 0 ||
            options.HistoryMonths <= 0)
        {
            throw new InvalidOperationException(
                "Invalid follow seed options.");
        }

        var random = new Random(options.RandomSeed + 13);

        var now = DateTime.UtcNow;
        var historyStart = now.AddMonths(-options.HistoryMonths);

        // Load Identity users.

        var identityUsers = await userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.UserName)
            .ThenBy(u => u.Id)
            .ToListAsync();

        if (identityUsers.Count != options.UserCount)
        {
            throw new InvalidOperationException(
                "Unexpected user count.");
        }

        var authorIds = (await userManager
            .GetUsersInRoleAsync(RoleSeeder.AuthorRole))
            .Select(u => Guid.Parse(u.Id))
            .ToHashSet();

        var adminIds = (await userManager
            .GetUsersInRoleAsync(RoleSeeder.AdminRole))
            .Select(u => Guid.Parse(u.Id))
            .ToHashSet();

        var users = new List<UserInfo>();

        foreach (var user in identityUsers)
        {
            if (!Guid.TryParse(user.Id, out var id) ||
                user.JoinedDate > now)
            {
                throw new InvalidOperationException(
                    $"Invalid Identity user: {user.UserName}");
            }

            users.Add(new UserInfo
            {
                Id = id,
                JoinedDate = user.JoinedDate,

                Role = adminIds.Contains(id)
                    ? RoleSeeder.AdminRole
                    : authorIds.Contains(id)
                        ? RoleSeeder.AuthorRole
                        : "Reader"
            });
        }

        var userLookup = users.ToDictionary(u => u.Id);

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // Preserve and validate existing follows.

            var existingFollows = await context.Follows
                .AsNoTracking()
                .ToListAsync();

            var existingPairs =
                new HashSet<(Guid FollowerId, Guid FolloweeId)>();

            foreach (var follow in existingFollows)
            {
                if (follow.FollowerId == follow.FolloweeId ||
                    !userLookup.TryGetValue(
                        follow.FollowerId, out var follower) ||
                    !userLookup.TryGetValue(
                        follow.FolloweeId, out var followee))
                {
                    throw new InvalidOperationException(
                        "Invalid existing follow.");
                }

                if (follow.FollowedOn < follower.JoinedDate ||
                    follow.FollowedOn < followee.JoinedDate ||
                    follow.FollowedOn > now)
                {
                    throw new InvalidOperationException(
                        "Invalid existing follow date.");
                }

                if (!existingPairs.Add(
                    (follow.FollowerId, follow.FolloweeId)))
                {
                    throw new InvalidOperationException(
                        "Duplicate existing follow pair.");
                }
            }

            int remaining = Math.Max(
                0,
                options.FollowCount - existingFollows.Count);

            Console.WriteLine(
                $"Existing follows: {existingFollows.Count:N0}");

            Console.WriteLine(
                $"Target follows: {options.FollowCount:N0}");

            Console.WriteLine(
                $"Follows to create: {remaining:N0}");

            if (remaining == 0)
            {
                await transaction.CommitAsync();

                Console.WriteLine(
                    "Follow target already reached or exceeded. Skipping.");

                return;
            }

            // Load published chapter ownership.

            var chapterOwners = await (
                from chapter in context.Chapters.AsNoTracking()
                join story in context.Stories.AsNoTracking()
                    on chapter.StoryId equals story.StoryId
                where chapter.IsPublished && !chapter.IsDraft
                select new
                {
                    chapter.ChapterId,
                    AuthorId = story.UserId
                })
                .ToListAsync();

            var chapterAuthorLookup =
                new Dictionary<Guid, Guid>();

            foreach (var chapter in chapterOwners)
            {
                if (!Guid.TryParse(
                    chapter.AuthorId, out var authorId) ||
                    !userLookup.ContainsKey(authorId))
                {
                    throw new InvalidOperationException(
                        "Invalid chapter author.");
                }

                chapterAuthorLookup.Add(
                    chapter.ChapterId, authorId);
            }

            // Aggregate user-to-author interactions.

            var popularity = users.ToDictionary(
                u => u.Id,
                _ => new ActivityStats());

            var interactions =
                new Dictionary<(Guid, Guid), ActivityStats>();

            void AddActivity(
                string userId,
                Guid chapterId,
                int count,
                int activityType)
            {
                if (!Guid.TryParse(userId, out var actorId) ||
                    !userLookup.ContainsKey(actorId) ||
                    !chapterAuthorLookup.TryGetValue(
                        chapterId, out var authorId))
                {
                    return;
                }

                var authorStats = popularity[authorId];

                var pair = (actorId, authorId);

                if (!interactions.TryGetValue(
                    pair, out var pairStats))
                {
                    pairStats = new ActivityStats();
                    interactions.Add(pair, pairStats);
                }

                switch (activityType)
                {
                    case 0:
                        authorStats.Reads += count;
                        pairStats.Reads += count;
                        break;

                    case 1:
                        authorStats.Likes += count;
                        pairStats.Likes += count;
                        break;

                    case 2:
                        authorStats.Comments += count;
                        pairStats.Comments += count;
                        break;
                }
            }

            var reads = await context.ChapterReadCounts
                .AsNoTracking()
                .GroupBy(r => new { r.UserId, r.ChapterId })
                .Select(g => new
                {
                    g.Key.UserId,
                    g.Key.ChapterId,
                    Count = g.Count()
                })
                .ToListAsync();

            foreach (var read in reads)
            {
                AddActivity(
                    read.UserId,
                    read.ChapterId,
                    read.Count,
                    0);
            }

            var likes = await context.Like
                .AsNoTracking()
                .GroupBy(l => new { l.UserId, l.ChapterId })
                .Select(g => new
                {
                    g.Key.UserId,
                    g.Key.ChapterId,
                    Count = g.Count()
                })
                .ToListAsync();

            foreach (var like in likes)
            {
                AddActivity(
                    like.UserId,
                    like.ChapterId,
                    like.Count,
                    1);
            }

            var comments = await context.Comments
                .AsNoTracking()
                .GroupBy(c => new { c.UserId, c.ChapterId })
                .Select(g => new
                {
                    g.Key.UserId,
                    g.Key.ChapterId,
                    Count = g.Count()
                })
                .ToListAsync();

            foreach (var comment in comments)
            {
                AddActivity(
                    comment.UserId,
                    comment.ChapterId,
                    comment.Count,
                    2);
            }

            // Normalize popularity metrics.

            double maxReads = Math.Max(
                1, popularity.Values.Max(s => s.Reads));

            double maxLikes = Math.Max(
                1, popularity.Values.Max(s => s.Likes));

            double maxComments = Math.Max(
                1, popularity.Values.Max(s => s.Comments));

            var popularityScores = popularity.ToDictionary(
                item => item.Key,
                item =>
                    0.30 * item.Value.Reads / maxReads +
                    0.40 * item.Value.Likes / maxLikes +
                    0.30 * item.Value.Comments / maxComments);

            // Generate unique candidate pairs.

            var candidates = new List<FollowCandidate>();

            foreach (var follower in users)
            {
                foreach (var followee in users)
                {
                    if (follower.Id == followee.Id ||
                        existingPairs.Contains(
                            (follower.Id, followee.Id)))
                    {
                        continue;
                    }

                    double popularityWeight =
                        1.0 + 8.0 *
                        popularityScores[followee.Id];

                    double interactionWeight = 1.0;

                    if (interactions.TryGetValue(
                        (follower.Id, followee.Id),
                        out var stats))
                    {
                        interactionWeight += Math.Log(
                            1.0 +
                            stats.Reads +
                            3.0 * stats.Likes +
                            5.0 * stats.Comments);
                    }

                    double weight =
                        popularityWeight * interactionWeight;

                    double priority =
                        -Math.Log(1.0 - random.NextDouble())
                        / weight;

                    candidates.Add(new FollowCandidate
                    {
                        FollowerId = follower.Id,
                        FolloweeId = followee.Id,
                        Role = followee.Role,
                        Priority = priority
                    });
                }
            }

            if (candidates.Count < remaining)
            {
                throw new InvalidOperationException(
                    "Insufficient follow candidates.");
            }

            Console.WriteLine(
                $"Available candidates: {candidates.Count:N0}");

            // Target distribution:
            // Authors 75%, Readers 20%, Admins 5%.

            int authorTarget =
                (int)(options.FollowCount * 0.75);

            int readerTarget =
                (int)(options.FollowCount * 0.20);

            int adminTarget =
                options.FollowCount -
                authorTarget -
                readerTarget;

            var targets = new Dictionary<string, int>
            {
                [RoleSeeder.AuthorRole] = authorTarget,
                ["Reader"] = readerTarget,
                [RoleSeeder.AdminRole] = adminTarget
            };

            var orderedCandidates = candidates
                .OrderBy(c => c.Priority)
                .ThenBy(c => c.FollowerId)
                .ThenBy(c => c.FolloweeId)
                .ToList();

            var selected = new List<FollowCandidate>();

            var selectedPairs =
                new HashSet<(Guid, Guid)>();

            foreach (var target in targets)
            {
                int existingCount = existingFollows.Count(
                    f => userLookup[f.FolloweeId].Role ==
                         target.Key);

                int needed = Math.Min(
                    remaining - selected.Count,
                    Math.Max(0, target.Value - existingCount));

                var roleCandidates = orderedCandidates
                    .Where(c => c.Role == target.Key)
                    .Take(needed);

                foreach (var candidate in roleCandidates)
                {
                    selected.Add(candidate);

                    selectedPairs.Add(
                        (candidate.FollowerId,
                         candidate.FolloweeId));
                }
            }

            // Fill any remaining capacity.

            foreach (var candidate in orderedCandidates)
            {
                if (selected.Count >= remaining)
                    break;

                if (selectedPairs.Add(
                    (candidate.FollowerId,
                     candidate.FolloweeId)))
                {
                    selected.Add(candidate);
                }
            }

            if (selected.Count != remaining)
            {
                throw new InvalidOperationException(
                    "Unable to select expected follow count.");
            }

            // Insert follows in batches.

            int created = 0;

            foreach (var batch in selected.Chunk(
                options.BatchSize))
            {
                var entities = new List<Follow>();

                foreach (var candidate in batch)
                {
                    var follower =
                        userLookup[candidate.FollowerId];

                    var followee =
                        userLookup[candidate.FolloweeId];

                    var followedOn =
                        InteractionDataFactory.GenerateActivityDate(
                            follower.JoinedDate,
                            followee.JoinedDate,
                            historyStart,
                            now,
                            random);

                    entities.Add(new Follow
                    {
                        Id = Guid.NewGuid(),

                        FollowerId = candidate.FollowerId,

                        FolloweeId = candidate.FolloweeId,

                        FollowedOn = followedOn
                    });
                }

                context.Follows.AddRange(entities);

                await context.SaveChangesAsync();

                foreach (var entity in entities)
                {
                    context.Entry(entity).State =
                        EntityState.Detached;
                }

                created += entities.Count;

                Console.WriteLine(
                    $"Follow progress: {created:N0}/{remaining:N0}");
            }

            // Final validation.

            var finalFollows = await context.Follows
                .AsNoTracking()
                .ToListAsync();

            if (finalFollows.Count !=
                existingFollows.Count + remaining)
            {
                throw new InvalidOperationException(
                    "Unexpected final follow count.");
            }

            var finalPairs =
                new HashSet<(Guid, Guid)>();

            foreach (var follow in finalFollows)
            {
                if (follow.FollowerId == follow.FolloweeId ||
                    !userLookup.TryGetValue(
                        follow.FollowerId, out var follower) ||
                    !userLookup.TryGetValue(
                        follow.FolloweeId, out var followee) ||
                    follow.FollowedOn < follower.JoinedDate ||
                    follow.FollowedOn < followee.JoinedDate ||
                    follow.FollowedOn > now ||
                    !finalPairs.Add(
                        (follow.FollowerId, follow.FolloweeId)))
                {
                    throw new InvalidOperationException(
                        "Follow validation failed.");
                }
            }

            await transaction.CommitAsync();

            Console.WriteLine("==============================");
            Console.WriteLine("FOLLOW SEEDING SUMMARY");
            Console.WriteLine("==============================");

            Console.WriteLine(
                $"Total users: {users.Count:N0}");

            Console.WriteLine(
                $"Existing follows preserved: {existingFollows.Count:N0}");

            Console.WriteLine(
                $"Available candidates: {candidates.Count:N0}");

            Console.WriteLine(
                $"New follows created: {created:N0}");

            Console.WriteLine(
                $"Total follows: {finalFollows.Count:N0}");

            foreach (var group in finalFollows.GroupBy(
                f => userLookup[f.FolloweeId].Role))
            {
                Console.WriteLine(
                    $"Following {group.Key}: {group.Count():N0}");
            }

            Console.WriteLine(
                "Follow seeding completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            throw;
        }
    }
}
