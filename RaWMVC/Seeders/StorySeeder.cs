
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;

namespace RaWMVC.Seeders;

public static class StorySeeder
{
    public static async Task SeedAsync(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        IWebHostEnvironment environment,
        SeedOptions options)
    {
        Console.WriteLine("Preparing story data...");

        var existingStories = await context.Stories
            .Include(s => s.Genre)
            .Include(s => s.Status)
            .AsNoTracking()
            .ToListAsync();


        // Prevent duplicate seeding and preserve
        // stories created during normal application usage.
        if (existingStories.Count >= options.StoryCount)
        {
            Console.WriteLine(
                $"Existing stories: {existingStories.Count}");

            Console.WriteLine(
                $"Target stories: {options.StoryCount}");

            Console.WriteLine(
                "Story target already reached or exceeded. Skipping.");

            return;
        }

        // Protect existing data.
        if (existingStories.Count != 1 ||
            existingStories[0].StoryTitle != "Moonlover 1")
        {
            throw new InvalidOperationException(
                "Unexpected existing stories. " +
                "Story seeding aborted to protect data.");
        }

        var authors = (
            await userManager.GetUsersInRoleAsync(
                RoleSeeder.AuthorRole))
            .OrderBy(u => u.UserName, StringComparer.Ordinal)
            .ToList();

        if (authors.Count != options.AuthorCount)
        {
            throw new InvalidOperationException(
                "Author count does not match SeedOptions.");
        }

        var authorLookup = authors.ToDictionary(
            u => u.UserName!,
            StringComparer.OrdinalIgnoreCase);

        var genres = (await context.Genres.ToListAsync())
            .ToDictionary(
                g => g.GenreName,
                StringComparer.OrdinalIgnoreCase);

        var tags = (await context.Tags.ToListAsync())
            .ToDictionary(
                t => t.TagName,
                StringComparer.OrdinalIgnoreCase);

        var statuses = (await context.Status.ToListAsync())
            .ToDictionary(
                s => s.StatusName,
                StringComparer.OrdinalIgnoreCase);

        var existingGenreCounts = existingStories
            .GroupBy(s => s.Genre.GenreName)
            .ToDictionary(g => g.Key, g => g.Count());

        var existingStatusCounts = existingStories
            .GroupBy(s => s.Status.StatusName)
            .ToDictionary(g => g.Key, g => g.Count());

        var existingTitles = existingStories
            .Select(s => s.StoryTitle)
            .ToList();

        var storyModels = StoryContentFactory.Generate(
            options,
            authors.Select(u => u.UserName!).ToList(),
            existingGenreCounts,
            existingStatusCounts,
            existingTitles);

        // Validate all data before writing files.
        foreach (var model in storyModels)
        {
            if (!authorLookup.ContainsKey(model.AuthorUsername))
                throw new InvalidOperationException(
                    $"Author not found: {model.AuthorUsername}");

            if (!genres.ContainsKey(model.GenreName))
                throw new InvalidOperationException(
                    $"Genre not found: {model.GenreName}");

            if (!tags.ContainsKey(model.TagName))
                throw new InvalidOperationException(
                    $"Tag not found: {model.TagName}");

            if (!statuses.ContainsKey(model.StatusName))
                throw new InvalidOperationException(
                    $"Status not found: {model.StatusName}");

            if (string.IsNullOrWhiteSpace(model.Title) ||
                model.Title.Length > 200 ||
                string.IsNullOrWhiteSpace(model.Description) ||
                model.Description.Length > 5000)
            {
                throw new InvalidOperationException(
                    $"Invalid story content: {model.Title}");
            }
        }

        MediaSeeder.ValidateAssets(environment.WebRootPath);

        var random = new Random(options.RandomSeed + 1);

        var now = DateTime.UtcNow;
        var historyStart = now.AddMonths(-options.HistoryMonths);

        int storyPosition = existingStories
            .Select(s => s.Position)
            .DefaultIfEmpty(0)
            .Max();

        int mediaPosition = await context.Media
            .Select(m => (int?)m.Position)
            .MaxAsync() ?? 0;

        int processed = 0;

        var createdFiles = new List<string>();

        await using var transaction =
            await context.Database.BeginTransactionAsync();

        try
        {
            foreach (var model in storyModels)
            {
                var author = authorLookup[model.AuthorUsername];
                var genre = genres[model.GenreName];
                var tag = tags[model.TagName];
                var status = statuses[model.StatusName];

                var storyId = Guid.NewGuid();

                var earliestDate =
                    author.JoinedDate > historyStart
                    ? author.JoinedDate
                    : historyStart;

                if (earliestDate > now)
                {
                    throw new InvalidOperationException(
                        $"Invalid joined date: {author.UserName}");
                }

                var availableSeconds =
                    (now - earliestDate).TotalSeconds;

                var publishDate = earliestDate.AddSeconds(
                    random.NextDouble() * availableSeconds);

                var media = MediaSeeder.CreateStoryCover(
                    context,
                    environment.WebRootPath,
                    model.Title,
                    model.GenreName,
                    storyId,
                    ++mediaPosition);

                createdFiles.Add(Path.Combine(
                    environment.WebRootPath,
                    "storyImg",
                    $"{media.FileName}.{media.Extension}"));

                var story = new Story
                {
                    StoryId = storyId,

                    StoryTitle = model.Title,
                    StoryDescription = model.Description,

                    UserId = author.Id,
                    Username = author.UserName!,

                    GenreId = genre.GenreId,
                    TagId = tag.TagId,
                    StatusId = status.StatusId,

                    MediumId = media.Id,

                    PublishDate = publishDate,
                    Position = ++storyPosition,

                    PostedChapter = 0,
                    DraftChapter = 0
                };

                context.Stories.Add(story);

                processed++;

                Console.WriteLine(
                    $"[{processed}/{storyModels.Count}] " +
                    $"{story.StoryTitle} | " +
                    $"{story.Username} | " +
                    $"{model.GenreName}");
            }

            await context.SaveChangesAsync();

            var totalStories = await context.Stories.CountAsync();

            if (totalStories != options.StoryCount)
            {
                throw new InvalidOperationException(
                    $"Expected {options.StoryCount} stories, " +
                    $"found {totalStories}.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();

            // Remove cover files created by this failed run.
            foreach (var path in createdFiles)
            {
                if (File.Exists(path))
                    File.Delete(path);
            }

            context.ChangeTracker.Clear();

            throw;
        }

        Console.WriteLine("==============================");
        Console.WriteLine("STORY SEEDING SUMMARY");
        Console.WriteLine("==============================");

        Console.WriteLine(
            $"Existing stories: {existingStories.Count}");

        Console.WriteLine(
            $"New stories: {processed}");

        Console.WriteLine(
            $"Total stories: {await context.Stories.CountAsync()}");

        Console.WriteLine(
            $"Total media: {await context.Media.CountAsync()}");

        Console.WriteLine(
            "Story seeding completed successfully.");
    }
}
