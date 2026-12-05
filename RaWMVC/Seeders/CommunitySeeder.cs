
using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;
using static RaWMVC.Seeders.Content.CommunityContentFactory;

namespace RaWMVC.Seeders;

public static class CommunitySeeder
{
    private static readonly Guid ExcludedStoryId =
        Guid.Parse("E16D5EA6-FE0C-4457-8992-7B956D1EA7B0");

    private const string DefaultAvatar =
        "/assets/img/default_avatar.jpg";

    private sealed record StoryInfo(
        Guid StoryId,
        string Title,
        string UserId,
        DateTime PublishDate);

    private sealed record PostInfo(
        Guid PostId,
        string UserId,
        DateTime CreatedAt,
        PostCategory Category,
        double Popularity);

    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        Console.WriteLine();
        Console.WriteLine("Starting community seeding...");

        // ========================================
        // 1. Validate options
        // ========================================

        if (options.PostCount < 0 ||
            options.ReplyCount < 0 ||
            options.HistoryMonths <= 0 ||
            options.BatchSize <= 0)
        {
            throw new InvalidOperationException(
                "Invalid community seed options.");
        }

        var random = new Random(
            options.RandomSeed + 16);

        var now = DateTime.Now;
        var historyStart =
            now.AddMonths(-options.HistoryMonths);

        // ========================================
        // 2. Load users
        // ========================================

