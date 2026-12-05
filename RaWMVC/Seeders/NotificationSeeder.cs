using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;

namespace RaWMVC.Seeders;

public static class NotificationSeeder
{
    private static readonly Guid ExcludedStoryId =
        Guid.Parse(
            "E16D5EA6-FE0C-4457-8992-7B956D1EA7B0");

    private sealed record Candidate(
        Guid NotificationId,
        NotificationKind Kind,
        string RecipientId,
        string SenderId,
        string Username,
        string Message,
        string Link,
        DateTime CreatedDate);

    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        Console.WriteLine();
        Console.WriteLine(
            "========================================");
        Console.WriteLine("RaW Notification Seeder");
        Console.WriteLine(
            "========================================");

        if (options.NotificationCount <= 0 ||
            options.BatchSize <= 0 ||
            options.HistoryMonths <= 0)
        {
            throw new InvalidOperationException(
                "Invalid notification seed options.");
        }

        var random = new Random(
            options.RandomSeed + 17);

        var now = DateTime.Now;

        var historyStart = now.AddMonths(
            -options.HistoryMonths);

        // =========================================
        // 1. LOAD USERS
        // =========================================

        var users = await userManager.Users
            .AsNoTracking()
            .ToListAsync();

        if (users.Count != options.UserCount)
        {
            throw new InvalidOperationException(
                $"Expected {options.UserCount} users, " +
                $"but found {users.Count}.");
        }

        var usersById = users.ToDictionary(
            u => u.Id,
            StringComparer.OrdinalIgnoreCase);

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // =====================================
            // 2. LOAD EXISTING NOTIFICATIONS
            // =====================================

            var existing = await context.Notifications
                .AsNoTracking()
                .ToListAsync();

            var existingCount = existing.Count;

            Console.WriteLine(
                $"Target notifications: " +
                $"{options.NotificationCount:N0}");

            Console.WriteLine(
                $"Existing notifications: " +
                $"{existingCount:N0}");

            var existingIds = existing
                .Select(n => n.NotificationId)
                .ToHashSet();

            var existingKeys = existing
                .Select(n => BuildLegacyKey(
                    n.UserId,
                    n.Username,
                    NotificationContentFactory.DetectKind(
                        n.Message,
                        n.Username),
                    n.Link))
                .ToHashSet(
                    StringComparer.OrdinalIgnoreCase);

            var invalidExisting = existing.Count(n =>
                n.NotificationId == Guid.Empty ||
                string.IsNullOrWhiteSpace(n.UserId) ||
                !usersById.ContainsKey(n.UserId) ||
                string.IsNullOrWhiteSpace(n.Username) ||
                string.IsNullOrWhiteSpace(n.Message) ||
                n.Message.Length >
                    NotificationContentFactory.MaxMessageLength ||
                n.CreatedDate == default ||
                n.CreatedDate > now);

            if (invalidExisting > 0)
            {
                throw new InvalidOperationException(
                    $"Found {invalidExisting} structurally " +
                    "invalid existing notifications. " +
                    "Existing records have been preserved. " +
                    "Review them before seeding.");
            }

            if (existingCount >= options.NotificationCount)
            {
                Console.WriteLine(
                    "Notification target already reached.");

                Console.WriteLine(
                    "No notifications inserted or deleted.");

                await transaction.CommitAsync();

                return;
            }

            var required =
                options.NotificationCount - existingCount;

            // =====================================
            // 3. LOAD SOURCE ACTIVITIES
            // =====================================

            Console.WriteLine(
                "Loading existing activity data...");

            var stories = await context.Stories
                .AsNoTracking()
                .Where(s => s.StoryId != ExcludedStoryId)
                .Select(s => new
                {
                    s.StoryId,
                    s.UserId,
                    s.StoryTitle,
                    s.PublishDate
                })
                .ToListAsync();

            var chapters = await context.Chapters
                .AsNoTracking()
                .Where(c =>
                    c.IsPublished &&
                    !c.IsDraft &&
                    c.StoryId != ExcludedStoryId)
                .Select(c => new
                {
                    c.ChapterId,
                    c.StoryId,
                    c.ChapterTitle,
                    c.PublishDate
                })
                .ToListAsync();

            var likes = await context.Like
                .AsNoTracking()
                .Where(l => l.LikeCount > 0)
                .Select(l => new
                {
                    l.LikeId,
                    l.UserId,
                    l.ChapterId
                })
                .ToListAsync();

