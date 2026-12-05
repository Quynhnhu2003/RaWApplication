
using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;
using RaWMVC.Areas.Identity.Data;

namespace RaWMVC.Seeders;

public static class ReadingListSeeder
{
    private static readonly string[] ListNames =
    {
        "My Favorites",
        "Read Later",
        "Weekend Reads",
        "Hidden Gems",
        "Comfort Reads",
        "Must Read",
        "Late Night Reading",
        "Personal Favorites",
        "Story Collection",
        "Reading Wishlist",
        "Stories to Explore",
        "Next on My List"
    };

    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        if (options.ReadingListCount < 0 ||
            options.ReadingListStoryCount < 0 ||
            options.BatchSize <= 0)
        {
            throw new ArgumentException(
                "Invalid reading list seed options.");
        }

        var random = new Random(options.RandomSeed + 14);

        var users = await userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.UserName)
            .ThenBy(u => u.Id)
            .ToListAsync();

        if (users.Count != 150)
        {
            throw new InvalidOperationException(
                $"Expected 150 users, found {users.Count}.");
        }

        var userIds = users
            .Select(u => u.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            var lists = await context.ReadingLists
                .OrderBy(r => r.ReadingListsId)
                .ToListAsync();

            var existingListCount = lists.Count;

            var listsById = lists.ToDictionary(
                r => r.ReadingListsId);

            var defaultListIds = new HashSet<Guid>();

            // Validate existing list owners and names.
            var namesByUser = users.ToDictionary(
                u => u.Id,
                _ => new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);

            foreach (var list in lists)
            {
                if (string.IsNullOrWhiteSpace(list.UserId) ||
                    !userIds.Contains(list.UserId) ||
                    string.IsNullOrWhiteSpace(list.Name))
                {
                    throw new InvalidOperationException(
                        "Invalid existing reading list.");
                }

                if (!namesByUser[list.UserId]
                    .Add(list.Name.Trim()))
                {
                    throw new InvalidOperationException(
                        "Duplicate reading list name.");
                }
            }

            // Validate default reading lists.
            foreach (var user in users)
            {
                if (!user.CurrentListId.HasValue ||
                    !listsById.TryGetValue(
                        user.CurrentListId.Value,
                        out var defaultList) ||
                    !string.Equals(
                        defaultList.UserId,
                        user.Id,
                        StringComparison.OrdinalIgnoreCase) ||
                    defaultList.Name != "Current List")
                {
                    throw new InvalidOperationException(
                        $"Invalid default list for {user.UserName}.");
                }

                defaultListIds.Add(
                    defaultList.ReadingListsId);
            }

            if (defaultListIds.Count != users.Count)
            {
                throw new InvalidOperationException(
                    "Invalid default reading list count.");
            }

            var allStoryIds = await context.Stories
                .AsNoTracking()
                .Select(s => s.StoryId)
                .ToListAsync();

            var validStoryIds = allStoryIds.ToHashSet();

            // Validate existing reading list entries.
            var existingEntries =
                await context.ReadingListStories
                    .AsNoTracking()
                    .Select(r => new
                    {
                        r.ReadingListId,
                        r.StoryId
                    })
                    .ToListAsync();

            var existingPairs =
                new HashSet<(Guid ListId, Guid StoryId)>();

            foreach (var entry in existingEntries)
            {
                if (!listsById.ContainsKey(
                        entry.ReadingListId) ||
                    !validStoryIds.Contains(entry.StoryId))
                {
                    throw new InvalidOperationException(
                        "Invalid reading list story reference.");
                }

                if (!existingPairs.Add((
                    entry.ReadingListId,
                    entry.StoryId)))
                {
                    throw new InvalidOperationException(
                        "Duplicate reading list story.");
                }
            }

            var existingEntryCount = existingPairs.Count;

            var remainingLists = Math.Max(
                0,
                options.ReadingListCount - lists.Count);

            var remainingEntries = Math.Max(
                0,
                options.ReadingListStoryCount
                    - existingEntryCount);

            Console.WriteLine(
                $"Existing reading lists: {lists.Count}");

            Console.WriteLine(
                $"Existing reading list stories: " +
                $"{existingEntryCount}");

            if (remainingLists == 0 &&
                remainingEntries == 0)
            {
                await transaction.CommitAsync();

                Console.WriteLine(
                    "Reading list targets already reached. " +
                    "Skipping seeding.");

                return;
            }

            // Exclude the known temporary test story.
            var excludedStoryId = Guid.Parse(
                "E16D5EA6-FE0C-4457-8992-7B956D1EA7B0");

            var stories = await context.Stories
                .AsNoTracking()
                .Where(s =>
                    s.StoryId != excludedStoryId &&
                    s.Chapters.Any(c =>
                        c.IsPublished && !c.IsDraft))
                .OrderBy(s => s.StoryId)
                .Select(s => s.StoryId)
                .ToListAsync();

            if (remainingEntries > 0 &&
                stories.Count == 0)
            {
                throw new InvalidOperationException(
                    "No eligible published stories.");
            }

            var preferences =
                await StoryPreferenceFactory.BuildAsync(
                    context);

            // Rank users by total interaction score.
            var userScores = preferences
                .GroupBy(p => p.Key.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Sum(p => p.Value.Score),
                    StringComparer.OrdinalIgnoreCase);

            var rankedUsers = users
                .Select(u => new
                {
                    User = u,
                    Score = userScores.TryGetValue(
                        u.Id, out var score)
                            ? score
                            : 0.0
                })
                .OrderByDescending(u => u.Score)
                .ThenBy(u => u.User.Id)
                .ToList();

            var customCounts = users.ToDictionary(
                u => u.Id,
                _ => 0,
                StringComparer.OrdinalIgnoreCase);

            foreach (var list in lists)
            {
                if (!defaultListIds.Contains(
                    list.ReadingListsId))
                {
                    customCounts[list.UserId]++;
                }
            }

            var newLists = new List<ReadingList>();

            void AddCustomList(string userId)
            {
                var availableNames = ListNames
                    .Where(n =>
                        !namesByUser[userId].Contains(n))
                    .ToList();

                string name;

                if (availableNames.Count > 0)
                {
                    name = availableNames[
                        random.Next(availableNames.Count)];
                }
                else
                {
                    var suffix = 1;

                    do
                    {
                        name = $"Reading Collection {suffix++}";
                    }
                    while (namesByUser[userId].Contains(name));
                }

                var list = new ReadingList
                {
                    ReadingListsId = Guid.NewGuid(),
                    UserId = userId,
                    Name = name
                };

                namesByUser[userId].Add(name);

                customCounts[userId]++;

                newLists.Add(list);

                lists.Add(list);
            }

            // 10 power users x 3 lists.
            // 20 active users x 2 lists.
            // 30 regular users x 1 list.
            for (var i = 0;
                 i < rankedUsers.Count &&
                 newLists.Count < remainingLists;
                 i++)
            {
                var target = i < 10 ? 3 :
                             i < 30 ? 2 :
                             i < 60 ? 1 : 0;

                var userId = rankedUsers[i].User.Id;

                while (customCounts[userId] < target &&
                       newLists.Count < remainingLists)
                {
                    AddCustomList(userId);
                }
            }

            // Fill additional capacity if options change
            // or existing lists have a different distribution.
            while (newLists.Count < remainingLists)
            {
                var user = rankedUsers
                    .OrderBy(u =>
                        customCounts[u.User.Id])
                    .ThenByDescending(u => u.Score)
                    .First();

                AddCustomList(user.User.Id);
            }

            if (newLists.Count > 0)
            {
                context.ReadingLists.AddRange(newLists);

                await context.SaveChangesAsync();
            }

            // Generate unique list-story candidates.
            var candidates = new List<(
                Guid ListId,
                Guid StoryId,
                double Priority)>();

            foreach (var list in lists)
            {
                var isDefault = defaultListIds.Contains(
                    list.ReadingListsId);

                foreach (var storyId in stories)
                {
                    if (existingPairs.Contains((
                        list.ReadingListsId,
                        storyId)))
                    {
                        continue;
                    }

                    var preference =
                        StoryPreferenceFactory.Get(
                            preferences,
                            list.UserId,
                            storyId);

                    var weight = preference.Weight;

                    // Default lists are slightly more active.
                    if (isDefault)
                    {
                        weight *= 1.25;
                    }

                    if (list.Name == "My Favorites" &&
                        preference.Likes > 0)
                    {
                        weight *= 2.0;
                    }

                    if (list.Name == "Read Later" &&
                        preference.Reads == 0)
                    {
                        weight *= 3.0;
                    }

                    var priority =
                        StoryPreferenceFactory.GetPriority(
                            random,
                            weight);

                    candidates.Add((
                        list.ReadingListsId,
                        storyId,
                        priority));
                }
            }

            if (candidates.Count < remainingEntries)
            {
                throw new InvalidOperationException(
                    "Not enough unique reading list candidates.");
            }

            var selected = candidates
                .OrderBy(c => c.Priority)
                .ThenBy(c => c.ListId)
                .ThenBy(c => c.StoryId)
                .Take(remainingEntries)
                .ToList();

            foreach (var batch in
                     selected.Chunk(options.BatchSize))
            {
                var entries = batch
                    .Select(c => new ReadingListStory
                    {
                        ReadingListId = c.ListId,
                        StoryId = c.StoryId
                    })
                    .ToList();

                context.ReadingListStories.AddRange(entries);

                await context.SaveChangesAsync();

                foreach (var entry in entries)
                {
                    context.Entry(entry).State =
                        EntityState.Detached;
                }
            }

            // Final count verification.
            var finalListCount =
                await context.ReadingLists.CountAsync();

            var finalEntryCount =
                await context.ReadingListStories.CountAsync();

            var expectedLists = Math.Max(
                existingListCount,
                options.ReadingListCount);

            var expectedEntries = Math.Max(
                existingEntryCount,
                options.ReadingListStoryCount);

            if (finalListCount != expectedLists ||
                finalEntryCount != expectedEntries)
            {
                throw new InvalidOperationException(
                    "Reading list final count mismatch.");
            }

            await transaction.CommitAsync();

            Console.WriteLine(
                "===== Reading List Seed Summary =====");

            Console.WriteLine(
                $"Default reading lists: {defaultListIds.Count}");

            Console.WriteLine(
                $"Eligible stories: {stories.Count}");

            Console.WriteLine(
                $"Existing reading lists: {existingListCount}");

            Console.WriteLine(
                $"New reading lists: {newLists.Count}");

            Console.WriteLine(
                $"Total reading lists: {finalListCount}");

            Console.WriteLine(
                $"Existing reading list stories: " +
                $"{existingEntryCount}");

            Console.WriteLine(
                $"New reading list stories: {selected.Count}");

            Console.WriteLine(
                $"Total reading list stories: {finalEntryCount}");

            Console.WriteLine(
                "Reading list seeding completed.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            throw;
        }
    }
}
