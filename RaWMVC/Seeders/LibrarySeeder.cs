
using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;

namespace RaWMVC.Seeders;

public static class LibrarySeeder
{
    // Preserve the existing test story, but exclude it
    // from all newly generated library records.
    private static readonly Guid ExcludedStoryId =
        Guid.Parse("E16D5EA6-FE0C-4457-8992-7B956D1EA7B0");

    private sealed record LibraryCandidate(
        string UserId,
        Guid StoryId,
        Guid ReadingListsId,
        double Priority);

    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        SeedOptions options)
    {
        Console.WriteLine();
        Console.WriteLine("Starting library seeding...");

        // ========================================
        // 1. Validate seed options
        // ========================================

        if (options.LibraryStoryCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.LibraryStoryCount));
        }

        if (options.BatchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.BatchSize));
        }

        var random = new Random(options.RandomSeed + 15);

        // ========================================
        // 2. Load identity users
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

        var usersById = users.ToDictionary(
            u => u.Id,
            StringComparer.OrdinalIgnoreCase);

        // ========================================
        // 3. Begin transaction
        // ========================================

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // ========================================
            // 4. Validate current reading lists
            // ========================================

            var readingLists = await context.ReadingLists
                .AsNoTracking()
                .ToListAsync();

            var readingListsById = readingLists
                .ToDictionary(r => r.ReadingListsId);

            var currentListIds =
                new Dictionary<string, Guid>(
                    StringComparer.OrdinalIgnoreCase);

            foreach (var user in users)
            {
                if (!user.CurrentListId.HasValue)
                {
                    throw new InvalidOperationException(
                        $"User {user.UserName} has no CurrentListId.");
                }

                var currentListId = user.CurrentListId.Value;

                if (!readingListsById.TryGetValue(
                        currentListId, out var currentList))
                {
                    throw new InvalidOperationException(
                        $"Current List not found for {user.UserName}.");
                }

                if (!string.Equals(
                        currentList.UserId,
                        user.Id,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Invalid Current List owner for {user.UserName}.");
                }

                if (currentList.Name != "Current List")
                {
                    throw new InvalidOperationException(
                        $"Invalid Current List name for {user.UserName}.");
                }

                currentListIds.Add(user.Id, currentListId);
            }

            // ========================================
            // 5. Load existing library records
            // ========================================

            var existingLibraries = await context.Libraries
                .AsNoTracking()
                .OrderBy(l => l.Id)
                .ToListAsync();

            var existingTotalCount = existingLibraries.Count;

            var allStoryIds = (
                await context.Stories
                    .AsNoTracking()
                    .Select(s => s.StoryId)
                    .ToListAsync())
                .ToHashSet();

            var existingPairs =
                new HashSet<(string UserId, Guid StoryId)>();

            var defaultLibraryCounts =
                new Dictionary<string, int>(
                    StringComparer.OrdinalIgnoreCase);

            int defaultLibraryCount = 0;
            int existingActiveCount = 0;
            int existingInactiveCount = 0;

            // ========================================
            // 6. Validate existing records
            // ========================================

            foreach (var library in existingLibraries)
            {
                if (string.IsNullOrWhiteSpace(library.UserId) ||
                    !usersById.ContainsKey(library.UserId))
                {
                    throw new InvalidOperationException(
                        $"Invalid library owner: {library.Id}");
                }

                if (!readingListsById.TryGetValue(
                        library.ReadingListsId, out var readingList))
                {
                    throw new InvalidOperationException(
                        $"Invalid reading list reference: {library.Id}");
                }

                if (!string.Equals(
                        readingList.UserId,
                        library.UserId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Library list owner mismatch: {library.Id}");
                }

                // Validate default library records.
                if (!library.StoryId.HasValue)
                {
                    bool isDefaultLibrary =
                        library.InMyLibrary &&
                        library.IsInReadingList &&
                        library.ReadingListsId ==
                            currentListIds[library.UserId];

                    if (!isDefaultLibrary)
                    {
                        throw new InvalidOperationException(
                            $"Unexpected null-story library record: " +
                            $"{library.Id}");
                    }

                    defaultLibraryCounts.TryGetValue(
                        library.UserId, out var count);

                    defaultLibraryCounts[library.UserId] =
                        count + 1;

                    defaultLibraryCount++;
                    continue;
                }

                // Validate saved story references.
                var storyId = library.StoryId.Value;

                if (!allStoryIds.Contains(storyId))
                {
                    throw new InvalidOperationException(
                        $"Invalid library story reference: {library.Id}");
                }

                var pair = (
                    library.UserId.ToUpperInvariant(),
                    storyId);

                if (!existingPairs.Add(pair))
                {
                    throw new InvalidOperationException(
                        $"Duplicate library User-Story pair: " +
                        $"{library.UserId} / {storyId}");
                }

                if (library.InMyLibrary)
                {
                    existingActiveCount++;
                }
                else
                {
                    existingInactiveCount++;
                }
            }

            // Every user must have exactly one default library.
            foreach (var user in users)
            {
                if (!defaultLibraryCounts.TryGetValue(
                        user.Id, out var count) ||
                    count != 1)
                {
                    throw new InvalidOperationException(
                        $"Invalid default library count for " +
                        $"{user.UserName}.");
                }
            }

            if (defaultLibraryCount != options.UserCount)
            {
                throw new InvalidOperationException(
                    "Default library count does not match user count.");
            }

            Console.WriteLine(
                $"Default library records: {defaultLibraryCount}");

            Console.WriteLine(
                $"Existing active saved stories: {existingActiveCount}");

            Console.WriteLine(
                $"Existing inactive saved stories: {existingInactiveCount}");

            Console.WriteLine(
                $"Existing total library records: {existingTotalCount}");

            // ========================================
            // 7. Calculate remaining target
            // ========================================

            int remainingCount = Math.Max(
                0,
                options.LibraryStoryCount - existingActiveCount);

            if (remainingCount == 0)
            {
                Console.WriteLine(
                    "Library story target already reached. " +
                    "Skipping seeding.");

                await transaction.CommitAsync();
                return;
            }

            // ========================================
            // 8. Load eligible stories
            // ========================================

            var eligibleStoryIds = await context.Stories
                .AsNoTracking()
                .Where(s =>
                    s.StoryId != ExcludedStoryId &&
                    s.Chapters.Any(c =>
                        c.IsPublished && !c.IsDraft))
                .OrderBy(s => s.StoryId)
                .Select(s => s.StoryId)
                .ToListAsync();

            if (eligibleStoryIds.Count == 0)
            {
                throw new InvalidOperationException(
                    "No eligible stories found for library seeding.");
            }

            Console.WriteLine(
                $"Eligible stories: {eligibleStoryIds.Count}");

            // ========================================
            // 9. Build shared story preferences
            // ========================================

            var preferences =
                await StoryPreferenceFactory.BuildAsync(context);

            // ========================================
            // 10. Generate unique candidates
            // ========================================

            var candidates = new List<LibraryCandidate>();

            foreach (var user in users)
            {
                var normalizedUserId =
                    user.Id.ToUpperInvariant();

                var currentListId =
                    currentListIds[user.Id];

                foreach (var storyId in eligibleStoryIds)
                {
                    var pair = (
                        normalizedUserId,
                        storyId);

                    // Preserve both active and inactive
                    // existing records.
                    if (existingPairs.Contains(pair))
                    {
                        continue;
                    }

                    var preference =
                        StoryPreferenceFactory.Get(
                            preferences,
                            user.Id,
                            storyId);

                    double priority =
                        StoryPreferenceFactory.GetPriority(
                            random,
                            preference.Weight);

                    candidates.Add(new LibraryCandidate(
                        user.Id,
                        storyId,
                        currentListId,
                        priority));
                }
            }

            Console.WriteLine(
                $"Available library candidates: {candidates.Count}");

            Console.WriteLine(
                $"Required new saved stories: {remainingCount}");

            if (candidates.Count < remainingCount)
            {
                throw new InvalidOperationException(
                    $"Insufficient library candidates. " +
                    $"Required: {remainingCount}, " +
                    $"Available: {candidates.Count}.");
            }

            // ========================================
            // 11. Weighted sampling without replacement
            // ========================================

            var selectedCandidates = candidates
                .OrderBy(c => c.Priority)
                .ThenBy(c => c.UserId, StringComparer.Ordinal)
                .ThenBy(c => c.StoryId)
                .Take(remainingCount)
                .ToList();

            // ========================================
            // 12. Batch insert
            // ========================================

            int insertedCount = 0;

            foreach (var batch in selectedCandidates
                         .Chunk(options.BatchSize))
            {
                var newLibraries = batch
                    .Select(candidate => new Library
                    {
                        Id = Guid.NewGuid().ToString(),

                        UserId = candidate.UserId,

                        StoryId = candidate.StoryId,

                        ReadingListsId =
                            candidate.ReadingListsId,

                        InMyLibrary = true,

                        IsInReadingList = false
                    })
                    .ToList();

                context.Libraries.AddRange(newLibraries);

                await context.SaveChangesAsync();

                insertedCount += newLibraries.Count;

                foreach (var library in newLibraries)
                {
                    context.Entry(library).State =
                        EntityState.Detached;
                }

                Console.WriteLine(
                    $"Inserted library stories: " +
                    $"{insertedCount}/{remainingCount}");
            }

            // ========================================
            // 13. Final database validation
            // ========================================

            int finalTotalCount =
                await context.Libraries.CountAsync();

            int finalActiveCount =
                await context.Libraries.CountAsync(l =>
                    l.StoryId != null &&
                    l.InMyLibrary);

            int finalInactiveCount =
                await context.Libraries.CountAsync(l =>
                    l.StoryId != null &&
                    !l.InMyLibrary);

            int finalNullStoryCount =
                await context.Libraries.CountAsync(l =>
                    l.StoryId == null);

            int expectedActiveCount = Math.Max(
                existingActiveCount,
                options.LibraryStoryCount);

            int expectedTotalCount =
                existingTotalCount + remainingCount;

            if (insertedCount != remainingCount ||
                finalActiveCount != expectedActiveCount ||
                finalTotalCount != expectedTotalCount ||
                finalInactiveCount != existingInactiveCount ||
                finalNullStoryCount != defaultLibraryCount)
            {
                throw new InvalidOperationException(
                    "Final library counts do not match expected values.");
            }

            var finalPairs = await context.Libraries
                .AsNoTracking()
                .Where(l => l.StoryId != null)
                .Select(l => new
                {
                    l.UserId,
                    l.StoryId
                })
                .ToListAsync();

            var uniquePairs =
                new HashSet<(string UserId, Guid StoryId)>();

            foreach (var pair in finalPairs)
            {
                if (!uniquePairs.Add((
                        pair.UserId.ToUpperInvariant(),
                        pair.StoryId!.Value)))
                {
                    throw new InvalidOperationException(
                        "Duplicate library pair detected after seeding.");
                }
            }

            if (!existingPairs.IsSubsetOf(uniquePairs))
            {
                throw new InvalidOperationException(
                    "Existing library pairs were not preserved.");
            }

            // ========================================
            // 14. Commit transaction
            // ========================================

            await transaction.CommitAsync();

            Console.WriteLine();
            Console.WriteLine("===== Library Seed Summary =====");

            Console.WriteLine(
                $"Default library records: {defaultLibraryCount}");

            Console.WriteLine(
                $"Eligible stories: {eligibleStoryIds.Count}");

            Console.WriteLine(
                $"Existing active saved stories: {existingActiveCount}");

            Console.WriteLine(
                $"Existing inactive saved stories: {existingInactiveCount}");

            Console.WriteLine(
                $"New saved stories: {insertedCount}");

            Console.WriteLine(
                $"Total active saved stories: {finalActiveCount}");

            Console.WriteLine(
                $"Total inactive saved stories: {finalInactiveCount}");

            Console.WriteLine(
                $"Total library records: {finalTotalCount}");

            Console.WriteLine(
                "Library seeding completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync();

            context.ChangeTracker.Clear();

            Console.WriteLine(
                "Library seeding failed. Transaction rolled back.");

            throw;
        }
    }
}
