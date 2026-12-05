
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;

namespace RaWMVC.Seeders.Content;

public static class StoryPreferenceFactory
{
    public sealed class StoryPreference
    {
        public int Reads { get; set; }

        public int Likes { get; set; }

        public int Comments { get; set; }

        public double Score =>
            Reads + 3.0 * Likes + 5.0 * Comments;

        public double Weight =>
            1.0 + Math.Log(1.0 + Score);
    }

    public static async Task<
        Dictionary<(string UserId, Guid StoryId), StoryPreference>>
        BuildAsync(RaWDbContext context)
    {
        var preferences = new Dictionary<
            (string UserId, Guid StoryId),
            StoryPreference>();

        var chapterToStory = await context.Chapters
            .AsNoTracking()
            .Where(c => c.IsPublished && !c.IsDraft)
            .ToDictionaryAsync(
                c => c.ChapterId,
                c => c.StoryId);

        StoryPreference GetPreference(
            string userId,
            Guid storyId)
        {
            var key = (
                userId.ToUpperInvariant(),
                storyId);

            if (!preferences.TryGetValue(
                    key, out var preference))
            {
                preference = new StoryPreference();

                preferences.Add(key, preference);
            }

            return preference;
        }

        var reads = await context.ChapterReadCounts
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
                Count = g.Count()
            })
            .ToListAsync();

        foreach (var read in reads)
        {
            if (string.IsNullOrWhiteSpace(read.UserId))
                continue;

            if (!chapterToStory.TryGetValue(
                    read.ChapterId, out var storyId))
                continue;

            GetPreference(read.UserId, storyId)
                .Reads += read.Count;
        }

        var likes = await context.Like
            .AsNoTracking()
            .GroupBy(l => new
            {
                l.UserId,
                l.ChapterId
            })
            .Select(g => new
            {
                g.Key.UserId,
                g.Key.ChapterId,
                Count = g.Count()
            })
            .ToListAsync();

        foreach (var like in likes)
        {
            if (string.IsNullOrWhiteSpace(like.UserId))
                continue;

            if (!chapterToStory.TryGetValue(
                    like.ChapterId, out var storyId))
                continue;

            GetPreference(like.UserId, storyId)
                .Likes += like.Count;
        }

        var comments = await context.Comments
            .AsNoTracking()
            .GroupBy(c => new
            {
                c.UserId,
                c.ChapterId
            })
            .Select(g => new
            {
                g.Key.UserId,
                g.Key.ChapterId,
                Count = g.Count()
            })
            .ToListAsync();

        foreach (var comment in comments)
        {
            if (string.IsNullOrWhiteSpace(comment.UserId))
                continue;

            if (!chapterToStory.TryGetValue(
                    comment.ChapterId, out var storyId))
                continue;

            GetPreference(comment.UserId, storyId)
                .Comments += comment.Count;
        }

        return preferences;
    }

    public static StoryPreference Get(
        Dictionary<
            (string UserId, Guid StoryId),
            StoryPreference> preferences,
        string userId,
        Guid storyId)
    {
        return preferences.TryGetValue(
            (userId.ToUpperInvariant(), storyId),
            out var preference)
                ? preference
                : new StoryPreference();
    }

    public static double GetPriority(
        Random random,
        double weight)
    {
        if (weight <= 0 ||
            double.IsNaN(weight) ||
            double.IsInfinity(weight))
        {
            throw new ArgumentOutOfRangeException(
                nameof(weight));
        }

        return -Math.Log(1.0 - random.NextDouble())
            / weight;
    }
}