            var comments = await context.Comments
                .AsNoTracking()
                .Select(c => new
                {
                    c.CommentId,
                    c.UserId,
                    c.ChapterId,
                    c.CreateAt
                })
                .ToListAsync();

            var follows = await context.Follows
                .AsNoTracking()
                .Select(f => new
                {
                    f.Id,
                    f.FollowerId,
                    f.FolloweeId,
                    f.FollowedOn
                })
                .ToListAsync();

            var posts = await context.Posts
                .AsNoTracking()
                .Select(p => new
                {
                    p.PostId,
                    p.UserId,
                    p.CreateOn
                })
                .ToListAsync();

            var replies = await context.Replies
                .AsNoTracking()
                .Select(r => new
                {
                    r.ReplyId,
                    r.PostId,
                    r.UserId,
                    r.CreateAt
                })
                .ToListAsync();

            var storiesById = stories.ToDictionary(
                s => s.StoryId);

            var chaptersById = chapters.ToDictionary(
                c => c.ChapterId);

            var postsById = posts.ToDictionary(
                p => p.PostId);

            var publishedStoryIds = chapters
                .Select(c => c.StoryId)
                .ToHashSet();

            var followersByAuthor = follows
                .Where(f =>
                    f.FollowerId != f.FolloweeId &&
                    f.FollowedOn != default &&
                    f.FollowedOn <= now)
                .GroupBy(f => f.FolloweeId)
                .ToDictionary(
                    g => g.Key,
                    g => g.ToList());

            Console.WriteLine(
                $"Users: {users.Count:N0}");

            Console.WriteLine(
                $"Eligible stories: " +
                $"{publishedStoryIds.Count:N0}");

            Console.WriteLine(
                $"Published chapters: {chapters.Count:N0}");

            Console.WriteLine(
                $"Likes: {likes.Count:N0}");

            Console.WriteLine(
                $"Comments: {comments.Count:N0}");

            Console.WriteLine(
                $"Follows: {follows.Count:N0}");

            Console.WriteLine(
                $"Posts: {posts.Count:N0}");

            Console.WriteLine(
                $"Replies: {replies.Count:N0}");

            // =====================================
            // 4. CANDIDATE COLLECTION
            // =====================================

            var candidates = new List<Candidate>();

            var candidateIds = new HashSet<Guid>();

            var skippedCandidates = 0;