        var users = await userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.UserName)
            .ThenBy(u => u.Id)
            .ToListAsync();

        if (users.Count != options.UserCount)
        {
            throw new InvalidOperationException(
                $"Expected {options.UserCount} users, " +
                $"but found {users.Count}.");
        }

        if (users.Count < 2 ||
            users.Any(u =>
                string.IsNullOrWhiteSpace(u.Id) ||
                string.IsNullOrWhiteSpace(u.UserName)))
        {
            throw new InvalidOperationException(
                "Invalid community user pool.");
        }

        var usersById = users.ToDictionary(
            u => u.Id,
            StringComparer.OrdinalIgnoreCase);

        var eligibleUsers = users
            .Where(u => u.JoinedDate <= now)
            .ToList();

        if (eligibleUsers.Count < 2)
        {
            throw new InvalidOperationException(
                "Insufficient eligible community users.");
        }

        // ========================================
        // 3. Begin transaction
        // ========================================

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // ========================================
            // 4. Load and validate existing data
            // ========================================

            var existingPosts = await context.Posts
                .AsNoTracking()
                .OrderBy(p => p.PostId)
                .ToListAsync();

            var existingReplies = await context.Replies
                .AsNoTracking()
                .OrderBy(r => r.ReplyId)
                .ToListAsync();

            var existingPostIds = existingPosts
                .Select(p => p.PostId)
                .ToHashSet();

            var existingReplyIds = existingReplies
                .Select(r => r.ReplyId)
                .ToHashSet();

            var existingPostsById = existingPosts
                .ToDictionary(p => p.PostId);

            foreach (var post in existingPosts)
            {
                if (string.IsNullOrWhiteSpace(post.UserId) ||
                    !usersById.ContainsKey(post.UserId))
                {
                    throw new InvalidOperationException(
                        $"Invalid post owner: {post.PostId}");
                }

                if (string.IsNullOrWhiteSpace(post.PostContent) ||
                    post.PostContent.Length > 1000)
                {
                    throw new InvalidOperationException(
                        $"Invalid post content: {post.PostId}");
                }
            }

            foreach (var reply in existingReplies)
            {
                if (string.IsNullOrWhiteSpace(reply.UserId) ||
                    !usersById.ContainsKey(reply.UserId))
                {
                    throw new InvalidOperationException(
                        $"Invalid reply owner: {reply.ReplyId}");
                }

                if (!existingPostsById.TryGetValue(
                        reply.PostId,
                        out var parentPost))
                {
                    throw new InvalidOperationException(
                        $"Invalid reply post: {reply.ReplyId}");
                }

                if (string.IsNullOrWhiteSpace(reply.ReplyContent) ||
                    reply.ReplyContent.Length > 300)
                {
                    throw new InvalidOperationException(
                        $"Invalid reply content: {reply.ReplyId}");
                }

                if (reply.CreateAt < parentPost.CreateOn)
                {
                    throw new InvalidOperationException(
                        $"Invalid reply chronology: {reply.ReplyId}");
                }
            }

            int remainingPosts = Math.Max(
                0,
                options.PostCount - existingPosts.Count);

            int remainingReplies = Math.Max(
                0,
                options.ReplyCount - existingReplies.Count);

            Console.WriteLine(
                $"Existing posts: {existingPosts.Count}");

            Console.WriteLine(
                $"Existing replies: {existingReplies.Count}");

            Console.WriteLine(
                $"Posts to generate: {remainingPosts}");

            Console.WriteLine(
                $"Replies to generate: {remainingReplies}");

            if (remainingPosts == 0 &&
                remainingReplies == 0)
            {
                await transaction.CommitAsync();

                Console.WriteLine(
                    "Community targets already reached. " +
                    "Skipping seeding.");

                return;
            }

            // ========================================
            // 5. Load eligible published stories
            // ========================================

            var stories = await context.Stories
                .AsNoTracking()
                .Where(s =>
                    s.StoryId != ExcludedStoryId &&
                    s.Chapters.Any(c =>
                        c.IsPublished && !c.IsDraft))
                .OrderBy(s => s.StoryId)
                .Select(s => new StoryInfo(
                    s.StoryId,
                    s.StoryTitle,
                    s.UserId,
                    s.PublishDate))
                .ToListAsync();

            stories = stories
                .Where(s =>
                    !string.IsNullOrWhiteSpace(s.UserId) &&
                    usersById.ContainsKey(s.UserId) &&
                    s.PublishDate <= now)
                .ToList();

            var storiesByOwner = stories
                .GroupBy(
                    s => s.UserId,
                    StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.ToList(),
                    StringComparer.OrdinalIgnoreCase);

            var authorUsers = eligibleUsers
                .Where(u => storiesByOwner.ContainsKey(u.Id))
                .ToList();

            // ========================================
            // 6. Generate user activity weights
            // ========================================

            var userWeights = eligibleUsers.ToDictionary(
                u => u.Id,
                u => Math.Pow(
                    0.5 + random.NextDouble() * 2.5,
                    2),
                StringComparer.OrdinalIgnoreCase);

            foreach (var user in eligibleUsers)
            {
                if (storiesByOwner.ContainsKey(user.Id))
                {
                    userWeights[user.Id] *= 1.5;
                }
            }

            // ========================================
            // 7. Prepare post categories
            // ========================================

            var categories = BuildCategories(
                remainingPosts,
                random);

            var postPool = existingPosts
                .Select(p => new PostInfo(
                    p.PostId,
                    p.UserId,
                    p.CreateOn,
                    InferCategory(p.PostContent),
                    CreatePopularity(random)))
                .ToList();

            var newPosts = new List<Post>();

            var postContentKeys =
                new HashSet<(string UserId, string Content)>(
                    existingPosts.Select(p => (
                        p.UserId.ToUpperInvariant(),
                        p.PostContent)));

            var categoryCounts =
                new Dictionary<PostCategory, int>();

            // ========================================
            // 8. Generate posts
            // ========================================

            foreach (var plannedCategory in categories)
            {
                var category = plannedCategory;

                if (category == PostCategory.StoryAnnouncement &&
                    authorUsers.Count == 0)
                {
                    category = PostCategory.WritingExperience;
                }

                if (category == PostCategory.Recommendation &&
                    stories.Count == 0)
                {
                    category = PostCategory.ReadingDiscussion;
                }

                var candidates =
                    category == PostCategory.StoryAnnouncement
                        ? authorUsers
                        : eligibleUsers;

                RaWMVCUser? selectedUser = null;
                StoryInfo? selectedStory = null;

                string? content = null;

                // Avoid repeating identical posts
                // from the same user.
                for (int attempt = 0; attempt < 100; attempt++)
                {
                    var user = PickWeighted(
                        random,
                        candidates,
                        u => userWeights[u.Id]);

                    StoryInfo? story = null;

                    if (category ==
                        PostCategory.StoryAnnouncement)
                    {
                        var ownedStories =
                            storiesByOwner[user.Id];

                        story = ownedStories[
                            random.Next(ownedStories.Count)];
                    }
                    else if (category ==
                             PostCategory.Recommendation)
                    {
                        story = stories[
                            random.Next(stories.Count)];
                    }

                    var candidateContent =
                        CreatePost(
                            random,
                            category,
                            story?.Title);

                    var key = (
                        user.Id.ToUpperInvariant(),
                        candidateContent);

                    if (!postContentKeys.Add(key))
                    {
                        continue;
                    }

                    selectedUser = user;
                    selectedStory = story;
                    content = candidateContent;

                    break;
                }

                if (selectedUser == null ||
                    string.IsNullOrWhiteSpace(content))
                {
                    throw new InvalidOperationException(
                        "Unable to generate a unique community post.");
                }

                var earliestDate = MaxDate(
                    historyStart,
                    selectedUser.JoinedDate);

                if (selectedStory != null)
                {
                    earliestDate = MaxDate(
                        earliestDate,
                        selectedStory.PublishDate);
                }

                var createdAt = RandomDate(
                    random,
                    earliestDate,
                    now);

                var post = new Post
                {
                    PostId = Guid.NewGuid(),
                    UserId = selectedUser.Id,
                    Username = selectedUser.UserName!,
                    ProfilePicture = GetAvatar(selectedUser),
                    PostContent = content,
                    CreateOn = createdAt,
                    Replies = new List<Reply>()
                };

                newPosts.Add(post);

                postPool.Add(new PostInfo(
                    post.PostId,
                    post.UserId,
                    post.CreateOn,
                    category,
                    CreatePopularity(random)));

                categoryCounts.TryGetValue(
                    category,
                    out int categoryCount);

                categoryCounts[category] =
                    categoryCount + 1;
            }

            // ========================================
            // 9. Insert posts in batches
            // ========================================

            foreach (var batch in newPosts.Chunk(
                         options.BatchSize))
            {
                context.Posts.AddRange(batch);

                await context.SaveChangesAsync();

                context.ChangeTracker.Clear();
            }

            Console.WriteLine(
                $"New posts inserted: {newPosts.Count}");

            // ========================================
            // 10. Prepare reply distribution
            // ========================================

            var replyCounts = existingReplies
                .GroupBy(r => r.PostId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Count());

            var replyContentKeys =
                new HashSet<(
                    Guid PostId,
                    string UserId,
                    string Content)>(
                    existingReplies.Select(r => (
                        r.PostId,
                        r.UserId.ToUpperInvariant(),
                        r.ReplyContent)));

            var availablePosts = postPool
                .Where(p => p.CreatedAt <= now)
                .ToList();

            if (remainingReplies > 0 &&
                availablePosts.Count == 0)
            {
                throw new InvalidOperationException(
                    "No eligible posts available for replies.");
            }

            var newReplies = new List<Reply>();

            // ========================================
            // 11. Generate replies
            // ========================================

            for (int i = 0; i < remainingReplies; i++)
            {
                Reply? generatedReply = null;

                for (int attempt = 0; attempt < 200; attempt++)
                {
                    var post = PickWeighted(
                        random,
                        availablePosts,
                        p =>
                        {
                            int count =
                                replyCounts.GetValueOrDefault(
                                    p.PostId);

                            return p.Popularity /
                                (1.0 + count * 0.15);
                        });

                    // Avoid generated self-replies.
                    var replyUsers = eligibleUsers
                        .Where(u => !string.Equals(
                            u.Id,
                            post.UserId,
                            StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    if (replyUsers.Count == 0)
                    {
                        continue;
                    }

                    var user = PickWeighted(
                        random,
                        replyUsers,
                        u => userWeights[u.Id]);

                    var earliestDate = MaxDate(
                        historyStart,
                        MaxDate(
                            post.CreatedAt,
                            user.JoinedDate));

                    if (earliestDate > now)
                    {
                        continue;
                    }

                    var content = CreateReply(
                        random,
                        post.Category);

                    var key = (
                        post.PostId,
                        user.Id.ToUpperInvariant(),
                        content);

                    if (!replyContentKeys.Add(key))
                    {
                        continue;
                    }

                    var latestDate =
                        earliestDate.AddDays(30);

                    if (latestDate > now)
                    {
                        latestDate = now;
                    }

                    generatedReply = new Reply
                    {
                        ReplyId = Guid.NewGuid(),
                        PostId = post.PostId,
                        UserId = user.Id,
                        Username = user.UserName!,
                        ProfilePicture = GetAvatar(user),
                        ReplyContent = content,
                        CreateAt = RandomDate(
                            random,
                            earliestDate,
                            latestDate)
                    };

                    replyCounts[post.PostId] =
                        replyCounts.GetValueOrDefault(
                            post.PostId) + 1;

                    break;
                }

                if (generatedReply == null)
                {
                    throw new InvalidOperationException(
                        "Unable to generate a valid community reply.");
                }

                newReplies.Add(generatedReply);
            }

            // ========================================
            // 12. Insert replies in batches
            // ========================================

            foreach (var batch in newReplies.Chunk(
                         options.BatchSize))
            {
                context.Replies.AddRange(batch);

                await context.SaveChangesAsync();

                context.ChangeTracker.Clear();
            }

            Console.WriteLine(
                $"New replies inserted: {newReplies.Count}");

            // ========================================
            // 13. Final data validation
            // ========================================

            var finalPosts = await context.Posts
                .AsNoTracking()
                .ToListAsync();

            var finalReplies = await context.Replies
                .AsNoTracking()
                .ToListAsync();

            int expectedPosts =
                existingPosts.Count + remainingPosts;

            int expectedReplies =
                existingReplies.Count + remainingReplies;

            if (finalPosts.Count != expectedPosts ||
                finalReplies.Count != expectedReplies)
            {
                throw new InvalidOperationException(
                    "Community totals do not match expected counts.");
            }

            var finalPostsById = finalPosts
                .ToDictionary(p => p.PostId);

            var finalPostIds = finalPosts
                .Select(p => p.PostId)
                .ToHashSet();

            var finalReplyIds = finalReplies
                .Select(r => r.ReplyId)
                .ToHashSet();

            if (!existingPostIds.IsSubsetOf(finalPostIds) ||
                !existingReplyIds.IsSubsetOf(finalReplyIds))
            {
                throw new InvalidOperationException(
                    "Existing community records were not preserved.");
            }

            foreach (var post in finalPosts)
            {
                if (!usersById.ContainsKey(post.UserId) ||
                    string.IsNullOrWhiteSpace(post.PostContent) ||
                    post.PostContent.Length > 1000)
                {
                    throw new InvalidOperationException(
                        $"Invalid final post: {post.PostId}");
                }
            }

            foreach (var reply in finalReplies)
            {
                if (!usersById.ContainsKey(reply.UserId) ||
                    !finalPostsById.TryGetValue(
                        reply.PostId,
                        out var post) ||
                    string.IsNullOrWhiteSpace(reply.ReplyContent) ||
                    reply.ReplyContent.Length > 300 ||
                    reply.CreateAt < post.CreateOn)
                {
                    throw new InvalidOperationException(
                        $"Invalid final reply: {reply.ReplyId}");
                }
            }

            // ========================================
            // 14. Commit transaction
            // ========================================

            await transaction.CommitAsync();

            // ========================================
            // 15. Print summary
            // ========================================

            Console.WriteLine();
            Console.WriteLine(
                "===== Community Seed Summary =====");

            Console.WriteLine(
                $"Existing posts: {existingPosts.Count}");

            Console.WriteLine(
                $"New posts: {newPosts.Count}");

            Console.WriteLine(
                $"Total posts: {finalPosts.Count}");

            Console.WriteLine(
                $"Existing replies: {existingReplies.Count}");

            Console.WriteLine(
                $"New replies: {newReplies.Count}");

            Console.WriteLine(
                $"Total replies: {finalReplies.Count}");

            Console.WriteLine(
                $"Unique post creators: " +
                $"{finalPosts.Select(p => p.UserId).Distinct().Count()}");

            Console.WriteLine(
                $"Unique reply creators: " +
                $"{finalReplies.Select(r => r.UserId).Distinct().Count()}");

            Console.WriteLine(
                $"Posts with replies: " +
                $"{finalReplies.Select(r => r.PostId).Distinct().Count()}");

            Console.WriteLine(
                $"Average replies per post: " +
                $"{(finalPosts.Count == 0 ? 0 : (double)finalReplies.Count / finalPosts.Count):F2}");

            Console.WriteLine();
            Console.WriteLine("New post categories:");

            foreach (var item in categoryCounts
                         .OrderBy(c => c.Key))
            {
                Console.WriteLine(
                    $"{item.Key}: {item.Value}");
            }

            Console.WriteLine();
            Console.WriteLine(
                "Community seeding completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            Console.WriteLine(
                "Community seeding failed. " +
                "Transaction rolled back.");

            throw;
        }
    }

    // ========================================
    // Helper: Post category distribution
    // ========================================

    private static List<PostCategory> BuildCategories(
        int count,
        Random random)
    {
        var distribution = new[]
        {
            (Category: PostCategory.Recommendation,
             Weight: 25),

            (Category: PostCategory.ReadingDiscussion,
             Weight: 20),

            (Category: PostCategory.WritingExperience,
             Weight: 20),

            (Category: PostCategory.StoryAnnouncement,
             Weight: 15),

            (Category: PostCategory.Question,
             Weight: 15),

            (Category: PostCategory.General,
             Weight: 5)
        };

        var categories = new List<PostCategory>();

        var allocations = distribution
            .Select(d => new
            {
                d.Category,
                Count = count * d.Weight / 100,
                Remainder = count * d.Weight % 100
            })
            .ToList();

        foreach (var item in allocations)
        {
            for (int i = 0; i < item.Count; i++)
            {
                categories.Add(item.Category);
            }
        }

        int remaining = count - categories.Count;

        foreach (var item in allocations
                     .OrderByDescending(a => a.Remainder)
                     .Take(remaining))
        {
            categories.Add(item.Category);
        }

        // Fisher-Yates shuffle
        for (int i = categories.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);

            (categories[i], categories[j]) =
                (categories[j], categories[i]);
        }

        return categories;
    }

    // ========================================
    // Helper: Infer existing post category
    // ========================================

    private static PostCategory InferCategory(
        string content)
    {
        if (content.Contains(
                "recommend",
                StringComparison.OrdinalIgnoreCase))
        {
            return PostCategory.Recommendation;
        }

        if (content.Contains(
                "my story",
                StringComparison.OrdinalIgnoreCase))
        {
            return PostCategory.StoryAnnouncement;
        }

        if (content.Contains('?'))
        {
            return PostCategory.Question;
        }

        if (content.Contains(
                "writing",
                StringComparison.OrdinalIgnoreCase))
        {
            return PostCategory.WritingExperience;
        }

        if (content.Contains(
                "reading",
                StringComparison.OrdinalIgnoreCase))
        {
            return PostCategory.ReadingDiscussion;
        }

        return PostCategory.General;
    }

    // ========================================
    // Helper: Weighted random selection
    // ========================================

    private static T PickWeighted<T>(
        Random random,
        IReadOnlyList<T> items,
        Func<T, double> getWeight)
    {
        if (items.Count == 0)
        {
            throw new InvalidOperationException(
                "Cannot select from an empty collection.");
        }

        double totalWeight = items.Sum(getWeight);

        if (totalWeight <= 0)
        {
            return items[random.Next(items.Count)];
        }

        double target =
            random.NextDouble() * totalWeight;

        foreach (var item in items)
        {
            target -= getWeight(item);

            if (target <= 0)
            {
                return item;
            }
        }

        return items[^1];
    }

    // ========================================
    // Helper: Post popularity
    // ========================================

    private static double CreatePopularity(
        Random random)
    {
        double popularity =
            0.2 + Math.Pow(random.NextDouble(), 2) * 8;

        // A small group of posts receives
        // substantially more attention.
        if (random.NextDouble() < 0.08)
        {
            popularity *= 3;
        }

        return popularity;
    }

    // ========================================
    // Helper: Dates
    // ========================================

    private static DateTime MaxDate(
        DateTime first,
        DateTime second)
    {
        return first >= second ? first : second;
    }

    private static DateTime RandomDate(
        Random random,
        DateTime start,
        DateTime end)
    {
        if (start > end)
        {
            throw new InvalidOperationException(
                "Invalid community activity date range.");
        }

        if (start == end)
        {
            return start;
        }

        double seconds =
            (end - start).TotalSeconds;

        // Slightly favor more recent activity.
        double fraction = Math.Pow(
            random.NextDouble(),
            0.75);

        return start.AddSeconds(
            seconds * fraction);
    }

    // ========================================
    // Helper: Avatar
    // ========================================

    private static string GetAvatar(
        RaWMVCUser user)
    {
        return string.IsNullOrWhiteSpace(
            user.ProfilePicture)
                ? DefaultAvatar
                : user.ProfilePicture;
    }
}