            void AddCandidate(
                NotificationKind kind,
                Guid eventId,
                Guid referenceId,
                string senderId,
                string recipientId,
                DateTime createdDate,
                string? storyTitle = null,
                string? chapterTitle = null)
            {
                if (eventId == Guid.Empty ||
                    referenceId == Guid.Empty ||
                    string.IsNullOrWhiteSpace(senderId) ||
                    string.IsNullOrWhiteSpace(recipientId) ||
                    string.Equals(
                        senderId,
                        recipientId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    skippedCandidates++;
                    return;
                }

                if (!usersById.TryGetValue(
                        senderId,
                        out var sender) ||
                    !usersById.TryGetValue(
                        recipientId,
                        out var recipient))
                {
                    skippedCandidates++;
                    return;
                }

                if (string.IsNullOrWhiteSpace(
                        sender.UserName) ||
                    sender.JoinedDate == default ||
                    recipient.JoinedDate == default ||
                    createdDate == default ||
                    createdDate < historyStart ||
                    createdDate < sender.JoinedDate ||
                    createdDate < recipient.JoinedDate ||
                    createdDate > now)
                {
                    skippedCandidates++;
                    return;
                }

                var notificationId = CreateStableId(
                    kind,
                    eventId,
                    recipient.Id);

                if (existingIds.Contains(notificationId))
                {
                    skippedCandidates++;
                    return;
                }

                var message =
                    NotificationContentFactory.CreateMessage(
                        kind,
                        sender.UserName,
                        storyTitle,
                        chapterTitle);

                var link =
                    NotificationContentFactory.CreateLink(
                        kind,
                        referenceId);

                var legacyKey = BuildLegacyKey(
                    recipient.Id,
                    sender.UserName,
                    kind,
                    link);

                // Existing legacy notifications do not
                // contain an event ID. Conservatively skip
                // matching sender/recipient/type/target.
                if (existingKeys.Contains(legacyKey))
                {
                    skippedCandidates++;
                    return;
                }

                if (!candidateIds.Add(notificationId))
                {
                    skippedCandidates++;
                    return;
                }

                candidates.Add(new Candidate(
                    notificationId,
                    kind,
                    recipient.Id,
                    sender.Id,
                    sender.UserName,
                    message,
                    link,
                    createdDate));
            }

            // =====================================
            // 5. CHAPTER LIKE NOTIFICATIONS
            // =====================================

            foreach (var like in likes
                .OrderBy(l => l.LikeId))
            {
                if (!chaptersById.TryGetValue(
                        like.ChapterId,
                        out var chapter) ||
                    !storiesById.TryGetValue(
                        chapter.StoryId,
                        out var story) ||
                    !usersById.TryGetValue(
                        like.UserId,
                        out var sender) ||
                    !usersById.TryGetValue(
                        story.UserId,
                        out var recipient))
                {
                    continue;
                }

                // Like does not store a timestamp.
                // Simulate a valid demo notification date.

                var earliest = MaxDate(
                    historyStart,
                    story.PublishDate,
                    chapter.PublishDate,
                    sender.JoinedDate,
                    recipient.JoinedDate);

                if (earliest > now)
                    continue;

                var latest = earliest.AddDays(60);

                if (latest > now)
                    latest = now;

                var createdDate = RandomDate(
                    random,
                    earliest,
                    latest);

                AddCandidate(
                    NotificationKind.ChapterLike,
                    like.LikeId,
                    chapter.ChapterId,
                    like.UserId,
                    story.UserId,
                    createdDate,
                    story.StoryTitle,
                    chapter.ChapterTitle);
            }

            // =====================================
            // 6. CHAPTER COMMENT NOTIFICATIONS
            // =====================================

            foreach (var comment in comments)
            {
                if (!chaptersById.TryGetValue(
                        comment.ChapterId,
                        out var chapter) ||
                    !storiesById.TryGetValue(
                        chapter.StoryId,
                        out var story))
                {
                    continue;
                }

                if (comment.CreateAt <
                    MaxDate(
                        story.PublishDate,
                        chapter.PublishDate))
                {
                    continue;
                }

                AddCandidate(
                    NotificationKind.ChapterComment,
                    comment.CommentId,
                    chapter.ChapterId,
                    comment.UserId,
                    story.UserId,
                    comment.CreateAt,
                    story.StoryTitle,
                    chapter.ChapterTitle);
            }

            // =====================================
            // 7. NEW FOLLOWER NOTIFICATIONS
            // =====================================

            foreach (var follow in follows)
            {
                AddCandidate(
                    NotificationKind.NewFollower,
                    follow.Id,
                    follow.FollowerId,
                    follow.FollowerId.ToString("D"),
                    follow.FolloweeId.ToString("D"),
                    follow.FollowedOn);
            }

            // =====================================
            // 8. NEW STORY NOTIFICATIONS
            // =====================================

            foreach (var story in stories)
            {
                if (!publishedStoryIds.Contains(
                        story.StoryId) ||
                    !Guid.TryParse(
                        story.UserId,
                        out var authorId) ||
                    !followersByAuthor.TryGetValue(
                        authorId,
                        out var followers))
                {
                    continue;
                }

                // Use the first available published
                // chapter as evidence of public content.

                var firstPublishedDate = chapters
                    .Where(c =>
                        c.StoryId == story.StoryId)
                    .Min(c => c.PublishDate);

                var eventDate = MaxDate(
                    story.PublishDate,
                    firstPublishedDate);

                foreach (var follower in followers)
                {
                    if (follower.FollowedOn > eventDate)
                        continue;

                    AddCandidate(
                        NotificationKind.NewStory,
                        story.StoryId,
                        story.StoryId,
                        story.UserId,
                        follower.FollowerId.ToString("D"),
                        eventDate,
                        story.StoryTitle);
                }
            }

            // =====================================
            // 9. NEW CHAPTER NOTIFICATIONS
            // =====================================

            foreach (var chapter in chapters)
            {
                if (!storiesById.TryGetValue(
                        chapter.StoryId,
                        out var story) ||
                    !Guid.TryParse(
                        story.UserId,
                        out var authorId) ||
                    !followersByAuthor.TryGetValue(
                        authorId,
                        out var followers))
                {
                    continue;
                }

                if (chapter.PublishDate <
                    story.PublishDate)
                {
                    continue;
                }

                foreach (var follower in followers)
                {
                    if (follower.FollowedOn >
                        chapter.PublishDate)
                    {
                        continue;
                    }

                    AddCandidate(
                        NotificationKind.NewChapter,
                        chapter.ChapterId,
                        chapter.ChapterId,
                        story.UserId,
                        follower.FollowerId.ToString("D"),
                        chapter.PublishDate,
                        story.StoryTitle,
                        chapter.ChapterTitle);
                }
            }

            // =====================================
            // 10. COMMUNITY POST NOTIFICATIONS
            // =====================================

            foreach (var post in posts)
            {
                if (!Guid.TryParse(
                        post.UserId,
                        out var authorId) ||
                    !followersByAuthor.TryGetValue(
                        authorId,
                        out var followers))
                {
                    continue;
                }

                foreach (var follower in followers)
                {
                    if (follower.FollowedOn >
                        post.CreateOn)
                    {
                        continue;
                    }

                    AddCandidate(
                        NotificationKind.CommunityPost,
                        post.PostId,
                        post.PostId,
                        post.UserId,
                        follower.FollowerId.ToString("D"),
                        post.CreateOn);
                }
            }

            // =====================================
            // 11. COMMUNITY REPLY NOTIFICATIONS
            // =====================================

            foreach (var reply in replies)
            {
                if (!postsById.TryGetValue(
                        reply.PostId,
                        out var post))
                {
                    continue;
                }

                if (reply.CreateAt < post.CreateOn)
                    continue;

                AddCandidate(
                    NotificationKind.CommunityReply,
                    reply.ReplyId,
                    post.PostId,
                    reply.UserId,
                    post.UserId,
                    reply.CreateAt);
            }

            Console.WriteLine();
            Console.WriteLine(
                $"Valid candidates: {candidates.Count:N0}");

            Console.WriteLine(
                $"Skipped candidate attempts: " +
                $"{skippedCandidates:N0}");

            foreach (var group in candidates
                .GroupBy(c => c.Kind)
                .OrderBy(g => g.Key))
            {
                Console.WriteLine(
                    $"{group.Key}: {group.Count():N0}");
            }

            if (candidates.Count < required)
            {
                throw new InvalidOperationException(
                    $"Insufficient valid candidates. " +
                    $"Required: {required:N0}. " +
                    $"Available: {candidates.Count:N0}.");
            }

            // =====================================
            // 12. ALLOCATE NOTIFICATION TYPES
            // =====================================

            var quotas =
                new Dictionary<NotificationKind, int>
            {
                [NotificationKind.ChapterLike] = 2800,
                [NotificationKind.ChapterComment] = 1600,
                [NotificationKind.NewFollower] = 1200,
                [NotificationKind.NewStory] = 200,
                [NotificationKind.NewChapter] = 800,
                [NotificationKind.CommunityPost] = 600,
                [NotificationKind.CommunityReply] = 800
            };

            var existingByKind = existing
                .GroupBy(n =>
                    NotificationContentFactory.DetectKind(
                        n.Message,
                        n.Username))
                .ToDictionary(
                    g => g.Key,
                    g => g.Count());

            var selected = new List<Candidate>();

            var selectedIds = new HashSet<Guid>();

            foreach (var quota in quotas)
            {
                var targetForKind = (int)Math.Round(
                    options.NotificationCount *
                    quota.Value / 8000.0);

                var alreadyExists =
                    existingByKind.GetValueOrDefault(
                        quota.Key);

                var remainingForKind = Math.Max(
                    0,
                    targetForKind - alreadyExists);

                var remainingTotal =
                    required - selected.Count;

                var take = Math.Min(
                    remainingForKind,
                    remainingTotal);

                if (take <= 0)
                    continue;

                var items = candidates
                    .Where(c => c.Kind == quota.Key)
                    .OrderBy(c => c.NotificationId)
                    .OrderBy(_ => random.Next())
                    .Take(take)
                    .ToList();

                foreach (var item in items)
                {
                    if (selectedIds.Add(
                        item.NotificationId))
                    {
                        selected.Add(item);
                    }
                }
            }

            // Redistribute any remaining quota.

            var missing = required - selected.Count;

            if (missing > 0)
            {
                var additional = candidates
                    .Where(c => !selectedIds.Contains(
                        c.NotificationId))
                    .OrderBy(c => c.NotificationId)
                    .OrderBy(_ => random.Next())
                    .Take(missing)
                    .ToList();

                foreach (var item in additional)
                {
                    if (selectedIds.Add(
                        item.NotificationId))
                    {
                        selected.Add(item);
                    }
                }
            }

            if (selected.Count != required)
            {
                throw new InvalidOperationException(
                    "Notification allocation failed.");
            }

            // =====================================
            // 13. READ / UNREAD DISTRIBUTION
            // =====================================

            var targetUnread = (int)Math.Round(
                options.NotificationCount * 0.15);

            var existingUnread = existing.Count(
                n => !n.IsRead);

            var unreadRequired = Math.Clamp(
                targetUnread - existingUnread,
                0,
                selected.Count);

            // Prefer the newest notifications.
            // Random values break equal-date ties.

            var unreadIds = selected
                .OrderByDescending(c => c.CreatedDate)
                .ThenBy(c => c.NotificationId)
                .Take(unreadRequired)
                .Select(c => c.NotificationId)
                .ToHashSet();

            var notifications = selected
                .Select(c => new Notification
                {
                    NotificationId = c.NotificationId,
                    UserId = c.RecipientId,
                    Username = c.Username,
                    Message = c.Message,
                    Link = c.Link,
                    CreatedDate = c.CreatedDate,
                    IsRead = !unreadIds.Contains(
                        c.NotificationId)
                })
                .ToList();

            // =====================================
            // 14. PRE-INSERT VALIDATION
            // =====================================

            if (notifications.Count != required ||
                notifications
                    .Select(n => n.NotificationId)
                    .Distinct()
                    .Count() != required)
            {
                throw new InvalidOperationException(
                    "Invalid notification batch.");
            }

            if (selected.Any(c =>
                string.Equals(
                    c.SenderId,
                    c.RecipientId,
                    StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException(
                    "Self-notification detected.");
            }

            if (notifications.Any(n =>
                n.NotificationId == Guid.Empty ||
                !usersById.ContainsKey(n.UserId) ||
                string.IsNullOrWhiteSpace(n.Username) ||
                string.IsNullOrWhiteSpace(n.Message) ||
                n.Message.Length >
                    NotificationContentFactory.MaxMessageLength ||
                string.IsNullOrWhiteSpace(n.Link) ||
                !n.Link.StartsWith("/") ||
                n.Link.StartsWith("//") ||
                n.CreatedDate < historyStart ||
                n.CreatedDate > now))
            {
                throw new InvalidOperationException(
                    "Notification validation failed.");
            }

            // =====================================
            // 15. INSERT NOTIFICATIONS
            // =====================================

            Console.WriteLine();
            Console.WriteLine(
                $"Inserting {notifications.Count:N0} " +
                "notifications...");

            var inserted = 0;

            foreach (var batch in notifications
                .Chunk(options.BatchSize))
            {
                await context.Notifications
                    .AddRangeAsync(batch);

                await context.SaveChangesAsync();

                foreach (var notification in batch)
                {
                    context.Entry(notification).State =
                        EntityState.Detached;
                }

                inserted += batch.Length;

                Console.WriteLine(
                    $"Progress: {inserted:N0}/" +
                    $"{required:N0}");
            }

            // =====================================
            // 16. FINAL VALIDATION
            // =====================================

            var finalNotifications =
                await context.Notifications
                    .AsNoTracking()
                    .ToListAsync();

            var finalCount = finalNotifications.Count;

            var finalRead = finalNotifications.Count(
                n => n.IsRead);

            var finalUnread = finalNotifications.Count(
                n => !n.IsRead);

            if (finalCount != options.NotificationCount)
            {
                throw new InvalidOperationException(
                    $"Expected {options.NotificationCount} " +
                    $"notifications, found {finalCount}.");
            }

            var finalIds = finalNotifications
                .Select(n => n.NotificationId)
                .ToHashSet();

            if (finalIds.Count != finalCount ||
                !existingIds.IsSubsetOf(finalIds) ||
                !selectedIds.IsSubsetOf(finalIds))
            {
                throw new InvalidOperationException(
                    "Notification integrity check failed.");
            }

            var finalById = finalNotifications
                .ToDictionary(n => n.NotificationId);

            // Confirm existing records remain unchanged.

            foreach (var old in existing)
            {
                var current =
                    finalById[old.NotificationId];

                if (current.UserId != old.UserId ||
                    current.Username != old.Username ||
                    current.Message != old.Message ||
                    current.Link != old.Link ||
                    current.CreatedDate != old.CreatedDate ||
                    current.IsRead != old.IsRead)
                {
                    throw new InvalidOperationException(
                        "An existing notification changed.");
                }
            }

            if (finalNotifications.Any(n =>
                string.IsNullOrWhiteSpace(n.UserId) ||
                !usersById.ContainsKey(n.UserId)))
            {
                throw new InvalidOperationException(
                    "Invalid notification recipient.");
            }

            await transaction.CommitAsync();

            // =====================================
            // 17. SUMMARY
            // =====================================

            Console.WriteLine();
            Console.WriteLine(
                "========================================");
            Console.WriteLine(
                "NOTIFICATION SEEDING SUMMARY");
            Console.WriteLine(
                "========================================");

            Console.WriteLine(
                $"Existing notifications: " +
                $"{existingCount:N0}");

            Console.WriteLine(
                $"New notifications: {inserted:N0}");

            Console.WriteLine(
                $"Total notifications: {finalCount:N0}");

            Console.WriteLine(
                $"Read notifications: {finalRead:N0}");

            Console.WriteLine(
                $"Unread notifications: {finalUnread:N0}");

            Console.WriteLine();
            Console.WriteLine("Notification distribution:");

            foreach (var group in finalNotifications
                .GroupBy(n =>
                    NotificationContentFactory.DetectKind(
                        n.Message,
                        n.Username))
                .OrderBy(g => g.Key))
            {
                Console.WriteLine(
                    $"{group.Key}: {group.Count():N0}");
            }

            Console.WriteLine();
            Console.WriteLine(
                "Existing notifications preserved: PASS");

            Console.WriteLine(
                "New notification self-recipient check: PASS");

            Console.WriteLine(
                "Notification recipient integrity: PASS");

            Console.WriteLine(
                "Notification ID integrity: PASS");

            Console.WriteLine(
                "Notification seeding completed successfully.");

            Console.WriteLine(
                "========================================");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            Console.WriteLine(
                "Notification seeding failed. " +
                "Transaction rolled back.");

            throw;
        }
    }

    // =============================================
    // HELPER: STABLE NOTIFICATION ID
    // =============================================

    private static Guid CreateStableId(
        NotificationKind kind,
        Guid eventId,
        string recipientId)
    {
        var value =
            $"raw-notification-v1|" +
            $"{kind}|" +
            $"{eventId:D}|" +
            $"{recipientId.ToLowerInvariant()}";

        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(value));

        return new Guid(
            hash.AsSpan(0, 16));
    }

    // =============================================
    // HELPER: EXISTING NOTIFICATION MATCHING
    // =============================================

    private static string BuildLegacyKey(
        string? recipientId,
        string? username,
        NotificationKind kind,
        string? link)
    {
        return string.Join(
            "|",
            recipientId?.Trim() ?? "",
            username?.Trim() ?? "",
            kind.ToString(),
            NormalizeLink(link));
    }

    private static string NormalizeLink(
        string? link)
    {
        if (string.IsNullOrWhiteSpace(link))
            return "";

        link = link.Trim();

        if (link.StartsWith("~/"))
            link = link[1..];

        if (link.StartsWith("/") &&
            !link.StartsWith("//"))
        {
            return link.TrimEnd('/');
        }

        // Normalize only known local legacy URLs
        // for duplicate matching, not navigation.

        if (Uri.TryCreate(
                link,
                UriKind.Absolute,
                out var uri) &&
            uri.IsLoopback &&
            (uri.Scheme == Uri.UriSchemeHttp ||
             uri.Scheme == Uri.UriSchemeHttps))
        {
            return uri.PathAndQuery.TrimEnd('/');
        }

        return link;
    }

    // =============================================
    // HELPER: DATE UTILITIES
    // =============================================

    private static DateTime MaxDate(
        params DateTime[] dates)
    {
        return dates.Max();
    }

    private static DateTime RandomDate(
        Random random,
        DateTime start,
        DateTime end)
    {
        if (end <= start)
            return start;

        var range = end.Ticks - start.Ticks;

        return start.AddTicks(
            random.NextInt64(range + 1));
    }
}